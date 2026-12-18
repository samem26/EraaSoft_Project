
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using TrainSystem.Api.Data;
using TrainSystem.Api.Models;
using TrainSystem.Api.Models.Enums;
using TrainSystem.Api.Models.Railway;
using TrainSystem.Api.Repositories;

namespace TrainSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class JourneyStopsController : ControllerBase
{
    private readonly IRepository<JourneyStop> _repository;
    private readonly ApplicationDbContext _context;
    private readonly IStringLocalizer _localizer;

    public JourneyStopsController(
        IRepository<JourneyStop> repository,
        ApplicationDbContext context,
        IStringLocalizerFactory factory)
    {
        _repository = repository;
        _context = context;

        _localizer = factory.Create(
            "LocalizationController",
            "TrainSystem.Api");
    }

    [HttpGet]
    public async Task<ActionResult<List<JourneyStop>>> GetAll()
    {
        var stops = await _repository.GetAllAsync();

        foreach (var stop in stops)
        {
            SetUtcTimes(stop);
        }

        return Ok(stops);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<JourneyStop>> GetById(int id)
    {
        var stop = await _repository.GetByIdAsync(id);

        if (stop == null)
        {
            return NotFound();
        }

        SetUtcTimes(stop);
        return Ok(stop);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<JourneyStop>> Create(
        JourneyStopRequest request)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        if (!await _context.AcquireTransactionLockAsync(
            ApplicationDbContext.RailwayDataLock))
        {
            return Conflict(
                _localizer["RailwayDataUpdating"].Value);
        }

        var error = await ValidateStopAsync(request, 0);

        if (error != null)
        {
            return error;
        }

        var stop = new JourneyStop
        {
            JourneyId = request.JourneyId,
            StationId = request.StationId,
            StopOrder = request.StopOrder,
            ScheduledArrival = request.ScheduledArrival?.UtcDateTime,
            ScheduledDeparture = request.ScheduledDeparture?.UtcDateTime
        };

        await _repository.AddAsync(stop);
        await _repository.SaveChangesAsync();
        await transaction.CommitAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = stop.Id },
            stop);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        JourneyStopRequest request)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        if (!await _context.AcquireTransactionLockAsync(
            ApplicationDbContext.RailwayDataLock))
        {
            return Conflict(
                _localizer["RailwayDataUpdating"].Value);
        }

        var stop = await _repository.GetByIdAsync(id);

        if (stop == null)
        {
            return NotFound();
        }

        if (stop.JourneyId != request.JourneyId)
        {
            var journey = await _context.Journeys.AsNoTracking()
                .FirstAsync(item => item.Id == stop.JourneyId);

            var sourceError = await CheckJourneyAsync(journey);

            if (sourceError != null)
            {
                return sourceError;
            }
        }

        var error = await ValidateStopAsync(request, id);

        if (error != null)
        {
            return error;
        }

        stop.JourneyId = request.JourneyId;
        stop.StationId = request.StationId;
        stop.StopOrder = request.StopOrder;
        stop.ScheduledArrival = request.ScheduledArrival?.UtcDateTime;
        stop.ScheduledDeparture = request.ScheduledDeparture?.UtcDateTime;

        _repository.Update(stop);
        await _repository.SaveChangesAsync();
        await transaction.CommitAsync();

        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        if (!await _context.AcquireTransactionLockAsync(
            ApplicationDbContext.RailwayDataLock))
        {
            return Conflict(
                _localizer["RailwayDataUpdating"].Value);
        }

        var stop = await _repository.GetByIdAsync(id);

        if (stop == null)
        {
            return NotFound();
        }

        var journey = await _context.Journeys.AsNoTracking()
            .FirstAsync(item => item.Id == stop.JourneyId);

        var error = await CheckJourneyAsync(journey);

        if (error != null)
        {
            return error;
        }

        _repository.Remove(stop);
        await _repository.SaveChangesAsync();
        await transaction.CommitAsync();

        return NoContent();
    }

    private async Task<ActionResult?> ValidateStopAsync(
        JourneyStopRequest request,
        int id)
    {
        if (!request.ScheduledArrival.HasValue &&
            !request.ScheduledDeparture.HasValue)
        {
            return BadRequest(
                _localizer["ScheduledArrivalOrDeparture"].Value);
        }

        if (request.ScheduledArrival > request.ScheduledDeparture)
        {
            return BadRequest(
                _localizer["DepartureNotEarlierThanArrival"].Value);
        }

        DateTime? arrival = request.ScheduledArrival?.UtcDateTime;
        DateTime? departure = request.ScheduledDeparture?.UtcDateTime;

        var now = DateTime.UtcNow;

        if (arrival <= now || departure <= now)
        {
            return BadRequest(
                _localizer["StopTimesMustBeFuture"].Value);
        }

        var journey = await _context.Journeys.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == request.JourneyId);

        if (journey == null)
        {
            return BadRequest(
                _localizer["JourneyNotExist"].Value);
        }

        if (!await _context.RouteStations.AnyAsync(stop =>
            stop.RouteId == journey.RouteId &&
            stop.StationId == request.StationId))
        {
            return BadRequest(
                _localizer["StationMustBelongToRoute"].Value);
        }

        if (await _repository.ExistsAsync(stop =>
            stop.Id != id &&
            stop.JourneyId == request.JourneyId &&
            (stop.StationId == request.StationId ||
             stop.StopOrder == request.StopOrder)))
        {
            return Conflict(
                _localizer["JourneyStationOrOrderExists"].Value);
        }

        var start = arrival ?? departure;
        var end = departure ?? arrival;

        if (await _repository.ExistsAsync(stop =>
            stop.Id != id &&
            stop.JourneyId == request.JourneyId &&
            ((stop.StopOrder < request.StopOrder &&
              (stop.ScheduledDeparture ?? stop.ScheduledArrival) > start) ||
             (stop.StopOrder > request.StopOrder &&
              (stop.ScheduledArrival ?? stop.ScheduledDeparture) < end))))
        {
            return BadRequest(
                _localizer["StopTimesFollowOrder"].Value);
        }

        return await CheckJourneyAsync(journey);
    }

    private async Task<ActionResult?> CheckJourneyAsync(
        Journey journey)
    {
        if (journey.Status != JourneyStatus.Scheduled ||
            journey.JourneyDate < Journey.TodayInEgypt())
        {
            return Conflict(
                _localizer["StopsCannotChange"].Value);
        }

        int id = journey.Id;
        var now = DateTime.UtcNow;

        if (await _context.JourneyStops.AnyAsync(stop =>
            stop.JourneyId == id &&
            (stop.ActualArrival.HasValue ||
             stop.ActualDeparture.HasValue ||
             stop.ExpectedArrival.HasValue ||
             stop.ExpectedDeparture.HasValue ||
             stop.ScheduledArrival <= now ||
             stop.ScheduledDeparture <= now ||
             stop.StationReports.Any())) ||
            await _context.Notifications.AnyAsync(
                notification => notification.JourneyId == id))
        {
            return Conflict(
                _localizer["JourneyServiceHistory"].Value);
        }

        if (await _context.JourneyStops.CountAsync(
            stop => stop.JourneyId == id) >= 2)
        {
            if (!await _context.LockJourneySeatsAsync(
                id, HttpContext.RequestAborted))
            {
                return Conflict(
                    _localizer["JourneySeatsUpdating"].Value);
            }
        }

        if (await _context.Tickets.AnyAsync(
            ticket => ticket.JourneyId == id))
        {
            return Conflict(
                _localizer["StopsWithTickets"].Value);
        }

        return null;
    }

    private static void SetUtcTimes(JourneyStop stop)
    {
        stop.ScheduledArrival = AsUtc(stop.ScheduledArrival);
        stop.ScheduledDeparture = AsUtc(stop.ScheduledDeparture);
        stop.ExpectedArrival = AsUtc(stop.ExpectedArrival);
        stop.ExpectedDeparture = AsUtc(stop.ExpectedDeparture);
        stop.ActualArrival = AsUtc(stop.ActualArrival);
        stop.ActualDeparture = AsUtc(stop.ActualDeparture);
    }

    private static DateTime? AsUtc(DateTime? time)
    {
        if (!time.HasValue)
        {
            return null;
        }

        return DateTime.SpecifyKind(
            time.Value,
            DateTimeKind.Utc);
    }
}
