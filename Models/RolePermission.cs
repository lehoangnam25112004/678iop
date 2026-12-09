using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace _678iop.Models;

public class RolePermission
{
    public int Id { get; set; }

    [Required]
    public string RoleId { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string ControllerName { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string ActionName { get; set; } = string.Empty;

    public bool IsAllowed { get; set; }

    public IdentityRole Role { get; set; } = null!;
}
