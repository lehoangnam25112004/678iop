namespace _678iop.ViewModels;

public class RoleListViewModel
{
    public string SearchTerm { get; init; } = string.Empty;

    public int CurrentPage { get; init; }

    public int TotalPages { get; init; }

    public int TotalItems { get; init; }

    public IReadOnlyList<RoleRowViewModel> Items { get; init; } = [];
}

public class RoleRowViewModel
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int AssignedUserCount { get; init; }

    public bool IsSystemRole { get; init; }
}
