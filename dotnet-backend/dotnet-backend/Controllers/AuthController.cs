using GameRetrospective.Api.Contracts;
using GameRetrospective.Api.Contracts.Auth;
using GameRetrospective.Api.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameRetrospective.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAccountService accountService) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<UserProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<AuthenticationProblem>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileResponse>> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await accountService.LoginAsync(request, cancellationToken);
        return result.Succeeded
            ? Ok(result.Profile)
            : Unauthorized(AuthenticationProblem.Create(Request.Path));
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await accountService.LogoutAsync(User, cancellationToken);
        return NoContent();
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType<UserProfileResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserProfileResponse>> Register(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var result = await accountService.RegisterAsync(request, cancellationToken);
        if (result.IsConflict)
        {
            return Conflict(ApiProblemCodes.Create(
                StatusCodes.Status409Conflict,
                "An account with this email already exists.",
                ApiProblemCodes.RegistrationConflict,
                Request.Path));
        }

        if (!result.Succeeded)
        {
            var problem = new ValidationProblemDetails(result.Errors.ToDictionary())
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "One or more validation errors occurred.",
                Instance = Request.Path
            };
            problem.Extensions["code"] = ApiProblemCodes.ValidationFailed;
            return BadRequest(problem);
        }

        return StatusCode(StatusCodes.Status201Created, result.Profile);
    }
}
