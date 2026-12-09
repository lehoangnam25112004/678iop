using _678iop.Data;
using _678iop.Models;
using _678iop.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace _678iop.Controllers;

[Authorize]
public class UserController(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    SignInManager<ApplicationUser> signInManager) : Controller
{
    private const int PageSize = 10;

    [HttpGet]
    public async Task<IActionResult> Index(string? searchTerm, int page = 1)
    {
        return View(await BuildListAsync(searchTerm, page));
    }

    [HttpGet]
    public async Task<IActionResult> Table(string? searchTerm, int page = 1)
    {
        return PartialView("_UserTable", await BuildListAsync(searchTerm, page));
    }

    [HttpGet]
    public async Task<IActionResult> AssignRoles(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        var assignedRoles = await userManager.GetRolesAsync(user);
        var roles = await roleManager.Roles
            .AsNoTracking()
            .Where(role => role.Name != null)
            .OrderBy(role => role.Name)
            .Select(role => role.Name!)
            .ToListAsync();

        return PartialView("_AssignRolesModal", new UserRoleAssignmentViewModel
        {
            UserId = user.Id,
            Email = user.Email ?? user.UserName ?? string.Empty,
            Roles = roles.Select(role => new RoleSelectionViewModel
            {
                Name = role,
                Selected = assignedRoles.Contains(role, StringComparer.OrdinalIgnoreCase)
            }).ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignRoles(UserRolesFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var user = await userManager.FindByIdAsync(model.UserId);
        if (user is null)
        {
            return NotFound();
        }

        var requestedNames = model.SelectedRoles
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var desiredRoles = new List<string>(requestedNames.Count);
        foreach (var requestedName in requestedNames)
        {
            var role = await roleManager.FindByNameAsync(requestedName);
            if (role is null)
            {
                ModelState.AddModelError(nameof(model.SelectedRoles), $"Vai trò '{requestedName}' không tồn tại.");
            }
            else
            {
                desiredRoles.Add(role.Name!);
            }
        }

        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        var currentRoles = await userManager.GetRolesAsync(user);
        if (desiredRoles.Contains("Admin", StringComparer.OrdinalIgnoreCase) ||
            currentRoles.Contains("Admin", StringComparer.OrdinalIgnoreCase))
        {
            var currentUserId = userManager.GetUserId(User);
            var currentUser = currentUserId is null
                ? null
                : await userManager.FindByIdAsync(currentUserId);
            if (currentUser is null || !await userManager.IsInRoleAsync(currentUser, "Admin"))
            {
                return RequestFailure("Chỉ Admin hiện tại mới được thay đổi vai trò của tài khoản Admin.");
            }
        }

        var removingAdmin = currentRoles.Contains("Admin", StringComparer.OrdinalIgnoreCase) &&
                            !desiredRoles.Contains("Admin", StringComparer.OrdinalIgnoreCase);
        if (removingAdmin)
        {
            if (user.Id == userManager.GetUserId(User))
            {
                return RequestFailure("Bạn không thể tự gỡ vai trò Admin của chính mình.");
            }

            var administrators = await userManager.GetUsersInRoleAsync("Admin");
            var hasAnotherAvailableAdmin = administrators.Any(administrator =>
                administrator.Id != user.Id && !IsLocked(administrator));
            if (!hasAnotherAvailableAdmin)
            {
                return RequestFailure("Không thể gỡ vai trò Admin cuối cùng đang hoạt động.");
            }
        }

        var rolesToRemove = currentRoles
            .Except(desiredRoles, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var rolesToAdd = desiredRoles
            .Except(currentRoles, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (rolesToRemove.Length > 0)
        {
            var removeResult = await userManager.RemoveFromRolesAsync(user, rolesToRemove);
            if (!removeResult.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(removeResult);
                return ValidationFailure("Không thể cập nhật vai trò người dùng.");
            }
        }

        if (rolesToAdd.Length > 0)
        {
            var addResult = await userManager.AddToRolesAsync(user, rolesToAdd);
            if (!addResult.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(addResult);
                return ValidationFailure("Không thể cập nhật vai trò người dùng.");
            }
        }

        await transaction.CommitAsync();
        if (user.Id == userManager.GetUserId(User))
        {
            await signInManager.RefreshSignInAsync(user);
        }

        return Ok(new { message = "Đã cập nhật vai trò người dùng." });
    }

    [HttpGet]
    public async Task<IActionResult> SetLockout(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        return PartialView("_LockoutModal", new UserRowViewModel
        {
            Id = user.Id,
            Email = user.Email ?? user.UserName ?? string.Empty,
            IsLocked = IsLocked(user),
            IsCurrentUser = user.Id == userManager.GetUserId(User)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetLockout(string id, bool? isLocked)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            ModelState.AddModelError(nameof(id), "Vui lòng chọn tài khoản.");
        }
        if (!isLocked.HasValue && ModelState.IsValid)
        {
            ModelState.AddModelError(nameof(isLocked), "Vui lòng chọn trạng thái tài khoản.");
        }
        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        if (isLocked!.Value)
        {
            if (user.Id == userManager.GetUserId(User))
            {
                return RequestFailure("Bạn không thể khóa tài khoản đang đăng nhập.");
            }

            if (await userManager.IsInRoleAsync(user, "Admin"))
            {
                return RequestFailure("Không thể khóa tài khoản quản trị hệ thống.");
            }
        }

        if (!user.LockoutEnabled)
        {
            var enableResult = await userManager.SetLockoutEnabledAsync(user, true);
            if (!enableResult.Succeeded)
            {
                AddIdentityErrors(enableResult);
                return ValidationFailure("Không thể cập nhật trạng thái tài khoản.");
            }
        }

        var lockoutEnd = isLocked.Value ? DateTimeOffset.UtcNow.AddYears(100) : (DateTimeOffset?)null;
        var lockoutResult = await userManager.SetLockoutEndDateAsync(user, lockoutEnd);
        if (!lockoutResult.Succeeded)
        {
            AddIdentityErrors(lockoutResult);
            return ValidationFailure("Không thể cập nhật trạng thái tài khoản.");
        }

        var stampResult = await userManager.UpdateSecurityStampAsync(user);
        if (!stampResult.Succeeded)
        {
            AddIdentityErrors(stampResult);
            return ValidationFailure("Không thể cập nhật trạng thái tài khoản.");
        }

        await transaction.CommitAsync();
        return Ok(new { message = isLocked.Value ? "Đã khóa tài khoản." : "Đã mở khóa tài khoản." });
    }

    private async Task<UserListViewModel> BuildListAsync(string? searchTerm, int page)
    {
        var normalizedSearch = searchTerm?.Trim() ?? string.Empty;
        var query = userManager.Users.AsNoTracking();
        if (normalizedSearch.Length > 0)
        {
            query = query.Where(user =>
                (user.Email != null && user.Email.Contains(normalizedSearch)) ||
                (user.UserName != null && user.UserName.Contains(normalizedSearch)));
        }

        var totalItems = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)PageSize));
        var currentPage = Math.Clamp(page, 1, totalPages);
        var users = await query
            .OrderBy(user => user.Email)
            .Skip((currentPage - 1) * PageSize)
            .Take(PageSize)
            .Select(user => new UserRowViewModel
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                UserName = user.UserName ?? string.Empty,
                EmailConfirmed = user.EmailConfirmed,
                LockoutEnd = user.LockoutEnd,
                IsLocked = user.LockoutEnabled && user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow,
                IsCurrentUser = user.Id == userManager.GetUserId(User)
            })
            .ToListAsync();

        var userIds = users.Select(user => user.Id).ToArray();
        var roleAssignments = await (
            from userRole in dbContext.UserRoles.AsNoTracking()
            join role in dbContext.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            where userIds.Contains(userRole.UserId)
            orderby role.Name
            select new { userRole.UserId, RoleName = role.Name! })
            .ToListAsync();

        foreach (var user in users)
        {
            user.Roles = roleAssignments
                .Where(assignment => assignment.UserId == user.Id)
                .Select(assignment => assignment.RoleName)
                .ToArray();
        }

        return new UserListViewModel
        {
            SearchTerm = normalizedSearch,
            CurrentUserId = userManager.GetUserId(User) ?? string.Empty,
            CurrentPage = currentPage,
            TotalPages = totalPages,
            TotalItems = totalItems,
            Items = users
        };
    }

    private static bool IsLocked(ApplicationUser user)
    {
        return user.LockoutEnabled && user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow;
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }

    private BadRequestObjectResult RequestFailure(string message)
    {
        return BadRequest(new
        {
            message,
            errors = new Dictionary<string, string[]> { [string.Empty] = [message] }
        });
    }

    private BadRequestObjectResult ValidationFailure(string message = "Vui lòng kiểm tra dữ liệu.")
    {
        var errors = ModelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .ToDictionary(
                entry => entry.Key,
                entry => entry.Value!.Errors
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "Giá trị không hợp lệ."
                        : error.ErrorMessage)
                    .ToArray());

        return BadRequest(new { message, errors });
    }
}
