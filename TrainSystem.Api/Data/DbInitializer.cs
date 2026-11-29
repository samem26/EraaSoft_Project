using Microsoft.EntityFrameworkCore;
using TrainSystem.Api.Models;
using TrainSystem.Api.Models.Enums;

namespace TrainSystem.Api.Data;

public static class DbInitializer
{
    public static async Task SeedStationsAsync(ApplicationDbContext context)
    {
        var stations = new (string Name, string City)[]
        {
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
        };

        foreach (var station in stations)
        {
            bool exists = await context.Stations.AnyAsync(
                s => s.Name == station.Name);

            if (!exists)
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

    public static async Task SeedCairoAlexandriaRouteAsync(
        ApplicationDbContext context)
    {
        string routeName = "Cairo - Alexandria";

        bool routeExists = await context.Routes
            .AnyAsync(r => r.Name == routeName);

        if (routeExists)
            return;

        string[] stationNames =
        {
            "Cairo",
            "Zawya Hamraa",
            "Shubra El-Kheima",
            "Meet Halfa",
            "Qalyub",
            "Qaha",
            "Toukh",
            "Sandanhour",
            "Banha",
            "Arab Raml",
            "Quesna",
            "Berket El-Sabaa",
            "Abo Mashhour",
            "Tanta",
            "Kafr El-Zayat",
            "Tawfiqia",
            "Itay El-Barud",
            "Damanhour",
            "Abo Hummus",
            "Kafr El-Dawwar",
            "Sidi Gaber",
            "Hadra",
            "Alexandria"
        };

        var stations = await context.Stations
            .Where(s => stationNames.Contains(s.Name))
            .ToListAsync();

        if (stations.Count != stationNames.Length)
        {
            throw new InvalidOperationException(
                "Some stations are missing from the database.");
        }

        var route = new TrainSystem.Api.Models.Route
        {
            Name = routeName
        };

        context.Routes.Add(route);
        await context.SaveChangesAsync();

        var routeStations = new List<RouteStation>();

        for (int i = 0; i < stationNames.Length; i++)
        {
            var station = stations.First(
                s => s.Name == stationNames[i]);

            routeStations.Add(new RouteStation
            {
                RouteId = route.Id,
                StationId = station.Id,
                StopOrder = i + 1
            });
        }

        context.RouteStations.AddRange(routeStations);
        await context.SaveChangesAsync();
    }


    public static async Task SeedTrainTypesAsync(ApplicationDbContext context)
    {
        var trainTypes = new (string Name, string Description)[]
        {
        ("Talgo", "Talgo high-speed luxury train"),
        ("VIP", "VIP air-conditioned train"),
        ("Spanish AC", "Spanish air-conditioned train"),
        ("Russian AC", "Russian air-conditioned train"),
        ("Russian", "Russian passenger train"),
        ("Ordinary", "Ordinary passenger train")
        };

        foreach (var trainType in trainTypes)
        {
            bool exists = await context.TrainTypes.AnyAsync(
                t => t.Name == trainType.Name);

            if (!exists)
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
        var trains = new (string TrainNumber, int Capacity, int TrainTypeId)[]
        {
        ("163", 500, 5),
        ("903", 400, 3),
        ("2025", 490, 1),
        ("901", 400, 2),
        ("3023", 500, 4)
        };

        foreach (var train in trains)
        {
            bool exists = await context.Trains.AnyAsync(
                t => t.TrainNumber == train.TrainNumber);

            if (!exists)
            {
                context.Trains.Add(new Train
                {
                    TrainNumber = train.TrainNumber,
                    Capacity = train.Capacity,
                    TrainTypeId = train.TrainTypeId
                });
            }
        }

        await context.SaveChangesAsync();
    }


    public static async Task SeedJourneysAsync(ApplicationDbContext context)
    {
        TimeZoneInfo egyptTimeZone;

        try
        {
            egyptTimeZone = TimeZoneInfo.FindSystemTimeZoneById(
                "Egypt Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            egyptTimeZone = TimeZoneInfo.FindSystemTimeZoneById(
                "Africa/Cairo");
        }

        DateOnly journeyDate = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.UtcNow,
                egyptTimeZone)).AddDays(1);

        DateTime? ConvertToUtc(string? time)
        {
            if (time == null)
                return null;

            TimeOnly localTime = TimeOnly.ParseExact(time, "HH:mm");

            DateTime localDateTime = journeyDate.ToDateTime(
                localTime,
                DateTimeKind.Unspecified);

            return TimeZoneInfo.ConvertTimeToUtc(
                localDateTime,
                egyptTimeZone);
        }

        string routeName = "Cairo - Alexandria";

        var route = await context.Routes
            .FirstOrDefaultAsync(r => r.Name == routeName);

        if (route == null)
            throw new InvalidOperationException("Route not found.");

        var trains = await context.Trains
            .ToDictionaryAsync(t => t.TrainNumber);

        var stations = await context.Stations
            .ToDictionaryAsync(s => s.Name);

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
            if (!trains.TryGetValue(seed.TrainNumber, out var train))
                throw new InvalidOperationException(
                    $"Train {seed.TrainNumber} not found.");

            bool exists = await context.Journeys.AnyAsync(j =>
                j.TrainId == train.Id &&
                j.RouteId == route.Id &&
                j.JourneyDate == journeyDate);

            if (exists)
                continue;

            var journey = new Journey
            {
                JourneyDate = journeyDate,
                Status = JourneyStatus.Scheduled,
                TrainId = train.Id,
                RouteId = route.Id
            };

            context.Journeys.Add(journey);
            await context.SaveChangesAsync();

            var journeyStops = new List<JourneyStop>();

            for (int i = 0; i < seed.Stops.Length; i++)
            {
                var stop = seed.Stops[i];

                if (!stations.TryGetValue(stop.Station, out var station))
                    throw new InvalidOperationException(
                        $"Station {stop.Station} not found.");

                journeyStops.Add(new JourneyStop
                {
                    JourneyId = journey.Id,
                    StationId = station.Id,
                    StopOrder = i + 1,
                    ScheduledArrival = ConvertToUtc(stop.Arrival),
                    ScheduledDeparture = ConvertToUtc(stop.Departure)
                });
            }

            context.JourneyStops.AddRange(journeyStops);
            await context.SaveChangesAsync();
        }
    }
    public static async Task SeedFaresAsync(ApplicationDbContext context)
    {
        var route = await context.Routes
            .Include(r => r.RouteStations)
            .ThenInclude(rs => rs.Station)
            .FirstOrDefaultAsync(r => r.Name == "Cairo - Alexandria");

        if (route == null)
            throw new InvalidOperationException("Route not found.");

        var routeStations = route.RouteStations
            .OrderBy(rs => rs.StopOrder)
            .ToList();

        if (routeStations.Count < 2)
            throw new InvalidOperationException(
                "The route must contain at least two stations.");

        int firstStationId = routeStations.First().StationId;
        int lastStationId = routeStations.Last().StationId;

        // Use the existing Cairo-Alexandria fares as the base prices.
        var fullRouteFares = await context.Fares
            .Where(f =>
                f.OriginStationId == firstStationId &&
                f.DestinationStationId == lastStationId)
            .ToListAsync();

        if (fullRouteFares.Count == 0)
            throw new InvalidOperationException(
                "Full route fares were not found. Seed the base fares first.");

        var existingFares = await context.Fares
            .Select(f => new
            {
                f.TrainTypeId,
                f.OriginStationId,
                f.DestinationStationId,
                f.TravelClass
            })
            .ToListAsync();

        var existingKeys = existingFares
            .Select(f => (
                f.TrainTypeId,
                f.OriginStationId,
                f.DestinationStationId,
                f.TravelClass))
            .ToHashSet();

        int totalSegments = routeStations.Count - 1;

        var newFares = new List<Fare>();

        foreach (var baseFare in fullRouteFares)
        {
            for (int i = 0; i < routeStations.Count; i++)
            {
                for (int j = 0; j < routeStations.Count; j++)
                {
                    // A passenger cannot travel from a station to itself.
                    if (i == j)
                        continue;

                    var origin = routeStations[i];
                    var destination = routeStations[j];

                    var key = (
                        baseFare.TrainTypeId,
                        origin.StationId,
                        destination.StationId,
                        baseFare.TravelClass);

                    // Avoid duplicate fares.
                    if (!existingKeys.Add(key))
                        continue;

                    int segmentCount = Math.Abs(
                        destination.StopOrder - origin.StopOrder);

                    // Estimated fare based on the number of route segments.
                    decimal rawPrice =
                        baseFare.Price * segmentCount / totalSegments;

                    // Round to the nearest 5 EGP.
                    decimal price = Math.Round(
                        rawPrice / 5m,
                        MidpointRounding.AwayFromZero) * 5m;

                    // Minimum estimated fare.
                    if (price < 10m)
                        price = 10m;

                    newFares.Add(new Fare
                    {
                        TrainTypeId = baseFare.TrainTypeId,
                        OriginStationId = origin.StationId,
                        DestinationStationId = destination.StationId,
                        TravelClass = baseFare.TravelClass,
                        Price = price
                    });
                }
            }
        }

        if (newFares.Count > 0)
        {
            context.Fares.AddRange(newFares);
            await context.SaveChangesAsync();
        }
    }
}