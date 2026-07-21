using GameRetrospective.Api.Services.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GameRetrospective.Api.Data;

public sealed class IdentitySeedService(
    RoleManager<IdentityRole> roleManager,
    ApplicationDbContext dbContext)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        foreach (var roleName in AuthConstants.ApplicationRoles)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Could not seed role '{roleName}': {string.Join(", ", result.Errors.Select(error => error.Code))}");
                }
            }
        }

        var applicationRoleIds = await dbContext.Roles
            .Where(role => role.Name == AuthConstants.AuthorRole || role.Name == AuthConstants.AdminRole)
            .Select(role => role.Id)
            .ToListAsync(cancellationToken);

        var usersWithInvalidRoleCount = await dbContext.Users
            .Select(user => new
            {
                ApplicationRoleCount = dbContext.UserRoles.Count(userRole =>
                    userRole.UserId == user.Id && applicationRoleIds.Contains(userRole.RoleId)),
                TotalRoleCount = dbContext.UserRoles.Count(userRole => userRole.UserId == user.Id)
            })
            .AnyAsync(item => item.ApplicationRoleCount != 1 || item.TotalRoleCount != 1, cancellationToken);

        if (usersWithInvalidRoleCount)
        {
            throw new InvalidOperationException("Every user must have exactly one Author or Admin role.");
        }
    }
}
