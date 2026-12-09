using _678iop.Models;

namespace _678iop.ViewModels;

public class BookListViewModel
{
    public string SearchTerm { get; init; } = string.Empty;
    public bool? IsCirculating { get; init; }
    public int CurrentPage { get; init; }
    public int TotalPages { get; init; }
    public int TotalItems { get; init; }
    public IReadOnlyList<Book> Items { get; init; } = [];
}
