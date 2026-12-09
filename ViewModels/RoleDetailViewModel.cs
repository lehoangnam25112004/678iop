namespace _678iop.ViewModels;

public class RoleDetailViewModel
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int AssignedUserCount { get; init; }

    public bool IsSystemRole { get; init; }
}

public class RoleDeleteViewModel
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int AssignedUserCount { get; init; }

    public bool IsSystemRole { get; init; }
}
