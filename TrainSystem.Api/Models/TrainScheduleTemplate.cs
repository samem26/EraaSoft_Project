namespace TrainSystem.Api.Models;

// A recurring timetable entry without a calendar date or a complete stop list.
public class TrainScheduleTemplate
{
    public int Id { get; set; }
    public TimeOnly DepartureTime { get; set; }
    public TimeOnly ArrivalTime { get; set; }
    public int ArrivalDayOffset { get; set; }
    public string ScheduleKind { get; set; } = string.Empty;
    public bool IntermediateStopsIncluded { get; set; }

    public int TrainId { get; set; }
    public Train Train { get; set; } = null!;

    public int OriginStationId { get; set; }
    public Station OriginStation { get; set; } = null!;

    public int DestinationStationId { get; set; }
    public Station DestinationStation { get; set; } = null!;
}
