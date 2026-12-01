using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrainSystem.Api.Data;

namespace TrainSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SchedulesController(ApplicationDbContext context) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ScheduleResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var schedules = await context.TrainScheduleTemplates
            .AsNoTracking()
            .OrderBy(schedule => schedule.DepartureTime)
            .ThenBy(schedule => schedule.Id)
            .Select(schedule => new ScheduleResponse(
                schedule.Id,
                schedule.TrainId,
                schedule.Train.TrainNumber,
                schedule.Train.TrainType.Name,
                new ScheduleStation(
                    schedule.OriginStationId,
                    StationNames.ArabicDisplayName(schedule.OriginStation.Name)),
                new ScheduleStation(
                    schedule.DestinationStationId,
                    StationNames.ArabicDisplayName(schedule.DestinationStation.Name)),
                schedule.DepartureTime,
                schedule.ArrivalTime,
                schedule.ArrivalDayOffset))
            .ToListAsync(cancellationToken);

        return Ok(schedules);
    }

    public sealed record ScheduleResponse(
        int Id,
        int TrainId,
        string TrainNumber,
        string TrainType,
        ScheduleStation OriginStation,
        ScheduleStation DestinationStation,
        TimeOnly DepartureTime,
        TimeOnly ArrivalTime,
        int ArrivalDayOffset);

    public sealed record ScheduleStation(int Id, string Name);
}
