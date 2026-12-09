namespace _678iop.ViewModels;

public class UserListViewModel
{
    public string SearchTerm { get; init; } = string.Empty;

    public string CurrentUserId { get; init; } = string.Empty;

    public int CurrentPage { get; init; }

    public int TotalPages { get; init; }

    public int TotalItems { get; init; }

    public IReadOnlyList<UserRowViewModel> Items { get; init; } = [];
}

public class UserRowViewModel
{
    public string Id { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string UserName { get; init; } = string.Empty;

    public bool EmailConfirmed { get; init; }

    public DateTimeOffset? LockoutEnd { get; init; }

    public bool IsLocked { get; init; }

    public bool IsCurrentUser { get; init; }

    public IReadOnlyList<string> Roles { get; set; } = [];
}
