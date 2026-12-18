
using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using TrainSystem.Api.Data;
using TrainSystem.Api.Models;
using TrainSystem.Api.Models.Railway;
using TrainSystem.Api.Repositories;
using Route = TrainSystem.Api.Models.Route;

namespace TrainSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RoutesController : ControllerBase
{
    private readonly IRepository<Route> _repository;
    private readonly ApplicationDbContext _context;
    private readonly IStringLocalizer _localizer;

    public RoutesController(
        IRepository<Route> repository,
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
    public async Task<ActionResult<List<Route>>> GetAll()
    {
        var items = await _repository.GetAllAsync();
        return Ok(items);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Route>> GetById(int id)
    {
        var route = await _repository.GetByIdAsync(id);
        if (route == null)
        {
            return NotFound();
        }

        return Ok(route);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<Route>> Create(RouteRequest request)
    {
        string name = request.Name.Trim();

        if (await _repository.ExistsAsync(item => item.Name == name))
        {
            return Conflict(_localizer["RouteAlreadyExists"].Value);
        }

        var route = new Route
        {
            Name = name
        };

        await _repository.AddAsync(route);
        await _repository.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = route.Id }, route);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, RouteRequest request)
    {
        var route = await _repository.GetByIdAsync(id);
        if (route == null)
        {
            return NotFound();
        }

        string name = request.Name.Trim();

        if (await _repository.ExistsAsync(item => item.Id != id && item.Name == name))
        {
            return Conflict(_localizer["RouteAlreadyExists"].Value);
        }

        route.Name = name;

        _repository.Update(route);
        await _repository.SaveChangesAsync();

        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable);

        var route = await _repository.GetByIdAsync(id);
        if (route == null)
        {
            return NotFound();
        }

        if (await _context.Journeys.AnyAsync(journey => journey.RouteId == id) ||
            await _context.RouteStations.AnyAsync(stop => stop.RouteId == id))
        {
            return Conflict(_localizer["RouteHasRelatedRecords"].Value);
        }

        _repository.Remove(route);
        await _repository.SaveChangesAsync();

        await transaction.CommitAsync();

        return NoContent();
    }
}
