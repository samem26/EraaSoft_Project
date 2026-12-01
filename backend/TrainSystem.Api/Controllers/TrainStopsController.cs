using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TrainSystem.Api.Services;

namespace TrainSystem.Api.Controllers;

[ApiController]
[Route("api/trains")]
public sealed class TrainStopsController(TrainStopLookupService stopLookup) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("{trainNumber}/stops")]
    [ResponseCache(Duration = 300, Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> GetStops(string trainNumber, CancellationToken cancellationToken)
    {
        if (trainNumber.Length is < 1 or > 10 || !Regex.IsMatch(trainNumber, "^[0-9]+$"))
        {
            return BadRequest(new { message = "Train number must contain digits only." });
        }

        try
        {
            TrainStopsResult? result = await stopLookup.GetStopsAsync(trainNumber, cancellationToken);
            return result is null
                ? NotFound(new { message = "No detailed stop list is available for this train." })
                : Ok(result);
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Train stop information is temporarily unavailable." });
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Train stop information timed out. Please retry." });
        }
    }
}
