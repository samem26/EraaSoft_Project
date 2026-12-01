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
public class TrainTypesController : ControllerBase
{
    private readonly IRepository<TrainType> _repository;
    private readonly ApplicationDbContext _context;

    public TrainTypesController(IRepository<TrainType> repository, ApplicationDbContext context)
    {
        _repository = repository;
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<List<TrainType>>> GetAll()
    {
        var items = await _repository.GetAllAsync();
        return Ok(items);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TrainType>> GetById(int id)
    {
        var trainType = await _repository.GetByIdAsync(id);
        if (trainType == null)
        {
            return NotFound();
        }

        return Ok(trainType);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<TrainType>> Create(TrainTypeRequest request)
    {
        string name = request.Name.Trim();
        if (await _repository.ExistsAsync(type => type.Name == name))
        {
            return Conflict("A train type with this name already exists.");
        }

        var trainType = new TrainType
        {
            Name = name,
            Description = request.Description?.Trim()
        };

        await _repository.AddAsync(trainType);
        await _repository.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = trainType.Id }, trainType);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, TrainTypeRequest request)
    {
        var trainType = await _repository.GetByIdAsync(id);
        if (trainType == null)
        {
            return NotFound();
        }

        string name = request.Name.Trim();
        if (await _repository.ExistsAsync(type => type.Id != id && type.Name == name))
        {
            return Conflict("A train type with this name already exists.");
        }

        if (trainType.Name != name && await _context.Journeys.AnyAsync(journey => journey.Train.TrainTypeId == id))
        {
            return Conflict("A train type used by a journey cannot be renamed.");
        }

        trainType.Name = name;
        trainType.Description = request.Description?.Trim();
        _repository.Update(trainType);
        await _repository.SaveChangesAsync();
        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var trainType = await _repository.GetByIdAsync(id);
        if (trainType == null)
        {
            return NotFound();
        }

        if (await _context.Trains.AnyAsync(train => train.TrainTypeId == id) ||
            await _context.Fares.AnyAsync(fare => fare.TrainTypeId == id))
        {
            return Conflict("This train type is used by trains or fares.");
        }

        _repository.Remove(trainType);
        await _repository.SaveChangesAsync();
        return NoContent();
    }
}
