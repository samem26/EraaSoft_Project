using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TrainSystem.Api.Models;
using TrainSystem.Api.Models.Enums;

namespace TrainSystem.Api.Data.Import;

public sealed class TrainDataImporter(ApplicationDbContext dbContext)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<TrainDataImportResult> ImportAsync(string importRoot, CancellationToken cancellationToken = default)
    {
        string journeysDirectory = Path.Combine(importRoot, "JourneysByType");
        string pricesDirectory = Path.Combine(importRoot, "PricesByType");
        JourneyImportFile[] journeyFiles = await ReadFilesAsync<JourneyImportFile>(journeysDirectory, cancellationToken);
        PriceImportFile[] priceFiles = await ReadFilesAsync<PriceImportFile>(pricesDirectory, cancellationToken);

        List<TrainType> trainTypes = await dbContext.TrainTypes.ToListAsync(cancellationToken);
        Dictionary<string, TrainType> trainTypesByName = trainTypes.ToDictionary(type => type.Name, StringComparer.OrdinalIgnoreCase);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var journeys = journeyFiles.SelectMany(file => file.Journeys).ToList();
        var prices = priceFiles.SelectMany(file => file.Prices).ToList();
        var stationNames = journeys
            .SelectMany(journey => new[]
            {
                Required(journey.OriginStation, "originStation"),
                Required(journey.DestinationStation, "destinationStation")
            })
            .Concat(prices
                .Where(price => IsStationPrice(price))
                .SelectMany(price => new[]
                {
                    Required(price.OriginStation, "originStation"),
                    Required(price.Destination, "destination")
                }))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var stationMap = await EnsureStationsAsync(stationNames, cancellationToken);
        int newStationCount = stationMap.NewStationCount;

        var trainsByNumber = await dbContext.Trains.ToDictionaryAsync(train => train.TrainNumber, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var scheduleEntries = new List<(Train Train, TrainScheduleTemplate Schedule)>(journeys.Count);
        var newTrains = 0;

        foreach (JourneyImportRecord journey in journeys)
        {
            string trainNumber = Required(journey.TrainNumber, "trainNumber");
            string typeName = Required(journey.TrainType, "trainType");
            if (!trainTypesByName.TryGetValue(typeName, out TrainType? trainType))
            {
                throw new InvalidDataException($"Train type '{typeName}' is missing from TrainTypes.");
            }

            string originName = Required(journey.OriginStation, "originStation");
            string destinationName = Required(journey.DestinationStation, "destinationStation");
            if (!stationMap.StationsByName.TryGetValue(originName, out Station? origin) ||
                !stationMap.StationsByName.TryGetValue(destinationName, out Station? destination))
            {
                throw new InvalidDataException($"A station for train {trainNumber} was not resolved.");
            }

            if (string.Equals(origin.Name, destination.Name, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Train {trainNumber} has identical origin and destination stations.");
            }

            if (!trainsByNumber.TryGetValue(trainNumber, out Train? train))
            {
                train = new Train { TrainNumber = trainNumber, TrainTypeId = trainType.Id, Capacity = null };
                dbContext.Trains.Add(train);
                trainsByNumber.Add(trainNumber, train);
                newTrains++;
            }
            else
            {
                train.TrainTypeId = trainType.Id;
            }

            string scheduleKind = Required(journey.ScheduleKind, "scheduleKind");
            TimeOnly departureTime = ParseTime(journey.DepartureTime, trainNumber, "departureTime");
            TimeOnly arrivalTime = ParseTime(journey.ArrivalTime, trainNumber, "arrivalTime");
            var schedule = new TrainScheduleTemplate
            {
                OriginStationId = origin.Id,
                DestinationStationId = destination.Id,
                DepartureTime = departureTime,
                ArrivalTime = arrivalTime,
                ArrivalDayOffset = arrivalTime < departureTime ? 1 : 0,
                ScheduleKind = scheduleKind,
                IntermediateStopsIncluded = journey.IntermediateStopsIncluded
            };

            scheduleEntries.Add((train, schedule));
        }

        // Persist trains first so their generated IDs are available for stable schedule keys.
        await dbContext.SaveChangesAsync(cancellationToken);
        var schedulesByKey = (await dbContext.TrainScheduleTemplates.ToListAsync(cancellationToken))
            .ToDictionary(ScheduleKey, StringComparer.OrdinalIgnoreCase);
        var newSchedules = 0;

        foreach ((Train train, TrainScheduleTemplate schedule) in scheduleEntries)
        {
            schedule.TrainId = train.Id;
            string key = ScheduleKey(schedule);
            if (schedulesByKey.TryGetValue(key, out TrainScheduleTemplate? existingSchedule))
            {
                existingSchedule.ArrivalTime = schedule.ArrivalTime;
                existingSchedule.ArrivalDayOffset = schedule.ArrivalDayOffset;
                existingSchedule.ScheduleKind = schedule.ScheduleKind;
                existingSchedule.IntermediateStopsIncluded = schedule.IntermediateStopsIncluded;
            }
            else
            {
                dbContext.TrainScheduleTemplates.Add(schedule);
                schedulesByKey.Add(key, schedule);
                newSchedules++;
            }
        }

        var fareGroups = prices
            .Where(IsStationPrice)
            .Where(price => price.SourcePriceBand is "Exact" or "LowerOrdinaryFare" or "HigherPremiumFare")
            .GroupBy(price => new FareImportKey(
                Required(price.TrainType, "trainType"),
                Required(price.OriginStation, "originStation").Trim(),
                Required(price.Destination, "destination").Trim(),
                Required(price.TravelClass, "travelClass")),
                FareImportKeyComparer.Instance)
            .ToArray();

        var existingFares = await dbContext.Fares.ToListAsync(cancellationToken);
        var faresByKey = existingFares.ToDictionary(
            fare => new FareKey(fare.TrainTypeId, fare.OriginStationId, fare.DestinationStationId, fare.TravelClass),
            FareKeyComparer.Instance);
        int newFares = 0;

        foreach (IGrouping<FareImportKey, PriceImportRecord> group in fareGroups)
        {
            FareImportKey source = group.Key;
            if (!trainTypesByName.TryGetValue(source.TrainType, out TrainType? trainType))
            {
                throw new InvalidDataException($"Train type '{source.TrainType}' is missing from TrainTypes.");
            }

            if (!Enum.TryParse(source.TravelClass, ignoreCase: true, out TravelClass travelClass))
            {
                throw new InvalidDataException($"Unknown travel class '{source.TravelClass}'.");
            }

            if (!stationMap.StationsByName.TryGetValue(source.OriginStation, out Station? origin) ||
                !stationMap.StationsByName.TryGetValue(source.Destination, out Station? destination))
            {
                throw new InvalidDataException($"Could not resolve fare stations '{source.OriginStation}' and '{source.Destination}'.");
            }

            if (origin.Id == destination.Id)
            {
                continue;
            }

            PriceImportRecord basePrice = group
                .Where(price => price.SourcePriceBand is "Exact" or "LowerOrdinaryFare")
                .OrderBy(price => price.Price)
                .FirstOrDefault()
                ?? throw new InvalidDataException($"No ordinary fare was found for {source.TrainType}: {source.OriginStation} to {source.Destination}.");
            decimal? maximumPrice = group
                .Where(price => price.SourcePriceBand == "HigherPremiumFare")
                .Select(price => (decimal?)price.Price)
                .Max();

            var fareKey = new FareKey(trainType.Id, origin.Id, destination.Id, travelClass);
            if (faresByKey.TryGetValue(fareKey, out Fare? fare))
            {
                fare.Price = basePrice.Price;
                fare.PriceMax = maximumPrice;
            }
            else
            {
                fare = new Fare
                {
                    TrainTypeId = trainType.Id,
                    OriginStationId = origin.Id,
                    DestinationStationId = destination.Id,
                    TravelClass = travelClass,
                    Price = basePrice.Price,
                    PriceMax = maximumPrice
                };
                dbContext.Fares.Add(fare);
                faresByKey.Add(fareKey, fare);
                newFares++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new TrainDataImportResult(
            stationMap.StationsByName.Count,
            newStationCount,
            trainsByNumber.Count,
            newTrains,
            schedulesByKey.Count,
            newSchedules,
            faresByKey.Count,
            newFares,
            prices.Count(price => !IsStationPrice(price)));
    }

    private async Task<StationImportResult> EnsureStationsAsync(string[] names, CancellationToken cancellationToken)
    {
        List<Station> stations = await dbContext.Stations.ToListAsync(cancellationToken);
        var byName = stations.ToDictionary(station => station.Name.Trim(), StringComparer.OrdinalIgnoreCase);
        int added = 0;

        foreach (string name in names)
        {
            if (byName.ContainsKey(name))
            {
                continue;
            }

            var station = new Station { Name = name, City = null };
            dbContext.Stations.Add(station);
            byName.Add(name, station);
            added++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new StationImportResult(byName, added);
    }

    private static async Task<TFile[]> ReadFilesAsync<TFile>(string directory, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"Train data import directory not found: {directory}");
        }

        string[] paths = Directory.GetFiles(directory, "*.json").Order(StringComparer.OrdinalIgnoreCase).ToArray();
        var results = new List<TFile>(paths.Length);
        foreach (string path in paths)
        {
            await using FileStream stream = File.OpenRead(path);
            TFile? document = await JsonSerializer.DeserializeAsync<TFile>(stream, JsonOptions, cancellationToken);
            if (document is null)
            {
                throw new InvalidDataException($"Could not parse import file {path}.");
            }

            results.Add(document);
        }

        return results.ToArray();
    }

    private static bool IsStationPrice(PriceImportRecord price) =>
        string.Equals(price.DestinationKind, "Station", StringComparison.OrdinalIgnoreCase);

    private static string Required(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException($"Required import field '{field}' is empty.");
        }

        return value.Trim();
    }

    private static TimeOnly ParseTime(string? value, string trainNumber, string field)
    {
        string time = Required(value, field);
        string[] formats = ["h:mm tt", "hh:mm tt"];
        if (!TimeOnly.TryParseExact(time, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly parsed))
        {
            throw new InvalidDataException($"Invalid {field} '{time}' for train {trainNumber}.");
        }

        return parsed;
    }

    private static string ScheduleKey(TrainScheduleTemplate schedule) =>
        $"{schedule.TrainId}|{schedule.OriginStationId}|{schedule.DestinationStationId}|{schedule.DepartureTime:HH:mm}";

    private sealed record StationImportResult(Dictionary<string, Station> StationsByName, int NewStationCount);

    private sealed record FareImportKey(string TrainType, string OriginStation, string Destination, string TravelClass);

    private sealed record FareKey(int TrainTypeId, int OriginStationId, int DestinationStationId, TravelClass TravelClass);

    private sealed class FareImportKeyComparer : IEqualityComparer<FareImportKey>
    {
        public static FareImportKeyComparer Instance { get; } = new();

        public bool Equals(FareImportKey? x, FareImportKey? y) => x is not null && y is not null &&
            string.Equals(x.TrainType, y.TrainType, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.OriginStation, y.OriginStation, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.Destination, y.Destination, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.TravelClass, y.TravelClass, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode(FareImportKey key) => HashCode.Combine(
            StringComparer.OrdinalIgnoreCase.GetHashCode(key.TrainType),
            StringComparer.OrdinalIgnoreCase.GetHashCode(key.OriginStation),
            StringComparer.OrdinalIgnoreCase.GetHashCode(key.Destination),
            StringComparer.OrdinalIgnoreCase.GetHashCode(key.TravelClass));
    }

    private sealed class FareKeyComparer : IEqualityComparer<FareKey>
    {
        public static FareKeyComparer Instance { get; } = new();

        public bool Equals(FareKey? x, FareKey? y) => x is not null && y is not null && x.TrainTypeId == y.TrainTypeId &&
            x.OriginStationId == y.OriginStationId && x.DestinationStationId == y.DestinationStationId &&
            x.TravelClass == y.TravelClass;

        public int GetHashCode(FareKey key) => HashCode.Combine(key.TrainTypeId, key.OriginStationId, key.DestinationStationId, key.TravelClass);
    }

    private sealed class JourneyImportFile
    {
        public List<JourneyImportRecord> Journeys { get; set; } = [];
    }

    private sealed class JourneyImportRecord
    {
        public string? TrainNumber { get; set; }
        public string? TrainType { get; set; }
        public string? OriginStation { get; set; }
        public string? DepartureTime { get; set; }
        public string? DestinationStation { get; set; }
        public string? ArrivalTime { get; set; }
        public string? ScheduleKind { get; set; }
        public bool IntermediateStopsIncluded { get; set; }
    }

    private sealed class PriceImportFile
    {
        public List<PriceImportRecord> Prices { get; set; } = [];
    }

    private sealed class PriceImportRecord
    {
        public string? OriginStation { get; set; }
        public string? Destination { get; set; }
        public string? DestinationKind { get; set; }
        public string? TrainType { get; set; }
        public string? TravelClass { get; set; }
        public decimal Price { get; set; }
        public string? SourcePriceBand { get; set; }
    }
}

public sealed record TrainDataImportResult(
    int TotalStations,
    int NewStations,
    int TotalTrains,
    int NewTrains,
    int TotalScheduleTemplates,
    int NewScheduleTemplates,
    int TotalFares,
    int NewFares,
    int SkippedAreaSummaryPrices);
