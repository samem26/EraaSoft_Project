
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
public class RouteStationsController : ControllerBase
{
    private readonly IRepository<RouteStation> _repository;
    private readonly ApplicationDbContext _context;
    private readonly IStringLocalizer _localizer;

    public RouteStationsController(
        IRepository<RouteStation> repository,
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
    public async Task<ActionResult<List<RouteStation>>> GetAll()
    {
        var items = await _repository.GetAllAsync();
        return Ok(items);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<RouteStation>> GetById(int id)
    {
        var routeStation = await _repository.GetByIdAsync(id);
        if (routeStation == null)
        {
            return NotFound();
        }

        return Ok(routeStation);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<RouteStation>> Create(RouteStationRequest request)
    {
        if (!await _context.Routes.AnyAsync(route => route.Id == request.RouteId))
        {
            return BadRequest(_localizer["RouteNotExist"].Value);
        }

        if (!await _context.Stations.AnyAsync(station => station.Id == request.StationId))
        {
            return BadRequest(_localizer["StationNotExist"].Value);
        }

        if (await _repository.ExistsAsync(stop => stop.RouteId == request.RouteId &&
            (stop.StationId == request.StationId || stop.StopOrder == request.StopOrder)))
        {
            return Conflict(_localizer["RouteStationAlreadyExists"].Value);
        }

        var routeStation = new RouteStation
        {
            RouteId = request.RouteId,
            StationId = request.StationId,
            StopOrder = request.StopOrder
        };

        await _repository.AddAsync(routeStation);
        await _repository.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = routeStation.Id }, routeStation);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, RouteStationRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        if (!await _context.AcquireTransactionLockAsync(ApplicationDbContext.RailwayDataLock))
        {
            return Conflict(_localizer["RailwayDataUpdating"].Value);
        }

        var routeStation = await _repository.GetByIdAsync(id);
        if (routeStation == null)
        {
            return NotFound();
        }

        if (!await _context.Routes.AnyAsync(route => route.Id == request.RouteId))
        {
            return BadRequest(_localizer["RouteNotExist"].Value);
        }

        if (!await _context.Stations.AnyAsync(station => station.Id == request.StationId))
        {
            return BadRequest(_localizer["StationNotExist"].Value);
        }

        if (await _repository.ExistsAsync(stop => stop.Id != id && stop.RouteId == request.RouteId &&
            (stop.StationId == request.StationId || stop.StopOrder == request.StopOrder)))
        {
            return Conflict(_localizer["RouteStationAlreadyExists"].Value);
        }

        if (routeStation.RouteId != request.RouteId || routeStation.StationId != request.StationId ||
            routeStation.StopOrder != request.StopOrder)
        {
            if (await IsUsedByJourneyAsync(routeStation))
            {
                return Conflict(_localizer["RouteStationUsedByJourney"].Value);
            }
        }

        routeStation.RouteId = request.RouteId;
        routeStation.StationId = request.StationId;
        routeStation.StopOrder = request.StopOrder;

        _repository.Update(routeStation);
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
            return Conflict(_localizer["RailwayDataUpdating"].Value);
        }

        var routeStation = await _repository.GetByIdAsync(id);
        if (routeStation == null)
        {
            return NotFound();
        }

        if (await IsUsedByJourneyAsync(routeStation))
        {
            return Conflict(_localizer["RouteStationUsedByJourney"].Value);
        }

        _repository.Remove(routeStation);
        await _repository.SaveChangesAsync();
        await transaction.CommitAsync();

        return NoContent();
    }

    private Task<bool> IsUsedByJourneyAsync(RouteStation routeStation)
    {
        return _context.JourneyStops.AnyAsync(stop => stop.Journey.RouteId == routeStation.RouteId &&
            stop.StationId == routeStation.StationId);
    }
}
