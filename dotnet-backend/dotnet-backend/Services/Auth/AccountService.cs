using GameRetrospective.Api.Contracts.Auth;
using GameRetrospective.Api.Data;
using GameRetrospective.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GameRetrospective.Api.Services.Auth;

public interface IAccountService
{
    Task<RegistrationResult> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default);

    Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    Task LogoutAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default);

    Task<UserProfileResponse> GetCurrentProfileAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<ChangePasswordResult> ChangePasswordAsync(
        ClaimsPrincipal principal,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class AccountService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ApplicationDbContext dbContext,
    ISecurityAuditService auditService,
    ILoginThrottleService loginThrottleService,
    TimeProvider timeProvider) : IAccountService
{
    public async Task<RegistrationResult> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim();
        var displayName = request.DisplayName.Trim();
        var existingUser = await userManager.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            await WriteDuplicateAuditAsync(existingUser.Id, cancellationToken);
            return RegistrationResult.Conflict();
        }

        var now = timeProvider.GetUtcNow();
        var user = new ApplicationUser
        {
            DisplayName = displayName,
            Email = email,
            UserName = email,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        IdentityResult createResult;
        try
        {
            createResult = await userManager.CreateAsync(user, request.Password);
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            dbContext.Entry(user).State = EntityState.Detached;
            await WriteDuplicateAuditAsync(null, cancellationToken);
            return RegistrationResult.Conflict();
        }

        if (!createResult.Succeeded)
        {
            if (createResult.Errors.Any(IsDuplicateIdentityError))
            {
                await WriteDuplicateAuditAsync(null, cancellationToken);
                return RegistrationResult.Conflict();
            }

            await auditService.WriteAsync(
                SecurityAuditEventType.RegistrationFailed,
                SecurityAuditOutcome.Failed,
                null,
                SecurityAuditReasonCode.PasswordPolicyFailed,
                cancellationToken);
            return RegistrationResult.Validation(MapIdentityErrors(createResult.Errors));
        }

        var roleResult = await userManager.AddToRoleAsync(user, AuthConstants.PublicRegistrationRole);
        if (!roleResult.Succeeded)
        {
            await userManager.DeleteAsync(user);
            await auditService.WriteAsync(
                SecurityAuditEventType.RegistrationFailed,
                SecurityAuditOutcome.Failed,
                null,
                SecurityAuditReasonCode.RoleAssignmentFailed,
                cancellationToken);
            throw new InvalidOperationException("The Author role could not be assigned during registration.");
        }

        await signInManager.SignInAsync(user, isPersistent: false);
        await auditService.WriteAsync(
            SecurityAuditEventType.RoleAssigned,
            SecurityAuditOutcome.Succeeded,
            user.Id,
            null,
            cancellationToken);
        await auditService.WriteAsync(
            SecurityAuditEventType.RegistrationSucceeded,
            SecurityAuditOutcome.Succeeded,
            user.Id,
            null,
            cancellationToken);

        return RegistrationResult.Success(
            user.Id,
            new UserProfileResponse(user.DisplayName, user.Email!, AuthConstants.PublicRegistrationRole));
    }

    public async Task<LoginResult> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim();
        var user = await userManager.FindByEmailAsync(email);
        var throttle = await loginThrottleService.GetStatusAsync(email, cancellationToken);
        if (throttle.IsBlocked)
        {
            await WriteLoginAuditAsync(
                SecurityAuditEventType.LoginBlocked,
                SecurityAuditOutcome.Blocked,
                user?.Id,
                SecurityAuditReasonCode.LoginThrottled,
                cancellationToken);
            return LoginResult.Failed();
        }

        var passwordIsValid = user is not null && await userManager.CheckPasswordAsync(user, request.Password);
        if (!passwordIsValid || user is not { IsActive: true })
        {
            var failure = await loginThrottleService.RecordFailureAsync(email, user?.Id, cancellationToken);
            await WriteLoginAuditAsync(
                failure.IsBlocked ? SecurityAuditEventType.LoginBlocked : SecurityAuditEventType.LoginFailed,
                failure.IsBlocked ? SecurityAuditOutcome.Blocked : SecurityAuditOutcome.Failed,
                user?.Id,
                failure.IsBlocked
                    ? SecurityAuditReasonCode.LoginThrottled
                    : user is { IsActive: false }
                        ? SecurityAuditReasonCode.UserInactive
                        : SecurityAuditReasonCode.InvalidCredentials,
                cancellationToken);
            return LoginResult.Failed();
        }

        await loginThrottleService.ResetAsync(email, user.Id, cancellationToken);
        await signInManager.SignInAsync(user, isPersistent: false);
        await WriteLoginAuditAsync(
            SecurityAuditEventType.LoginSucceeded,
            SecurityAuditOutcome.Succeeded,
            user.Id,
            null,
            cancellationToken);

        var roles = await userManager.GetRolesAsync(user);
        var role = roles.FirstOrDefault(item => AuthConstants.ApplicationRoles.Contains(item, StringComparer.Ordinal))
            ?? AuthConstants.AuthorRole;
        return LoginResult.Success(new UserProfileResponse(user.DisplayName, user.Email!, role));
    }

    public async Task LogoutAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.GetUserAsync(principal)
            ?? throw new InvalidOperationException("The authenticated user no longer exists.");
        var stampResult = await userManager.UpdateSecurityStampAsync(user);
        if (!stampResult.Succeeded)
        {
            throw new InvalidOperationException("The authenticated session could not be invalidated.");
        }

        await signInManager.SignOutAsync();
        await auditService.WriteAsync(
            SecurityAuditEventType.LogoutSucceeded,
            SecurityAuditOutcome.Succeeded,
            user.Id,
            null,
            cancellationToken);
    }

    public async Task<UserProfileResponse> GetCurrentProfileAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.GetUserAsync(principal)
            ?? throw new InvalidOperationException("The authenticated user no longer exists.");
        var roles = await userManager.GetRolesAsync(user);
        var role = AuthConstants.ApplicationRoles.FirstOrDefault(roles.Contains)
            ?? throw new InvalidOperationException("The authenticated user has no application role.");

        return new UserProfileResponse(user.DisplayName, user.Email!, role);
    }

    public async Task<ChangePasswordResult> ChangePasswordAsync(
        ClaimsPrincipal principal,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.GetUserAsync(principal)
            ?? throw new InvalidOperationException("The authenticated user no longer exists.");

        if (!await userManager.CheckPasswordAsync(user, request.CurrentPassword))
        {
            await WritePasswordChangeFailureAsync(
                user.Id, SecurityAuditReasonCode.InvalidCurrentPassword, cancellationToken);
            return ChangePasswordResult.Validation(
                nameof(ChangePasswordRequest.CurrentPassword),
                "The current password is incorrect.");
        }

        if (await userManager.CheckPasswordAsync(user, request.NewPassword))
        {
            await WritePasswordChangeFailureAsync(
                user.Id, SecurityAuditReasonCode.PasswordUnchanged, cancellationToken);
            return ChangePasswordResult.Validation(
                nameof(ChangePasswordRequest.NewPassword),
                "The new password must differ from the current password.");
        }

        var changeResult = await userManager.ChangePasswordAsync(
            user, request.CurrentPassword, request.NewPassword);
        if (!changeResult.Succeeded)
        {
            await WritePasswordChangeFailureAsync(
                user.Id, SecurityAuditReasonCode.PasswordPolicyFailed, cancellationToken);
            return ChangePasswordResult.Validation(MapPasswordChangeErrors(changeResult.Errors));
        }

        user.UpdatedAtUtc = timeProvider.GetUtcNow();
        var stampResult = await userManager.UpdateSecurityStampAsync(user);
        if (!stampResult.Succeeded)
        {
            throw new InvalidOperationException("Other authenticated sessions could not be invalidated.");
        }

        await signInManager.RefreshSignInAsync(user);
        await auditService.WriteAsync(
            SecurityAuditEventType.PasswordChangeSucceeded,
            SecurityAuditOutcome.Succeeded,
            user.Id,
            null,
            cancellationToken);
        await auditService.WriteAsync(
            SecurityAuditEventType.SessionsInvalidated,
            SecurityAuditOutcome.Succeeded,
            user.Id,
            null,
            cancellationToken);

        return ChangePasswordResult.Success();
    }

    private Task WriteLoginAuditAsync(
        SecurityAuditEventType eventType,
        SecurityAuditOutcome outcome,
        string? userId,
        SecurityAuditReasonCode? reasonCode,
        CancellationToken cancellationToken) =>
        auditService.WriteAsync(eventType, outcome, userId, reasonCode, cancellationToken);

    private Task WriteDuplicateAuditAsync(string? userId, CancellationToken cancellationToken) =>
        auditService.WriteAsync(
            SecurityAuditEventType.RegistrationFailed,
            SecurityAuditOutcome.Failed,
            userId,
            SecurityAuditReasonCode.DuplicateEmail,
            cancellationToken);

    private Task WritePasswordChangeFailureAsync(
        string userId,
        SecurityAuditReasonCode reasonCode,
        CancellationToken cancellationToken) =>
        auditService.WriteAsync(
            SecurityAuditEventType.PasswordChangeFailed,
            SecurityAuditOutcome.Failed,
            userId,
            reasonCode,
            cancellationToken);

    private static bool IsDuplicateIdentityError(IdentityError error) =>
        error.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName);

    private static IReadOnlyDictionary<string, string[]> MapIdentityErrors(IEnumerable<IdentityError> errors)
    {
        return errors
            .GroupBy(error => error.Code.StartsWith("Password", StringComparison.Ordinal)
                ? nameof(RegisterRequest.Password)
                : string.Empty)
            .ToDictionary(
                group => group.Key,
                group => group.Select(error => error.Description).ToArray());
    }

    private static IReadOnlyDictionary<string, string[]> MapPasswordChangeErrors(
        IEnumerable<IdentityError> errors) =>
        new Dictionary<string, string[]>
        {
            [nameof(ChangePasswordRequest.NewPassword)] = errors
                .Select(error => error.Description)
                .ToArray()
        };

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException { Number: 2601 or 2627 })
            {
                return true;
            }
        }

        return false;
    }
}

public sealed record LoginResult(bool Succeeded, UserProfileResponse? Profile)
{
    public static LoginResult Success(UserProfileResponse profile) => new(true, profile);

    public static LoginResult Failed() => new(false, null);
}

public sealed record RegistrationResult(
    bool Succeeded,
    bool IsConflict,
    string? UserId,
    UserProfileResponse? Profile,
    IReadOnlyDictionary<string, string[]> Errors)
{
    public static RegistrationResult Success(string userId, UserProfileResponse profile) =>
        new(true, false, userId, profile, EmptyErrors);

    public static RegistrationResult Conflict() =>
        new(false, true, null, null, EmptyErrors);

    public static RegistrationResult Validation(IReadOnlyDictionary<string, string[]> errors) =>
        new(false, false, null, null, errors);

    private static IReadOnlyDictionary<string, string[]> EmptyErrors { get; } =
        new Dictionary<string, string[]>();
}

public sealed record ChangePasswordResult(
    bool Succeeded,
    bool CurrentSessionRefreshed,
    IReadOnlyDictionary<string, string[]> Errors)
{
    public static ChangePasswordResult Success() => new(true, true, EmptyErrors);

    public static ChangePasswordResult Validation(string field, string error) =>
        Validation(new Dictionary<string, string[]> { [field] = [error] });

    public static ChangePasswordResult Validation(IReadOnlyDictionary<string, string[]> errors) =>
        new(false, false, errors);

    private static IReadOnlyDictionary<string, string[]> EmptyErrors { get; } =
        new Dictionary<string, string[]>();
}
