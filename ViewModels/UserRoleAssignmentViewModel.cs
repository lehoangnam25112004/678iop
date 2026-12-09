using System.ComponentModel.DataAnnotations;

namespace _678iop.ViewModels;

public class UserRoleAssignmentViewModel
{
    public string UserId { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public IReadOnlyList<RoleSelectionViewModel> Roles { get; init; } = [];
}

public class RoleSelectionViewModel
{
    public string Name { get; init; } = string.Empty;

    public bool Selected { get; init; }
}

public class UserRolesFormViewModel
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    public List<string> SelectedRoles { get; set; } = [];
}
