using GameRetrospective.Api.Contracts;
using GameRetrospective.Api.Contracts.Auth;
using GameRetrospective.Api.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameRetrospective.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/profile")]
public sealed class ProfileController(IAccountService accountService) : ControllerBase
{
    [HttpGet("me")]
    [ProducesResponseType<UserProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileResponse>> GetMe(CancellationToken cancellationToken)
    {
        var profile = await accountService.GetCurrentProfileAsync(User, cancellationToken);
        return Ok(profile);
    }

    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await accountService.ChangePasswordAsync(User, request, cancellationToken);
        if (result.Succeeded)
        {
            return NoContent();
        }

        var problem = new ValidationProblemDetails(result.Errors.ToDictionary())
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "One or more validation errors occurred.",
            Instance = Request.Path
        };
        problem.Extensions["code"] = ApiProblemCodes.ValidationFailed;
        return BadRequest(problem);
    }
}
