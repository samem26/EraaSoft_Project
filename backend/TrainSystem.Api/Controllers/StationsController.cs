
using System.Data;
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
public class StationsController : ControllerBase
{
    private readonly IRepository<Station> _stationRepository;
    private readonly ApplicationDbContext _context;
    private readonly IStringLocalizer _localizer;

    public StationsController(
        IRepository<Station> stationRepository,
        ApplicationDbContext context,
        IStringLocalizerFactory factory)
    {
        _stationRepository = stationRepository;
        _context = context;

        _localizer = factory.Create(
            "LocalizationController",
            "TrainSystem.Api");
    }

    [HttpGet]
    public async Task<ActionResult<List<Station>>> GetAll()
    {
        List<Station> stations = await _stationRepository.GetAllAsync();
        return Ok(stations);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Station>> GetById(int id)
    {
        Station? station = await _stationRepository.GetByIdAsync(id);

        if (station == null)
        {
            return NotFound();
        }

        return Ok(station);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<Station>> Create(StationRequest request)
    {
        var name = request.Name.Trim();

        await using var transaction = await _context.Database.BeginTransactionAsync();

        if (!await _context.AcquireTransactionLockAsync(ApplicationDbContext.RailwayDataLock))
        {
            return Conflict(_localizer["RailwayDataUpdating"].Value);
        }

        if (await NameExistsAsync(name, 0))
        {
            return Conflict(_localizer["StationAlreadyExists"].Value);
        }

        var station = new Station
        {
            Name = name,
            City = request.City?.Trim()
        };

        await _stationRepository.AddAsync(station);
        await _stationRepository.SaveChangesAsync();

        await transaction.CommitAsync();

        return CreatedAtAction(nameof(GetById), new { id = station.Id }, station);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, StationRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        if (!await _context.AcquireTransactionLockAsync(ApplicationDbContext.RailwayDataLock))
        {
            return Conflict(_localizer["RailwayDataUpdating"].Value);
        }

        var station = await _stationRepository.GetByIdAsync(id);

        if (station == null)
        {
            return NotFound();
        }

        var name = request.Name.Trim();

        if (station.Name != name)
        {
            if (await NameExistsAsync(name, id))
            {
                return Conflict(_localizer["StationAlreadyExists"].Value);
            }

            if (await _context.JourneyStops.AnyAsync(stop => stop.StationId == id) ||
                await _context.Tickets.AnyAsync(ticket =>
                    ticket.OriginStationId == id || ticket.DestinationStationId == id))
            {
                return Conflict(_localizer["StationCannotBeRenamed"].Value);
            }
        }

        station.Name = name;
        station.City = request.City?.Trim();

        _stationRepository.Update(station);
        await _stationRepository.SaveChangesAsync();

        await transaction.CommitAsync();

        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var station = await _stationRepository.GetByIdAsync(id);

        if (station == null)
        {
            return NotFound();
        }

        if (await _context.RouteStations.AnyAsync(stop => stop.StationId == id) ||
            await _context.JourneyStops.AnyAsync(stop => stop.StationId == id) ||
            await _context.TrainScheduleTemplates.AnyAsync(schedule =>
                schedule.OriginStationId == id || schedule.DestinationStationId == id) ||
            await _context.Fares.AnyAsync(fare =>
                fare.OriginStationId == id || fare.DestinationStationId == id) ||
            await _context.Tickets.AnyAsync(ticket =>
                ticket.OriginStationId == id || ticket.DestinationStationId == id) ||
            await _context.Users.AnyAsync(user => user.StationId == id))
        {
            return Conflict(_localizer["StationUsedByRecords"].Value);
        }

        _stationRepository.Remove(station);
        await _stationRepository.SaveChangesAsync();

        await transaction.CommitAsync();

        return NoContent();
    }

    private async Task<bool> NameExistsAsync(string name, int id)
    {
        string key = StationNames.Key(name);

        var names = await _context.Stations
            .Where(station => station.Id != id)
            .Select(station => station.Name)
            .ToListAsync();

        return names.Any(existing =>
            string.Equals(
                StationNames.Key(existing),
                key,
                StringComparison.OrdinalIgnoreCase));
    }
}
