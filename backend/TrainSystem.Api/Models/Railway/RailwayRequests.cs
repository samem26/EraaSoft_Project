using System.ComponentModel.DataAnnotations;
using TrainSystem.Api.Models.Enums;

namespace TrainSystem.Api.Models.Railway;

public class StationRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(100)]
    public string? City { get; set; }
}

public class TrainTypeRequest
{
    [Required, StringLength(50)]
    public string Name { get; set; } = string.Empty;

    [StringLength(250)]
    public string? Description { get; set; }
}

public class TrainRequest
{
    [Required, StringLength(20)]
    public string TrainNumber { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int? Capacity { get; set; }

    [Range(1, int.MaxValue)]
    public int TrainTypeId { get; set; }
}

public class RouteRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;
}

public class RouteStationRequest
{
    [Range(1, int.MaxValue)]
    public int RouteId { get; set; }

    [Range(1, int.MaxValue)]
    public int StationId { get; set; }

    [Range(1, int.MaxValue)]
    public int StopOrder { get; set; }
}

public class ScheduleRequest
{
    [Range(1, int.MaxValue)]
    public int TrainId { get; set; }

    [Range(1, int.MaxValue)]
    public int OriginStationId { get; set; }

    [Range(1, int.MaxValue)]
    public int DestinationStationId { get; set; }

    [Required]
    public TimeOnly? DepartureTime { get; set; }

    [Required]
    public TimeOnly? ArrivalTime { get; set; }

    [Range(0, 1)]
    public int ArrivalDayOffset { get; set; }

    [Required, StringLength(50)]
    public string ScheduleKind { get; set; } = "RecurringTemplate";
}

public class JourneyRequest
{
    [Range(1, int.MaxValue)]
    public int TrainId { get; set; }

    [Range(1, int.MaxValue)]
    public int RouteId { get; set; }

    public DateOnly JourneyDate { get; set; }

    public JourneyStatus Status { get; set; } = JourneyStatus.Scheduled;
}

public class JourneyStopRequest
{
    [Range(1, int.MaxValue)]
    public int JourneyId { get; set; }

    [Range(1, int.MaxValue)]
    public int StationId { get; set; }

    [Range(1, int.MaxValue)]
    public int StopOrder { get; set; }

    public DateTimeOffset? ScheduledArrival { get; set; }
    public DateTimeOffset? ScheduledDeparture { get; set; }
}

public class FareRequest
{
    [Range(1, int.MaxValue)]
    public int TrainTypeId { get; set; }

    [Range(1, int.MaxValue)]
    public int OriginStationId { get; set; }

    [Range(1, int.MaxValue)]
    public int DestinationStationId { get; set; }

    [Required, StringLength(20)]
    public string TravelClass { get; set; } = string.Empty;

    [Required]
    [Range(typeof(decimal), "0", "99999999.99", ParseLimitsInInvariantCulture = true)]
    public decimal? Price { get; set; }

    [Range(typeof(decimal), "0", "99999999.99", ParseLimitsInInvariantCulture = true)]
    public decimal? PriceMax { get; set; }
}
