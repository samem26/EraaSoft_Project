
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using TrainSystem.Api.Data;
using TrainSystem.Api.Models;
using TrainSystem.Api.Models.Enums;

namespace TrainSystem.Api.Controllers;

[ApiController]
[Route("api/station-officer")]
[Authorize(Roles = "StationOfficer")]
public class StationOfficerController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IStringLocalizer _localizer;

    public StationOfficerController(
        ApplicationDbContext context,
        IStringLocalizerFactory factory)
    {
        _context = context;

        _localizer = factory.Create(
            "LocalizationController",
            "TrainSystem.Api");
    }

    [HttpGet("station")]
    public async Task<IActionResult> GetAssignedStation()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");

        var officer = await _context.Users.Where(user => user.Id == userId)
            .Select(user => new
            {
                Station = user.Station == null ? null : new { user.Station.Id, user.Station.Name, user.Station.City }
            })
            .FirstOrDefaultAsync();

        if (officer == null)
        {
            return Unauthorized();
        }

        return Ok(officer);
    }

    [HttpGet("journeys")]
    public async Task<IActionResult> GetJourneys([FromQuery] DateOnly? date)
    {
        if (date == null || date == DateOnly.MinValue || date == DateOnly.MaxValue)
        {
            return BadRequest(_localizer["ValidStationDate"].Value);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");

        var officer = await _context.Users.Where(user => user.Id == userId)
            .Select(user => new { user.StationId })
            .FirstOrDefaultAsync();

        if (officer == null)
        {
            return Unauthorized();
        }

        if (officer.StationId == null)
        {
            return BadRequest(_localizer["StationAssignmentRequired"].Value);
        }

        var dayStart = StartOfDayUtc(date.Value);
        var dayEnd = StartOfDayUtc(date.Value.AddDays(1));
        var conflicts = StopsWithChronologyConflict(DateTime.UtcNow);

        var stops = await _context.JourneyStops.AsNoTracking()
            .Where(stop => stop.StationId == officer.StationId &&
                ((stop.ScheduledArrival >= dayStart && stop.ScheduledArrival < dayEnd) ||
                 (stop.ScheduledDeparture >= dayStart && stop.ScheduledDeparture < dayEnd) ||
                 (stop.ScheduledArrival == null && stop.ScheduledDeparture == null &&
                  stop.Journey.JourneyDate == date.Value)))
            .OrderBy(stop => stop.ScheduledArrival ?? stop.ScheduledDeparture)
            .ThenBy(stop => stop.Id)
            .Select(stop => new
            {
                Stop = stop,
                stop.Journey.JourneyDate,
                stop.Journey.Status,
                stop.Journey.Train.TrainNumber,
                TrainType = stop.Journey.Train.TrainType.Name,
                Station = stop.Station.Name,
                IsIntermediate = stop.Journey.JourneyStops.Any(other => other.StopOrder < stop.StopOrder) &&
                    stop.Journey.JourneyStops.Any(other => other.StopOrder > stop.StopOrder),
                HasChronologyConflict = conflicts.Contains(stop.Id),
                Events = stop.StationReports.Select(report => report.EventType).ToList()
            })
            .ToListAsync();

        var today = Journey.TodayInEgypt();

        return Ok(stops.Select(row => new
        {
            row.Stop.JourneyId,
            row.JourneyDate,
            row.TrainNumber,
            row.TrainType,
            row.Station,
            Status = row.Status.ToString(),
            ScheduledArrival = AsUtc(row.Stop.ScheduledArrival),
            ScheduledDeparture = AsUtc(row.Stop.ScheduledDeparture),
            ExpectedArrival = AsUtc(row.Stop.ExpectedArrival),
            ExpectedDeparture = AsUtc(row.Stop.ExpectedDeparture),
            ActualArrival = AsUtc(row.Stop.ActualArrival),
            ActualDeparture = AsUtc(row.Stop.ActualDeparture),
            Events = row.Events.Select(eventType => eventType.ToString()),
            AvailableEvents = !row.HasChronologyConflict && CanReport(row.JourneyDate, row.Status, today)
                ? Enum.GetValues<StationEventType>()
                    .Where(eventType => CanRecord(row.Stop, eventType, row.Events, row.IsIntermediate))
                    .Select(eventType => eventType.ToString()).ToArray()
                : Array.Empty<string>()
        }));
    }

    [HttpGet("reports")]
    public async Task<IActionResult> GetMyReports()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var reports = await _context.StationReports.Where(report => report.OfficerId == userId)
            .OrderByDescending(report => report.ReportedAt)
            .ThenByDescending(report => report.Id)
            .Select(report => new
            {
                report.Id,
                report.JourneyStop.JourneyId,
                report.JourneyStop.Journey.JourneyDate,
                report.JourneyStop.Journey.Train.TrainNumber,
                Station = report.JourneyStop.Station.Name,
                report.EventType,
                report.OccurredAt,
                report.ReportedAt
            })
            .ToListAsync();

        return Ok(reports.Select(report => new
        {
            report.Id,
            report.JourneyId,
            report.JourneyDate,
            report.TrainNumber,
            report.Station,
            EventType = report.EventType.ToString(),
            OccurredAt = AsUtc(report.OccurredAt),
            ReportedAt = AsUtc(report.ReportedAt)
        }));
    }

    [HttpPost("reports")]
    public async Task<IActionResult> Create(StationEventRequest request)
    {
        if (request.JourneyId <= 0 || !Enum.TryParse(request.EventType, true, out StationEventType eventType) ||
            !string.Equals(request.EventType, Enum.GetName(eventType), StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(_localizer["ValidJourneyStationEvent"].Value);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        if (!await _context.AcquireTransactionLockAsync(ApplicationDbContext.RailwayDataLock))
        {
            return Conflict(_localizer["RailwayDataUpdating"].Value);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");

        var officer = await _context.Users.Where(user => user.Id == userId)
            .Select(user => new { user.Id, user.StationId })
            .FirstOrDefaultAsync();

        if (officer == null)
        {
            return Unauthorized();
        }

        if (officer.StationId == null)
        {
            return BadRequest(_localizer["StationAssignmentRequired"].Value);
        }

        var journey = await _context.Journeys
            .Include(item => item.JourneyStops)
            .ThenInclude(stop => stop.StationReports)
            .FirstOrDefaultAsync(item => item.Id == request.JourneyId);

        var stop = journey?.JourneyStops.FirstOrDefault(item => item.StationId == officer.StationId);

        if (journey == null || stop == null)
        {
            return NotFound(_localizer["JourneyDoesNotServeStation"].Value);
        }

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, Journey.EgyptTimeZone()));

        if (!CanReport(journey.JourneyDate, journey.Status, today))
        {
            return Conflict(_localizer["JourneyReportsNotOpen"].Value);
        }

        bool isIntermediate = journey.JourneyStops.Any(item => item.StopOrder < stop.StopOrder) &&
            journey.JourneyStops.Any(item => item.StopOrder > stop.StopOrder);

        var events = stop.StationReports.Select(report => report.EventType).ToList();

        if (!CanRecord(stop, eventType, events, isIntermediate))
        {
            return Conflict(_localizer["StationEventUnavailable"].Value);
        }

        if (await StopsWithChronologyConflict(now).ContainsAsync(stop.Id))
        {
            return Conflict(_localizer["StationEventChronologyConflict"].Value);
        }

        // Recorded movement can close boarding at earlier stops while a booking is in progress.
        if (!await _context.LockJourneySeatsAsync(journey.Id, HttpContext.RequestAborted))
        {
            return Conflict(_localizer["JourneySeatsUpdating"].Value);
        }

        if (eventType == StationEventType.Arrival)
        {
            stop.ActualArrival = now;
        }
        else if (eventType == StationEventType.Departure)
        {
            stop.ActualDeparture = now;
        }

        var report = new StationReport
        {
            OfficerId = officer.Id,
            JourneyStopId = stop.Id,
            EventType = eventType,
            OccurredAt = now,
            ReportedAt = now
        };

        _context.StationReports.Add(report);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return StatusCode(StatusCodes.Status201Created, new { report.Id, EventType = eventType.ToString(), report.OccurredAt });
    }

    private IQueryable<int> StopsWithChronologyConflict(DateTime time)
    {
        return _context.JourneyStops.Where(stop =>
            stop.ActualArrival > time || stop.StationReports.Any(report => report.OccurredAt > time) ||
            stop.Journey.JourneyStops.Any(other =>
                (other.StopOrder < stop.StopOrder &&
                 (other.ActualArrival > time || other.ActualDeparture > time ||
                  other.StationReports.Any(report => report.OccurredAt > time))) ||
                (other.StopOrder > stop.StopOrder &&
                 (other.ActualArrival < time || other.ActualDeparture < time ||
                  other.StationReports.Any(report => report.OccurredAt < time)))))
            .Select(stop => stop.Id);
    }

    private static bool CanReport(DateOnly date, JourneyStatus status, DateOnly today)
    {
        return date <= today && (status == JourneyStatus.Scheduled || status == JourneyStatus.InProgress);
    }

    private static bool CanRecord(
        JourneyStop stop,
        StationEventType eventType,
        List<StationEventType> events,
        bool isIntermediate)
    {
        if (events.Contains(eventType) || events.Contains(StationEventType.Passage) || stop.ActualDeparture.HasValue ||
            events.Contains(StationEventType.Departure))
        {
            return false;
        }

        switch (eventType)
        {
            case StationEventType.Arrival:
                return stop.ScheduledArrival.HasValue && !stop.ActualArrival.HasValue;
            case StationEventType.Departure:
                return stop.ScheduledDeparture.HasValue;
            case StationEventType.Passage:
                return isIntermediate && !stop.ActualArrival.HasValue && !events.Contains(StationEventType.Arrival);
            default:
                return false;
        }
    }

    private static DateTime StartOfDayUtc(DateOnly date)
    {
        var timeZone = Journey.EgyptTimeZone();
        var midnight = date.ToDateTime(TimeOnly.MinValue);

        if (timeZone.IsInvalidTime(midnight))
        {
            midnight = midnight.AddHours(1);
        }

        return TimeZoneInfo.ConvertTimeToUtc(midnight, timeZone);
    }

    private static DateTime? AsUtc(DateTime? time)
    {
        return time.HasValue ? DateTime.SpecifyKind(time.Value, DateTimeKind.Utc) : null;
    }
}

public class StationEventRequest
{
    public int JourneyId { get; set; }
    public string? EventType { get; set; }
}
