using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace TrainSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LocalizationController : ControllerBase
{
    private readonly IStringLocalizer _localizer;

    public LocalizationController(IStringLocalizerFactory factory)
    {
        _localizer = factory.Create(
            "LocalizationController",
            "TrainSystem.Api");
    }

    [HttpGet]
    public IActionResult Get()
    {
        return Ok(new
        {
            Message = _localizer["WelcomeMessage"].Value
        });
    }
}