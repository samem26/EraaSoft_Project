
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
public class FaresController : ControllerBase
{
    private readonly IRepository<Fare> _repository;
    private readonly ApplicationDbContext _context;
    private readonly IStringLocalizer _localizer;

    public FaresController(
        IRepository<Fare> repository,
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
    public async Task<ActionResult<List<Fare>>> GetAll()
    {
        var items = await _repository.GetAllAsync();
        return Ok(items);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Fare>> GetById(int id)
    {
        var fare = await _repository.GetByIdAsync(id);

        if (fare == null)
        {
            return NotFound();
        }

        return Ok(fare);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<Fare>> Create(FareRequest request)
    {
        if (!TravelClassNames.TryParse(request.TravelClass.Trim(), out TravelClass travelClass))
        {
            return BadRequest(_localizer["CurrentTravelClass"].Value);
        }

        var error = await ValidateFareAsync(0, request, travelClass.ToString());

        if (error != null)
        {
            return error;
        }

        var fare = new Fare
        {
            TrainTypeId = request.TrainTypeId,
            OriginStationId = request.OriginStationId,
            DestinationStationId = request.DestinationStationId,
            TravelClass = travelClass.ToString(),
            Price = request.Price.GetValueOrDefault(),
            PriceMax = request.PriceMax
        };

        await _repository.AddAsync(fare);
        await _repository.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = fare.Id }, fare);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, FareRequest request)
    {
        var fare = await _repository.GetByIdAsync(id);

        if (fare == null)
        {
            return NotFound();
        }

        if (!TravelClassNames.TryParse(request.TravelClass.Trim(), out TravelClass travelClass))
        {
            return BadRequest(_localizer["CurrentTravelClass"].Value);
        }

        var error = await ValidateFareAsync(id, request, travelClass.ToString());

        if (error != null)
        {
            return error;
        }

        fare.TrainTypeId = request.TrainTypeId;
        fare.OriginStationId = request.OriginStationId;
        fare.DestinationStationId = request.DestinationStationId;
        fare.TravelClass = travelClass.ToString();
        fare.Price = request.Price.GetValueOrDefault();
        fare.PriceMax = request.PriceMax;

        _repository.Update(fare);
        await _repository.SaveChangesAsync();

        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var fare = await _repository.GetByIdAsync(id);

        if (fare == null)
        {
            return NotFound();
        }

        // Tickets store the price paid and have no foreign key to a fare.
        _repository.Remove(fare);
        await _repository.SaveChangesAsync();

        return NoContent();
    }

    private async Task<ActionResult?> ValidateFareAsync(
        int id,
        FareRequest request,
        string travelClass)
    {
        decimal price = request.Price.GetValueOrDefault();

        if (decimal.Round(price, 2) != price)
        {
            return BadRequest(_localizer["PriceDecimalPlaces"].Value);
        }

        if (request.PriceMax.HasValue)
        {
            decimal priceMax = request.PriceMax.Value;

            if (priceMax < price || decimal.Round(priceMax, 2) != priceMax)
            {
                return BadRequest(_localizer["MaximumPriceInvalid"].Value);
            }
        }

        if (request.OriginStationId == request.DestinationStationId)
        {
            return BadRequest(_localizer["DifferentStations"].Value);
        }

        if (!await _context.TrainTypes.AnyAsync(type => type.Id == request.TrainTypeId))
        {
            return BadRequest(_localizer["TrainTypeNotExist"].Value);
        }

        if (!await _context.Stations.AnyAsync(station => station.Id == request.OriginStationId) ||
            !await _context.Stations.AnyAsync(station => station.Id == request.DestinationStationId))
        {
            return BadRequest(_localizer["StationNotExist"].Value);
        }

        if (await _repository.ExistsAsync(fare =>
            fare.Id != id &&
            fare.TrainTypeId == request.TrainTypeId &&
            fare.OriginStationId == request.OriginStationId &&
            fare.DestinationStationId == request.DestinationStationId &&
            fare.TravelClass == travelClass))
        {
            return Conflict(_localizer["FareAlreadyExists"].Value);
        }

        return null;
    }
}
