
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using TrainSystem.Api.Data;
using TrainSystem.Api.Models;
using TrainSystem.Api.Models.Railway;
using TrainSystem.Api.Repositories;

namespace TrainSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SchedulesController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IRepository<TrainScheduleTemplate> _repository;
    private readonly IStringLocalizer _localizer;

    public SchedulesController(
        ApplicationDbContext context,
        IRepository<TrainScheduleTemplate> repository,
        IStringLocalizerFactory factory)
    {
        _context = context;
        _repository = repository;

        _localizer = factory.Create(
            "LocalizationController",
            "TrainSystem.Api");
    }

    [HttpGet]
    public async Task<ActionResult<List<ScheduleResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var schedules = await _context.TrainScheduleTemplates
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

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TrainScheduleTemplate>> GetById(int id)
    {
        var schedule = await _repository.GetByIdAsync(id);
        if (schedule == null)
        {
            return NotFound();
        }

        return Ok(schedule);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<TrainScheduleTemplate>> Create(ScheduleRequest request)
    {
        var error = await ValidateScheduleAsync(request, 0);
        if (error != null)
        {
            return error;
        }

        var schedule = new TrainScheduleTemplate
        {
            TrainId = request.TrainId,
            OriginStationId = request.OriginStationId,
            DestinationStationId = request.DestinationStationId,
            DepartureTime = request.DepartureTime.GetValueOrDefault(),
            ArrivalTime = request.ArrivalTime.GetValueOrDefault(),
            ArrivalDayOffset = request.ArrivalDayOffset,
            ScheduleKind = request.ScheduleKind.Trim()
        };

        await _repository.AddAsync(schedule);
        await _repository.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = schedule.Id }, schedule);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, ScheduleRequest request)
    {
        var schedule = await _repository.GetByIdAsync(id);
        if (schedule == null)
        {
            return NotFound();
        }

        var error = await ValidateScheduleAsync(request, id);
        if (error != null)
        {
            return error;
        }

        schedule.TrainId = request.TrainId;
        schedule.OriginStationId = request.OriginStationId;
        schedule.DestinationStationId = request.DestinationStationId;
        schedule.DepartureTime = request.DepartureTime.GetValueOrDefault();
        schedule.ArrivalTime = request.ArrivalTime.GetValueOrDefault();
        schedule.ArrivalDayOffset = request.ArrivalDayOffset;
        schedule.ScheduleKind = request.ScheduleKind.Trim();

        _repository.Update(schedule);
        await _repository.SaveChangesAsync();

        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var schedule = await _repository.GetByIdAsync(id);
        if (schedule == null)
        {
            return NotFound();
        }

        _repository.Remove(schedule);
        await _repository.SaveChangesAsync();

        return NoContent();
    }

    private async Task<ActionResult?> ValidateScheduleAsync(ScheduleRequest request, int id)
    {
        if (request.OriginStationId == request.DestinationStationId)
        {
            return BadRequest(_localizer["DifferentStations"].Value);
        }

        var departureTime = request.DepartureTime.GetValueOrDefault();
        var arrivalTime = request.ArrivalTime.GetValueOrDefault();

        if (request.ArrivalDayOffset == 0 && arrivalTime <= departureTime)
        {
            return BadRequest(_localizer["SameDayArrivalAfterDeparture"].Value);
        }

        if (!await _context.Trains.AnyAsync(train => train.Id == request.TrainId))
        {
            return BadRequest(_localizer["TrainNotExist"].Value);
        }

        if (!await _context.Stations.AnyAsync(station => station.Id == request.OriginStationId) ||
            !await _context.Stations.AnyAsync(station => station.Id == request.DestinationStationId))
        {
            return BadRequest(_localizer["StationNotExist"].Value);
        }

        if (await _repository.ExistsAsync(schedule => schedule.Id != id &&
            schedule.TrainId == request.TrainId &&
            schedule.OriginStationId == request.OriginStationId &&
            schedule.DestinationStationId == request.DestinationStationId &&
            schedule.DepartureTime == departureTime))
        {
            return Conflict(_localizer["ScheduleAlreadyExists"].Value);
        }

        return null;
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
