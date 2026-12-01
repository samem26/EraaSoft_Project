using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TrainSystem.Api.Models;
using TrainSystem.Api.Models.Enums;
using Route = TrainSystem.Api.Models.Route;

namespace TrainSystem.Api.Data;

public static class DbInitializer
{
    private const string CairoAlexandriaRoute = "Cairo - Alexandria";

    private static readonly (string Name, string City)[] Stations =
    [
        ("Cairo", "Cairo"),
        ("Zawya Hamraa", "Cairo"),
        ("Shubra El-Kheima", "Qalyubia"),
        ("Meet Halfa", "Qalyubia"),
        ("Qalyub", "Qalyubia"),
        ("Qaha", "Qalyubia"),
        ("Toukh", "Qalyubia"),
        ("Sandanhour", "Qalyubia"),
        ("Banha", "Qalyubia"),
        ("Arab Raml", "Menoufia"),
        ("Quesna", "Menoufia"),
        ("Berket El-Sabaa", "Menoufia"),
        ("Abo Mashhour", "Menoufia"),
        ("Tanta", "Gharbia"),
        ("Kafr El-Zayat", "Gharbia"),
        ("Tawfiqia", "Beheira"),
        ("Itay El-Barud", "Beheira"),
        ("Damanhour", "Beheira"),
        ("Abo Hummus", "Beheira"),
        ("Kafr El-Dawwar", "Beheira"),
        ("Sidi Gaber", "Alexandria"),
        ("Hadra", "Alexandria"),
        ("Alexandria", "Alexandria")
    ];

    private static readonly (string Name, string Description)[] TrainTypes =
    [
        ("Talgo", "Talgo high-speed luxury train"),
        ("VIP", "VIP air-conditioned train"),
        ("Spanish AC", "Spanish air-conditioned train"),
        ("Russian AC", "Russian air-conditioned train"),
        ("Russian", "Russian passenger train"),
        ("Ordinary", "Ordinary passenger train")
    ];

    private static readonly (string TrainNumber, int Capacity, string TrainTypeName)[] Trains =
    [
        ("163", 500, "Russian"),
        ("903", 400, "Spanish AC"),
        ("2025", 490, "Talgo"),
        ("901", 400, "VIP"),
        ("3023", 500, "Russian AC")
    ];

    public static async Task SeedStationsAsync(ApplicationDbContext context)
    {
        foreach (var station in Stations)
        {
            if (!await context.Stations.AnyAsync(s => s.Name == station.Name))
            {
                context.Stations.Add(new Station
                {
                    Name = station.Name,
                    City = station.City
                });
            }
        }

        await context.SaveChangesAsync();
    }

    public static async Task SeedCairoAlexandriaRouteAsync(ApplicationDbContext context)
    {
        var route = await context.Routes
            .Include(r => r.RouteStations)
            .SingleOrDefaultAsync(r => r.Name == CairoAlexandriaRoute);

        if (route is not null && route.RouteStations.Count > 0)
        {
            return;
        }

        string[] stationNames = Stations.Select(s => s.Name).ToArray();
        var stationIds = await context.Stations
            .Where(s => stationNames.Contains(s.Name))
            .ToDictionaryAsync(s => s.Name, s => s.Id, StringComparer.OrdinalIgnoreCase);

        if (route is null)
        {
            route = new Route { Name = CairoAlexandriaRoute };
            context.Routes.Add(route);
        }

        for (int i = 0; i < stationNames.Length; i++)
        {
            route.RouteStations.Add(new RouteStation
            {
                StationId = stationIds[stationNames[i]],
                StopOrder = i + 1
            });
        }

        await context.SaveChangesAsync();
    }

    public static async Task SeedTrainTypesAsync(ApplicationDbContext context)
    {
        foreach (var trainType in TrainTypes)
        {
            if (!await context.TrainTypes.AnyAsync(t => t.Name == trainType.Name))
            {
                context.TrainTypes.Add(new TrainType
                {
                    Name = trainType.Name,
                    Description = trainType.Description
                });
            }
        }

        await context.SaveChangesAsync();
    }

    public static async Task SeedTrainsAsync(ApplicationDbContext context)
    {
        var trainTypeIds = await context.TrainTypes
            .ToDictionaryAsync(t => t.Name, t => t.Id, StringComparer.OrdinalIgnoreCase);

        foreach (var train in Trains)
        {
            if (!await context.Trains.AnyAsync(t => t.TrainNumber == train.TrainNumber))
            {
                context.Trains.Add(new Train
                {
                    TrainNumber = train.TrainNumber,
                    Capacity = train.Capacity,
                    TrainTypeId = trainTypeIds[train.TrainTypeName]
                });
            }
        }

        await context.SaveChangesAsync();
    }

    public static async Task SeedJourneysAsync(ApplicationDbContext context)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById("Africa/Cairo", out var egyptTimeZone))
        {
            egyptTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time");
        }

        DateOnly journeyDate = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, egyptTimeZone)).AddDays(1);

        DateTime? ConvertToUtc(string? time)
        {
            if (time is null)
            {
                return null;
            }

            TimeOnly localTime = TimeOnly.ParseExact(time, "HH:mm", CultureInfo.InvariantCulture);
            DateTime localDateTime = journeyDate.ToDateTime(localTime, DateTimeKind.Unspecified);

            return TimeZoneInfo.ConvertTimeToUtc(localDateTime, egyptTimeZone);
        }

        var route = await context.Routes.SingleAsync(r => r.Name == CairoAlexandriaRoute);
        var trains = await context.Trains.ToDictionaryAsync(t => t.TrainNumber);
        var stationIds = await context.RouteStations
            .Where(rs => rs.RouteId == route.Id)
            .Select(rs => new { rs.Station.Name, rs.StationId })
            .ToDictionaryAsync(rs => rs.Name, rs => rs.StationId, StringComparer.OrdinalIgnoreCase);

        var journeySeeds = new[]
        {
            new
            {
                TrainNumber = "163",
                Stops = new (string Station, string? Arrival, string? Departure)[]
                {
                    ("Cairo", null, "04:00"),
                    ("Banha", "04:49", "04:55"),
                    ("Quesna", "05:06", "05:07"),
                    ("Berket El-Sabaa", "05:19", "05:34"),
                    ("Tanta", "05:52", "05:57"),
                    ("Itay El-Barud", "06:28", "06:30"),
                    ("Damanhour", "06:51", "06:55"),
                    ("Sidi Gaber", "07:36", "07:43"),
                    ("Alexandria", "07:50", null)
                }
            },

            new
            {
                TrainNumber = "903",
                Stops = new (string Station, string? Arrival, string? Departure)[]
                {
                    ("Cairo", null, "06:00"),
                    ("Banha", "06:39", "06:44"),
                    ("Quesna", "06:56", "06:58"),
                    ("Berket El-Sabaa", "07:10", "07:12"),
                    ("Tanta", "07:30", "07:34"),
                    ("Kafr El-Zayat", "07:51", "07:53"),
                    ("Itay El-Barud", "08:11", "08:13"),
                    ("Damanhour", "08:34", "08:37"),
                    ("Sidi Gaber", "09:21", "09:23"),
                    ("Alexandria", "09:30", null)
                }
            },

            new
            {
                TrainNumber = "2025",
                Stops = new (string Station, string? Arrival, string? Departure)[]
                {
                    ("Cairo", null, "08:00"),
                    ("Sidi Gaber", "10:20", "10:23"),
                    ("Alexandria", "10:30", null)
                }
            },

            new
            {
                TrainNumber = "901",
                Stops = new (string Station, string? Arrival, string? Departure)[]
                {
                    ("Cairo", null, "08:10"),
                    ("Banha", "08:49", "08:52"),
                    ("Tanta", "09:27", "09:30"),
                    ("Damanhour", "10:18", "10:21"),
                    ("Sidi Gaber", "11:02", "11:08"),
                    ("Alexandria", "11:15", null)
                }
            },

            new
            {
                TrainNumber = "3023",
                Stops = new (string Station, string? Arrival, string? Departure)[]
                {
                    ("Cairo", null, "17:00"),
                    ("Banha", "17:36", "17:40"),
                    ("Tanta", "18:10", "18:15"),
                    ("Damanhour", "18:58", "19:03"),
                    ("Sidi Gaber", "19:40", "19:48"),
                    ("Alexandria", "19:55", null)
                }
            }
        };

        foreach (var seed in journeySeeds)
        {
            var train = trains[seed.TrainNumber];
            var journey = await context.Journeys
                .Include(j => j.JourneyStops)
                .FirstOrDefaultAsync(j =>
                    j.TrainId == train.Id &&
                    j.RouteId == route.Id &&
                    j.JourneyDate == journeyDate);

            if (journey is not null && journey.JourneyStops.Count > 0)
            {
                continue;
            }

            if (journey is null)
            {
                journey = new Journey
                {
                    JourneyDate = journeyDate,
                    Status = JourneyStatus.Scheduled,
                    TrainId = train.Id,
                    RouteId = route.Id
                };
                context.Journeys.Add(journey);
            }

            for (int i = 0; i < seed.Stops.Length; i++)
            {
                var stop = seed.Stops[i];
                journey.JourneyStops.Add(new JourneyStop
                {
                    StationId = stationIds[stop.Station],
                    StopOrder = i + 1,
                    ScheduledArrival = ConvertToUtc(stop.Arrival),
                    ScheduledDeparture = ConvertToUtc(stop.Departure)
                });
            }

            await context.SaveChangesAsync();
        }
    }

    public static async Task SeedFaresAsync(
        ApplicationDbContext context,
        IConfiguration configuration,
        ILogger logger)
    {
        int routeId = await context.Routes
            .Where(r => r.Name == CairoAlexandriaRoute)
            .Select(r => r.Id)
            .SingleAsync();

        var stationIds = await context.RouteStations
            .Where(rs => rs.RouteId == routeId)
            .Select(rs => new { rs.Station.Name, rs.StationId })
            .ToDictionaryAsync(rs => rs.Name, rs => rs.StationId, StringComparer.OrdinalIgnoreCase);

        var trainTypeIds = await context.TrainTypes
            .ToDictionaryAsync(t => t.Name, t => t.Id, StringComparer.OrdinalIgnoreCase);

        int[] routeStationIds = stationIds.Values.ToArray();
        var storedFares = await context.Fares
            .Where(f => routeStationIds.Contains(f.OriginStationId) &&
                        routeStationIds.Contains(f.DestinationStationId))
            .Select(f => new { f.TrainTypeId, f.OriginStationId, f.DestinationStationId, f.TravelClass })
            .ToListAsync();
        var fareKeys = storedFares
            .Select(f => (f.TrainTypeId, f.OriginStationId, f.DestinationStationId, f.TravelClass))
            .ToHashSet();

        foreach (var entry in configuration.GetSection("FareSeed").GetChildren())
        {
            if (!trainTypeIds.TryGetValue(entry["TrainType"] ?? string.Empty, out int trainTypeId) ||
                !stationIds.TryGetValue(entry["Origin"] ?? string.Empty, out int originId) ||
                !stationIds.TryGetValue(entry["Destination"] ?? string.Empty, out int destinationId) ||
                originId == destinationId ||
                !Enum.TryParse(entry["TravelClass"], true, out TravelClass travelClass) ||
                !Enum.IsDefined(travelClass) ||
                !string.Equals(entry["TravelClass"], travelClass.ToString(), StringComparison.OrdinalIgnoreCase) ||
                !decimal.TryParse(entry["Price"], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal price) ||
                price < 0 || price > 99_999_999.99m || decimal.Round(price, 2) != price)
            {
                logger.LogWarning("Fare seed entry {Entry} is incomplete or invalid and was skipped.", entry.Path);
                continue;
            }

            if (fareKeys.Add((trainTypeId, originId, destinationId, travelClass)))
            {
                context.Fares.Add(new Fare
                {
                    TrainTypeId = trainTypeId,
                    OriginStationId = originId,
                    DestinationStationId = destinationId,
                    TravelClass = travelClass,
                    Price = price
                });
            }
        }

        await context.SaveChangesAsync();

        int cairoId = stationIds["Cairo"];
        int alexandriaId = stationIds["Alexandria"];

        foreach (var trainTypeName in Trains.Select(t => t.TrainTypeName).Distinct())
        {
            int trainTypeId = trainTypeIds[trainTypeName];
            var missingClasses = Enum.GetValues<TravelClass>()
                .Where(travelClass => !fareKeys.Contains((trainTypeId, cairoId, alexandriaId, travelClass)))
                .ToArray();

            if (missingClasses.Length > 0)
            {
                logger.LogWarning(
                    "Missing Cairo to Alexandria base fares for {TrainType} classes {TravelClasses}. Supply verified fares for the classes offered.",
                    trainTypeName,
                    string.Join(", ", missingClasses));
            }
        }
    }
}
