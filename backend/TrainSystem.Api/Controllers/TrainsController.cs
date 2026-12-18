
using System.Data;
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
public class TrainsController : ControllerBase
{
    private readonly IRepository<Train> _repository;
    private readonly ApplicationDbContext _context;
    private readonly IStringLocalizer _localizer;

    public TrainsController(
        IRepository<Train> repository,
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
    public async Task<ActionResult<List<Train>>> GetAll()
    {
        var items = await _repository.GetAllAsync();
        return Ok(items);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Train>> GetById(int id)
    {
        var train = await _repository.GetByIdAsync(id);

        if (train == null)
        {
            return NotFound();
        }

        return Ok(train);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<Train>> Create(TrainRequest request)
    {
        if (!await _context.TrainTypes.AnyAsync(type => type.Id == request.TrainTypeId))
        {
            return BadRequest(_localizer["TrainTypeNotExist"].Value);
        }

        string trainNumber = request.TrainNumber.Trim();

        if (await _repository.ExistsAsync(item => item.TrainNumber == trainNumber))
        {
            return Conflict(_localizer["TrainNumberAlreadyExists"].Value);
        }

        var train = new Train
        {
            TrainNumber = trainNumber,
            TrainTypeId = request.TrainTypeId,
            Capacity = request.Capacity
        };

        await _repository.AddAsync(train);
        await _repository.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = train.Id }, train);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, TrainRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        if (!await _context.AcquireTransactionLockAsync(ApplicationDbContext.RailwayDataLock))
        {
            return Conflict(_localizer["RailwayDataUpdating"].Value);
        }

        var train = await _repository.GetByIdAsync(id);

        if (train == null)
        {
            return NotFound();
        }

        if (!await _context.TrainTypes.AnyAsync(type => type.Id == request.TrainTypeId))
        {
            return BadRequest(_localizer["TrainTypeNotExist"].Value);
        }

        string trainNumber = request.TrainNumber.Trim();

        if (await _repository.ExistsAsync(item => item.Id != id && item.TrainNumber == trainNumber))
        {
            return Conflict(_localizer["TrainNumberAlreadyExists"].Value);
        }

        if (train.TrainNumber != trainNumber || train.TrainTypeId != request.TrainTypeId)
        {
            if (await _context.Journeys.AnyAsync(journey => journey.TrainId == id))
            {
                return Conflict(_localizer["TrainUsedByJourneyCannotChange"].Value);
            }
        }

        if (train.Capacity != request.Capacity)
        {
            int capacity = request.Capacity.GetValueOrDefault();

            if (capacity < train.Capacity.GetValueOrDefault())
            {
                var journeyIds = await _context.Journeys
                    .Where(journey => journey.TrainId == id &&
                        journey.Status == JourneyStatus.Scheduled &&
                        journey.JourneyStops.Any())
                    .OrderBy(journey => journey.Id)
                    .Select(journey => journey.Id)
                    .ToListAsync();

                foreach (int journeyId in journeyIds)
                {
                    if (!await _context.LockJourneySeatsAsync(
                        journeyId,
                        HttpContext.RequestAborted,
                        capacity + 1))
                    {
                        return Conflict(_localizer["JourneySeatsUpdating"].Value);
                    }
                }
            }

            if (await _context.Tickets.AnyAsync(ticket =>
                ticket.Journey.TrainId == id &&
                !ticket.IsCancelled &&
                ticket.SeatNumber > capacity))
            {
                return Conflict(_localizer["TrainCapacityExcludesReservedSeat"].Value);
            }
        }

        train.TrainNumber = trainNumber;
        train.TrainTypeId = request.TrainTypeId;
        train.Capacity = request.Capacity;

        _repository.Update(train);
        await _repository.SaveChangesAsync();

        await transaction.CommitAsync();

        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var train = await _repository.GetByIdAsync(id);

        if (train == null)
        {
            return NotFound();
        }

        if (await _context.Journeys.AnyAsync(journey => journey.TrainId == id) ||
            await _context.TrainScheduleTemplates.AnyAsync(schedule => schedule.TrainId == id))
        {
            return Conflict(_localizer["TrainUsedByJourneysOrSchedules"].Value);
        }

        _repository.Remove(train);
        await _repository.SaveChangesAsync();

        await transaction.CommitAsync();

        return NoContent();
    }
}
