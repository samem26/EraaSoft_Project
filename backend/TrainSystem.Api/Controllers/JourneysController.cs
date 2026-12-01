using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrainSystem.Api.Data;
using TrainSystem.Api.Models;
using TrainSystem.Api.Models.Enums;
using TrainSystem.Api.Models.Railway;
using TrainSystem.Api.Repositories;
using TrainSystem.Api.Services;

namespace TrainSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class JourneysController : ControllerBase
{
    private readonly IRepository<Journey> _repository;
    private readonly ApplicationDbContext _context;

    public JourneysController(IRepository<Journey> repository, ApplicationDbContext context)
    {
        _repository = repository;
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<List<Journey>>> GetAll()
    {
        return Ok(await _repository.GetAllAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Journey>> GetById(int id)
    {
        var journey = await _repository.GetByIdAsync(id);
        if (journey == null)
        {
            return NotFound();
        }

        return Ok(journey);
    }

    [Authorize(Roles = "Passenger")]
    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] int originStationId, [FromQuery] int destinationStationId,
        [FromQuery] DateOnly? date)
    {
        if (originStationId <= 0 || destinationStationId <= 0 || originStationId == destinationStationId ||
            date == null || date == DateOnly.MinValue)
        {
            return BadRequest("Choose two different stations and a journey date.");
        }

        var journeys = await (
            from origin in _context.JourneyStops
            join destination in _context.JourneyStops on origin.JourneyId equals destination.JourneyId
            where origin.StationId == originStationId && destination.StationId == destinationStationId &&
                origin.StopOrder < destination.StopOrder && origin.Journey.JourneyDate == date.Value
            orderby origin.ScheduledDeparture ?? origin.ScheduledArrival, origin.JourneyId
            select new
            {
                origin.JourneyId,
                origin.Journey.JourneyDate,
                origin.Journey.Train.TrainNumber,
                TrainType = origin.Journey.Train.TrainType.Name,
                OriginStation = origin.Station.Name,
                DestinationStation = destination.Station.Name,
                origin.Journey.Status,
                origin.ScheduledDeparture,
                destination.ScheduledArrival
            }).ToListAsync();

        return Ok(journeys.Select(journey => new
        {
            journey.JourneyId,
            journey.JourneyDate,
            journey.TrainNumber,
            journey.TrainType,
            journey.OriginStation,
            journey.DestinationStation,
            Status = journey.Status.ToString(),
            ScheduledDeparture = journey.ScheduledDeparture.HasValue
                ? DateTime.SpecifyKind(journey.ScheduledDeparture.Value, DateTimeKind.Utc) : (DateTime?)null,
            ScheduledArrival = journey.ScheduledArrival.HasValue
                ? DateTime.SpecifyKind(journey.ScheduledArrival.Value, DateTimeKind.Utc) : (DateTime?)null
        }));
    }

    [Authorize(Roles = "Passenger")]
    [HttpGet("{id:int}/availability")]
    public async Task<IActionResult> GetAvailability(int id, [FromQuery] int originStationId,
        [FromQuery] int destinationStationId, [FromServices] IBookingService bookingService)
    {
        if (id <= 0 || originStationId <= 0 || destinationStationId <= 0 || originStationId == destinationStationId)
        {
            return BadRequest("Choose a journey and two different stations.");
        }

        var options = await bookingService.GetBookingOptionsAsync(id, originStationId, destinationStationId);
        if (options == null)
        {
            return NotFound("This journey does not serve the selected segment.");
        }

        return Ok(options);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<Journey>> Create(JourneyRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        if (!await _context.AcquireTransactionLockAsync(ApplicationDbContext.RailwayDataLock))
        {
            return Conflict("Railway data is being updated. Try again.");
        }

        var error = await ValidateJourneyAsync(request, 0);
        if (error != null)
        {
            return error;
        }

        var journey = new Journey
        {
            TrainId = request.TrainId,
            RouteId = request.RouteId,
            JourneyDate = request.JourneyDate,
            Status = request.Status
        };

        await _repository.AddAsync(journey);
        await _repository.SaveChangesAsync();
        await transaction.CommitAsync();
        return CreatedAtAction(nameof(GetById), new { id = journey.Id }, journey);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, JourneyRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        if (!await _context.AcquireTransactionLockAsync(ApplicationDbContext.RailwayDataLock))
        {
            return Conflict("Railway data is being updated. Try again.");
        }

        var journey = await _repository.GetByIdAsync(id);
        if (journey == null)
        {
            return NotFound();
        }

        var error = await ValidateJourneyAsync(request, id);
        if (error != null)
        {
            return error;
        }

        if (journey.Status == JourneyStatus.Completed || journey.Status == JourneyStatus.Cancelled)
        {
            return Conflict("Completed or cancelled journeys cannot be changed.");
        }

        if (journey.Status == JourneyStatus.InProgress && request.Status == JourneyStatus.Scheduled)
        {
            return Conflict("A journey already in progress cannot return to scheduled.");
        }

        if (journey.TrainId != request.TrainId || journey.RouteId != request.RouteId ||
            journey.JourneyDate != request.JourneyDate)
        {
            if (journey.Status != JourneyStatus.Scheduled || journey.JourneyDate < Journey.TodayInEgypt() ||
                await HasRelatedRecordsAsync(id))
            {
                return Conflict("The train, route or date cannot be changed for a journey with related records or history.");
            }
        }

        if (journey.Status == JourneyStatus.Scheduled && request.Status != JourneyStatus.Scheduled &&
            await _context.JourneyStops.AnyAsync(stop => stop.JourneyId == id))
        {
            if (!await _context.LockJourneySeatsAsync(id, HttpContext.RequestAborted))
            {
                return Conflict("Seats are being updated. Try again.");
            }
        }

        if (request.Status == JourneyStatus.Cancelled &&
            await _context.Tickets.AnyAsync(ticket => ticket.JourneyId == id && !ticket.IsCancelled))
        {
            return Conflict("This journey has active tickets.");
        }

        journey.TrainId = request.TrainId;
        journey.RouteId = request.RouteId;
        journey.JourneyDate = request.JourneyDate;
        journey.Status = request.Status;
        _repository.Update(journey);
        await _repository.SaveChangesAsync();
        await transaction.CommitAsync();
        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        if (!await _context.AcquireTransactionLockAsync(ApplicationDbContext.RailwayDataLock))
        {
            return Conflict("Railway data is being updated. Try again.");
        }

        var journey = await _repository.GetByIdAsync(id);
        if (journey == null)
        {
            return NotFound();
        }

        if (journey.Status != JourneyStatus.Scheduled || journey.JourneyDate < Journey.TodayInEgypt() ||
            await HasRelatedRecordsAsync(id))
        {
            return Conflict("This journey has related records or service history.");
        }

        _repository.Remove(journey);
        await _repository.SaveChangesAsync();
        await transaction.CommitAsync();
        return NoContent();
    }

    private async Task<ActionResult?> ValidateJourneyAsync(JourneyRequest request, int id)
    {
        if (request.JourneyDate == default || !Enum.IsDefined(request.Status))
        {
            return BadRequest("Supply a journey date and a valid status.");
        }

        if (!await _context.Trains.AnyAsync(train => train.Id == request.TrainId))
        {
            return BadRequest("The train does not exist.");
        }

        if (!await _context.Routes.AnyAsync(route => route.Id == request.RouteId))
        {
            return BadRequest("The route does not exist.");
        }

        if (await _repository.ExistsAsync(journey => journey.Id != id && journey.TrainId == request.TrainId &&
            journey.RouteId == request.RouteId && journey.JourneyDate == request.JourneyDate))
        {
            return Conflict("A journey already exists for that train, route and date.");
        }

        return null;
    }

    private async Task<bool> HasRelatedRecordsAsync(int id)
    {
        return await _context.JourneyStops.AnyAsync(stop => stop.JourneyId == id) ||
            await _context.Tickets.AnyAsync(ticket => ticket.JourneyId == id) ||
            await _context.Notifications.AnyAsync(notification => notification.JourneyId == id);
    }
}
