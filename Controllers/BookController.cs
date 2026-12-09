using _678iop.Data;
using _678iop.Models;
using _678iop.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace _678iop.Controllers;

[Authorize]
public class BookController(ApplicationDbContext dbContext) : Controller
{
    private const int PageSize = 10;

    [HttpGet]
    public async Task<IActionResult> Index(string? searchTerm, bool? isCirculating, int page = 1)
    {
        return ModelState.IsValid
            ? View(await BuildListAsync(searchTerm, isCirculating, page))
            : ValidationFailure();
    }

    [HttpGet]
    public async Task<IActionResult> Table(string? searchTerm, bool? isCirculating, int page = 1)
    {
        return ModelState.IsValid
            ? PartialView("_BookTable", await BuildListAsync(searchTerm, isCirculating, page))
            : ValidationFailure();
    }

    [HttpGet]
    public IActionResult Create() => PartialView("_CreateModal", new BookFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BookFormViewModel model)
    {
        if (!await ValidateFormAsync(model, null))
        {
            return ValidationFailure();
        }

        var book = new Book();
        CopyFields(model, book);
        dbContext.Books.Add(book);
        return await SaveAsync("Đã thêm đầu sách.");
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var book = await dbContext.Books.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id);
        return book is null ? NotFound() : PartialView("_DetailModal", book);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var book = await dbContext.Books.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id);
        return book is null ? NotFound() : PartialView("_EditModal", new BookFormViewModel
        {
            Id = book.Id,
            Code = book.Code,
            Title = book.Title,
            Author = book.Author,
            PublicationYear = book.PublicationYear,
            IsCirculating = book.IsCirculating
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] int id, BookFormViewModel model)
    {
        if (id != model.Id)
        {
            ModelState.AddModelError(nameof(model.Id), "Thông tin đầu sách không hợp lệ.");
            return ValidationFailure();
        }

        var book = await dbContext.Books.FindAsync(id);
        if (book is null) return NotFound();
        if (!await ValidateFormAsync(model, id)) return ValidationFailure();

        CopyFields(model, book);
        return await SaveAsync("Đã cập nhật đầu sách.");
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var book = await dbContext.Books.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id);
        return book is null ? NotFound() : PartialView("_DeleteModal", book);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id)
    {
        var book = await dbContext.Books.FindAsync(id);
        if (book is null) return NotFound();

        if (await dbContext.LoanSlips.AnyAsync(loan => loan.BookId == id))
        {
            ModelState.AddModelError(string.Empty, "Không thể xóa đầu sách đã có phiếu mượn.");
            return ValidationFailure();
        }

        dbContext.Books.Remove(book);
        return await SaveAsync("Đã xóa đầu sách.");
    }

    private async Task<bool> ValidateFormAsync(BookFormViewModel model, int? id)
    {
        if (!ModelState.IsValid) return false;

        model.Code = model.Code.Trim();
        model.Title = model.Title.Trim();
        model.Author = model.Author.Trim();
        if (model.Code.Length == 0) ModelState.AddModelError(nameof(model.Code), "Vui lòng nhập mã sách.");
        if (model.Title.Length == 0) ModelState.AddModelError(nameof(model.Title), "Vui lòng nhập tên sách.");
        if (model.Author.Length == 0) ModelState.AddModelError(nameof(model.Author), "Vui lòng nhập tác giả.");
        if (await dbContext.Books.AnyAsync(book => book.Code == model.Code && book.Id != id))
        {
            ModelState.AddModelError(nameof(model.Code), "Mã sách đã tồn tại.");
        }
        return ModelState.IsValid;
    }

    private static void CopyFields(BookFormViewModel model, Book book)
    {
        book.Code = model.Code;
        book.Title = model.Title;
        book.Author = model.Author;
        book.PublicationYear = model.PublicationYear!.Value;
        book.IsCirculating = model.IsCirculating;
    }

    private async Task<IActionResult> SaveAsync(string message)
    {
        try
        {
            await dbContext.SaveChangesAsync();
            return Ok(new { message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound(new { message = "Đầu sách không còn tồn tại." });
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            ModelState.AddModelError(nameof(BookFormViewModel.Code), "Mã sách đã tồn tại.");
            return ValidationFailure();
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteExtendedErrorCode: 787 })
        {
            ModelState.AddModelError(string.Empty, "Không thể xóa đầu sách đã có phiếu mượn.");
            return ValidationFailure();
        }
    }

    private async Task<BookListViewModel> BuildListAsync(string? searchTerm, bool? isCirculating, int page)
    {
        var search = searchTerm?.Trim() ?? string.Empty;
        var query = dbContext.Books.AsNoTracking().AsQueryable();
        if (search.Length > 0)
        {
            query = query.Where(book => book.Code.Contains(search) || book.Title.Contains(search) || book.Author.Contains(search));
        }
        if (isCirculating.HasValue)
        {
            query = query.Where(book => book.IsCirculating == isCirculating.Value);
        }

        var totalItems = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)PageSize));
        var currentPage = Math.Clamp(page, 1, totalPages);
        var items = await query.OrderBy(book => book.Code).ThenBy(book => book.Id)
            .Skip((currentPage - 1) * PageSize).Take(PageSize).ToListAsync();
        return new BookListViewModel
        {
            SearchTerm = search,
            IsCirculating = isCirculating,
            CurrentPage = currentPage,
            TotalPages = totalPages,
            TotalItems = totalItems,
            Items = items
        };
    }

    private BadRequestObjectResult ValidationFailure()
    {
        var errors = ModelState.Where(entry => entry.Value?.Errors.Count > 0)
            .ToDictionary(entry => entry.Key, entry => entry.Value!.Errors
                .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                    ? "Giá trị không hợp lệ." : error.ErrorMessage).ToArray());
        return BadRequest(new { message = "Vui lòng kiểm tra dữ liệu.", errors });
    }
}
