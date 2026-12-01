using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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

    public RouteStationsController(IRepository<RouteStation> repository, ApplicationDbContext context)
    {
        _repository = repository;
        _context = context;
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
            return BadRequest("The route does not exist.");
        }

        if (!await _context.Stations.AnyAsync(station => station.Id == request.StationId))
        {
            return BadRequest("The station does not exist.");
        }

        if (await _repository.ExistsAsync(stop => stop.RouteId == request.RouteId &&
            (stop.StationId == request.StationId || stop.StopOrder == request.StopOrder)))
        {
            return Conflict("This route already has that station or stop order.");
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
            return Conflict("Railway data is being updated. Try again.");
        }

        var routeStation = await _repository.GetByIdAsync(id);
        if (routeStation == null)
        {
            return NotFound();
        }

        if (!await _context.Routes.AnyAsync(route => route.Id == request.RouteId))
        {
            return BadRequest("The route does not exist.");
        }

        if (!await _context.Stations.AnyAsync(station => station.Id == request.StationId))
        {
            return BadRequest("The station does not exist.");
        }

        if (await _repository.ExistsAsync(stop => stop.Id != id && stop.RouteId == request.RouteId &&
            (stop.StationId == request.StationId || stop.StopOrder == request.StopOrder)))
        {
            return Conflict("This route already has that station or stop order.");
        }

        if (routeStation.RouteId != request.RouteId || routeStation.StationId != request.StationId ||
            routeStation.StopOrder != request.StopOrder)
        {
            if (await IsUsedByJourneyAsync(routeStation))
            {
                return Conflict("This route station is used by a journey stop.");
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
            return Conflict("Railway data is being updated. Try again.");
        }

        var routeStation = await _repository.GetByIdAsync(id);
        if (routeStation == null)
        {
            return NotFound();
        }

        if (await IsUsedByJourneyAsync(routeStation))
        {
            return Conflict("This route station is used by a journey stop.");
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
