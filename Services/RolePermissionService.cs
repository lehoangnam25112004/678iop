using _678iop.Data;
using _678iop.Models;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace _678iop.Services;

public sealed class RolePermissionService(
    ApplicationDbContext dbContext,
    ControllerActionCatalog actionCatalog)
{
    public async Task InitializeAsync()
    {
        var roles = await dbContext.Roles.AsNoTracking().ToListAsync();
        var existingPermissions = await dbContext.RolePermissions
            .AsNoTracking()
            .Select(permission => new
            {
                permission.RoleId,
                permission.ControllerName,
                permission.ActionName
            })
            .ToListAsync();
        var existingKeys = existingPermissions
            .Select(permission => (permission.RoleId, Key: $"{permission.ControllerName}:{permission.ActionName}"))
            .ToHashSet();
        var actions = actionCatalog.GetActions();
        var missingPermissions = roles
            .SelectMany(role => actions
                .Where(action => !existingKeys.Contains((role.Id, action.Key)))
                .Select(action => CreatePermission(role, action)))
            .ToList();

        if (missingPermissions.Count > 0)
        {
            dbContext.RolePermissions.AddRange(missingPermissions);
            await dbContext.SaveChangesAsync();
        }
    }

    public async Task EnsureRolePermissionsAsync(IdentityRole role)
    {
        var existingKeys = await dbContext.RolePermissions
            .Where(permission => permission.RoleId == role.Id)
            .Select(permission => permission.ControllerName + ":" + permission.ActionName)
            .ToListAsync();
        var existingKeySet = existingKeys.ToHashSet(StringComparer.Ordinal);
        var missingPermissions = actionCatalog.GetActions()
            .Where(action => !existingKeySet.Contains(action.Key))
            .Select(action => CreatePermission(role, action))
            .ToList();

        if (missingPermissions.Count > 0)
        {
            dbContext.RolePermissions.AddRange(missingPermissions);
            await dbContext.SaveChangesAsync();
        }
    }

    public async Task<bool> IsAllowedAsync(
        ClaimsPrincipal principal,
        string controllerName,
        string actionName)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return false;
        }

        if ((string.Equals(controllerName, "Account", StringComparison.Ordinal) &&
             string.Equals(actionName, "Logout", StringComparison.Ordinal)) ||
            await IsAdminAsync(userId))
        {
            return true;
        }

        return await (
            from permission in dbContext.RolePermissions.AsNoTracking()
            join userRole in dbContext.UserRoles.AsNoTracking() on permission.RoleId equals userRole.RoleId
            where userRole.UserId == userId &&
                  permission.ControllerName == controllerName &&
                  permission.ActionName == actionName &&
                  permission.IsAllowed
            select permission.Id)
            .AnyAsync();
    }

    public static bool IsAllowedByDefault(string? roleName, ControllerActionInfo action)
    {
        if (string.Equals(roleName, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.Equals(roleName, "User", StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(action.ControllerName, "Account", StringComparison.Ordinal) &&
                   string.Equals(action.ActionName, "Logout", StringComparison.Ordinal);
        }

        return (action.ControllerName, action.ActionName) switch
        {
            ("Home", "Index" or "Privacy" or "Error") => true,
            ("Account", "Logout") => true,
            _ => false
        };
    }

    private static RolePermission CreatePermission(IdentityRole role, ControllerActionInfo action)
    {
        return new RolePermission
        {
            RoleId = role.Id,
            ControllerName = action.ControllerName,
            ActionName = action.ActionName,
            IsAllowed = IsAllowedByDefault(role.Name, action)
        };
    }

    private Task<bool> IsAdminAsync(string userId)
    {
        return (
            from userRole in dbContext.UserRoles.AsNoTracking()
            join role in dbContext.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            where userRole.UserId == userId && role.NormalizedName == "ADMIN"
            select userRole.UserId)
            .AnyAsync();
    }
}
