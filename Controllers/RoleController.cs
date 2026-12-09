using _678iop.Data;
using _678iop.Services;
using _678iop.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace _678iop.Controllers;

[Authorize]
public class RoleController(
    ApplicationDbContext dbContext,
    RoleManager<IdentityRole> roleManager,
    ControllerActionCatalog actionCatalog,
    RolePermissionService permissionService) : Controller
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
        return PartialView("_RoleTable", await BuildListAsync(searchTerm, page));
    }

    [HttpGet]
    public IActionResult Create()
    {
        return PartialView("_CreateModal", new RoleFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RoleFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        model.Name = model.Name.Trim();
        if (model.Name.Length == 0)
        {
            ModelState.AddModelError(nameof(model.Name), "Vui lòng nhập tên vai trò.");
            return ValidationFailure();
        }

        var role = new IdentityRole(model.Name);
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var result = await roleManager.CreateAsync(role);
        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(result);
            return ValidationFailure("Không thể tạo vai trò.");
        }

        await permissionService.EnsureRolePermissionsAsync(role);
        await transaction.CommitAsync();
        return Ok(new { message = "Đã tạo vai trò." });
    }

    [HttpGet]
    public async Task<IActionResult> Permissions(string id)
    {
        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return NotFound();
        }

        await permissionService.EnsureRolePermissionsAsync(role);
        var allowedKeys = await dbContext.RolePermissions
            .AsNoTracking()
            .Where(permission => permission.RoleId == role.Id && permission.IsAllowed)
            .Select(permission => permission.ControllerName + ":" + permission.ActionName)
            .ToHashSetAsync();
        var groups = actionCatalog.GetActions()
            .GroupBy(action => action.ControllerName)
            .Select(group => new RolePermissionGroupViewModel
            {
                ControllerName = group.Key,
                Actions = group.Select(action => new RolePermissionActionViewModel
                {
                    Key = action.Key,
                    ActionName = action.ActionName,
                    IsAllowed = allowedKeys.Contains(action.Key)
                }).ToList()
            })
            .ToList();

        return PartialView("_PermissionsModal", new RolePermissionViewModel
        {
            RoleId = role.Id,
            RoleName = role.Name!,
            IsAdminRole = string.Equals(role.Name, "Admin", StringComparison.OrdinalIgnoreCase),
            Groups = groups
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePermissions(UpdateRolePermissionsViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        var role = await roleManager.FindByIdAsync(model.RoleId);
        if (role is null)
        {
            return NotFound();
        }

        if (string.Equals(role.Name, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return RequestFailure("Vai trò Admin luôn có toàn quyền và không thể thay đổi.");
        }

        var knownActions = actionCatalog.GetActions()
            .ToDictionary(action => action.Key, StringComparer.Ordinal);
        var selectedKeys = model.SelectedActions
            .Distinct(StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);
        if (selectedKeys.Any(key => !knownActions.ContainsKey(key)))
        {
            ModelState.AddModelError(
                nameof(model.SelectedActions),
                "Danh sách chức năng chứa hành động không hợp lệ.");
            return ValidationFailure("Không thể cập nhật quyền.");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        await permissionService.EnsureRolePermissionsAsync(role);
        var permissions = await dbContext.RolePermissions
            .Where(permission => permission.RoleId == role.Id)
            .ToListAsync();
        foreach (var permission in permissions)
        {
            permission.IsAllowed = selectedKeys.Contains(
                $"{permission.ControllerName}:{permission.ActionName}");
        }

        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(new { message = "Đã cập nhật quyền cho vai trò." });
    }

    [HttpGet]
    public async Task<IActionResult> Details(string id)
    {
        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return NotFound();
        }

        return PartialView("_DetailModal", new RoleDetailViewModel
        {
            Id = role.Id,
            Name = role.Name!,
            AssignedUserCount = await dbContext.UserRoles.CountAsync(userRole => userRole.RoleId == role.Id),
            IsSystemRole = IsSystemRole(role.Name)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return NotFound();
        }

        if (IsSystemRole(role.Name))
        {
            return BadRequest(new { message = "Không thể chỉnh sửa vai trò hệ thống." });
        }

        return PartialView("_EditModal", new RoleFormViewModel
        {
            Id = role.Id,
            Name = role.Name!
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] string id, RoleFormViewModel model)
    {
        if (!string.Equals(id, model.Id, StringComparison.Ordinal))
        {
            ModelState.AddModelError(nameof(model.Id), "Thông tin vai trò không hợp lệ.");
            return ValidationFailure("Không thể cập nhật vai trò.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        model.Name = model.Name.Trim();
        if (model.Name.Length == 0)
        {
            ModelState.AddModelError(nameof(model.Name), "Vui lòng nhập tên vai trò.");
            return ValidationFailure();
        }

        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return NotFound();
        }

        if (IsSystemRole(role.Name))
        {
            ModelState.AddModelError(nameof(model.Name), "Không thể chỉnh sửa vai trò hệ thống.");
            return ValidationFailure("Không thể cập nhật vai trò.");
        }

        role.Name = model.Name;
        var result = await roleManager.UpdateAsync(role);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return ValidationFailure("Không thể cập nhật vai trò.");
        }

        return Ok(new { message = "Đã cập nhật vai trò." });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(string id)
    {
        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return NotFound();
        }

        return PartialView("_DeleteModal", new RoleDeleteViewModel
        {
            Id = role.Id,
            Name = role.Name!,
            AssignedUserCount = await dbContext.UserRoles.CountAsync(userRole => userRole.RoleId == role.Id),
            IsSystemRole = IsSystemRole(role.Name)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return NotFound();
        }

        if (IsSystemRole(role.Name))
        {
            return RequestFailure("Không thể xóa vai trò hệ thống.");
        }

        if (await dbContext.UserRoles.AnyAsync(userRole => userRole.RoleId == id))
        {
            return RequestFailure("Không thể xóa vai trò đang được gán cho người dùng.");
        }

        var result = await roleManager.DeleteAsync(role);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return ValidationFailure("Không thể xóa vai trò.");
        }

        await transaction.CommitAsync();
        return Ok(new { message = "Đã xóa vai trò." });
    }

    private async Task<RoleListViewModel> BuildListAsync(string? searchTerm, int page)
    {
        var normalizedSearch = searchTerm?.Trim() ?? string.Empty;
        var query = roleManager.Roles.AsNoTracking();
        if (normalizedSearch.Length > 0)
        {
            query = query.Where(role => role.Name != null && role.Name.Contains(normalizedSearch));
        }

        var totalItems = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)PageSize));
        var currentPage = Math.Clamp(page, 1, totalPages);
        var roles = await query
            .OrderBy(role => role.Name)
            .Skip((currentPage - 1) * PageSize)
            .Take(PageSize)
            .Select(role => new { role.Id, Name = role.Name! })
            .ToListAsync();

        var roleIds = roles.Select(role => role.Id).ToArray();
        var userCounts = await dbContext.UserRoles
            .Where(userRole => roleIds.Contains(userRole.RoleId))
            .GroupBy(userRole => userRole.RoleId)
            .Select(group => new { RoleId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.RoleId, group => group.Count);

        return new RoleListViewModel
        {
            SearchTerm = normalizedSearch,
            CurrentPage = currentPage,
            TotalPages = totalPages,
            TotalItems = totalItems,
            Items = roles.Select(role => new RoleRowViewModel
            {
                Id = role.Id,
                Name = role.Name,
                AssignedUserCount = userCounts.GetValueOrDefault(role.Id),
                IsSystemRole = IsSystemRole(role.Name)
            }).ToList()
        };
    }

    private static bool IsSystemRole(string? name)
    {
        return string.Equals(name, "Admin", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "User", StringComparison.OrdinalIgnoreCase);
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(nameof(RoleFormViewModel.Name),
                error.Code == nameof(IdentityErrorDescriber.DuplicateRoleName)
                    ? "Tên vai trò đã tồn tại."
                    : error.Description);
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
