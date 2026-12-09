using _678iop.Data;
using _678iop.Models;
using _678iop.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace _678iop.Controllers;

[Authorize]
public class LoanSlipController(ApplicationDbContext dbContext) : Controller
{
    private const int PageSize = 10;

    [HttpGet]
    public async Task<IActionResult> Index(string? searchTerm, int? bookId, int page = 1)
    {
        return ModelState.IsValid
            ? View(await BuildListAsync(searchTerm, bookId, page))
            : ValidationFailure();
    }

    [HttpGet]
    public async Task<IActionResult> Table(string? searchTerm, int? bookId, int page = 1)
    {
        return ModelState.IsValid
            ? PartialView("_LoanSlipTable", await BuildListAsync(searchTerm, bookId, page))
            : ValidationFailure();
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        return PartialView("_CreateModal", new LoanSlipFormViewModel
        {
            BookOptions = await GetBookOptionsAsync()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LoanSlipFormViewModel model)
    {
        if (!await ValidateFormAsync(model))
        {
            return ValidationFailure();
        }

        var loan = new LoanSlip();
        CopyFields(model, loan);
        dbContext.LoanSlips.Add(loan);
        return await SaveAsync("Đã thêm phiếu mượn.");
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var loan = await GetRowAsync(id);
        return loan is null ? NotFound() : PartialView("_DetailModal", loan);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var loan = await dbContext.LoanSlips.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id);
        if (loan is null)
        {
            return NotFound();
        }

        return PartialView("_EditModal", new LoanSlipFormViewModel
        {
            Id = loan.Id,
            Code = loan.Code,
            BorrowerName = loan.BorrowerName,
            LoanDate = loan.LoanDate,
            DueDate = loan.DueDate,
            LoanFee = loan.LoanFee,
            BookId = loan.BookId,
            BookOptions = await GetBookOptionsAsync(loan.BookId)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] int id, LoanSlipFormViewModel model)
    {
        if (id != model.Id)
        {
            ModelState.AddModelError(nameof(model.Id), "Thông tin phiếu mượn không hợp lệ.");
            return ValidationFailure();
        }

        var loan = await dbContext.LoanSlips.FindAsync(id);
        if (loan is null)
        {
            return NotFound();
        }

        if (!await ValidateFormAsync(model))
        {
            return ValidationFailure();
        }

        CopyFields(model, loan);
        return await SaveAsync("Đã cập nhật phiếu mượn.");
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var loan = await GetRowAsync(id);
        return loan is null ? NotFound() : PartialView("_DeleteModal", loan);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id)
    {
        var loan = await dbContext.LoanSlips.FindAsync(id);
        if (loan is null)
        {
            return NotFound();
        }

        dbContext.LoanSlips.Remove(loan);
        return await SaveAsync("Đã xóa phiếu mượn.");
    }

    private async Task<bool> ValidateFormAsync(LoanSlipFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return false;
        }

        model.Code = model.Code.Trim();
        model.BorrowerName = model.BorrowerName.Trim();
        if (model.Code.Length == 0)
        {
            ModelState.AddModelError(nameof(model.Code), "Vui lòng nhập mã phiếu.");
        }
        if (model.BorrowerName.Length == 0)
        {
            ModelState.AddModelError(nameof(model.BorrowerName), "Vui lòng nhập tên người mượn.");
        }
        if (!model.BookId.HasValue || !await dbContext.Books.AnyAsync(book => book.Id == model.BookId))
        {
            ModelState.AddModelError(nameof(model.BookId), "Đầu sách không tồn tại.");
        }
        if (await dbContext.LoanSlips.AnyAsync(loan => loan.Code == model.Code && loan.Id != model.Id))
        {
            ModelState.AddModelError(nameof(model.Code), "Mã phiếu đã tồn tại.");
        }

        return ModelState.IsValid;
    }

    private static void CopyFields(LoanSlipFormViewModel model, LoanSlip loan)
    {
        loan.Code = model.Code;
        loan.BorrowerName = model.BorrowerName;
        loan.LoanDate = model.LoanDate!.Value;
        loan.DueDate = model.DueDate!.Value;
        loan.LoanFee = model.LoanFee!.Value;
        loan.BookId = model.BookId!.Value;
    }

    private async Task<IActionResult> SaveAsync(string successMessage)
    {
        try
        {
            await dbContext.SaveChangesAsync();
            return Ok(new { message = successMessage });
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound(new { message = "Phiếu mượn không còn tồn tại." });
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            ModelState.AddModelError(nameof(LoanSlipFormViewModel.Code), "Mã phiếu đã tồn tại.");
            return ValidationFailure();
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteExtendedErrorCode: 787 })
        {
            ModelState.AddModelError(nameof(LoanSlipFormViewModel.BookId), "Đầu sách không còn tồn tại.");
            return ValidationFailure();
        }
    }

    private async Task<LoanSlipListViewModel> BuildListAsync(string? searchTerm, int? bookId, int page)
    {
        var search = searchTerm?.Trim() ?? string.Empty;
        var query = dbContext.LoanSlips.AsNoTracking().Include(loan => loan.Book).AsQueryable();
        if (search.Length > 0)
        {
            query = query.Where(loan => loan.Code.Contains(search) ||
                                        loan.BorrowerName.Contains(search) ||
                                        loan.Book.Code.Contains(search) ||
                                        loan.Book.Title.Contains(search));
        }
        if (bookId.HasValue)
        {
            query = query.Where(loan => loan.BookId == bookId.Value);
        }

        var totalItems = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)PageSize));
        var currentPage = Math.Clamp(page, 1, totalPages);
        var items = await query.OrderBy(loan => loan.Code)
            .ThenBy(loan => loan.Id)
            .Skip((currentPage - 1) * PageSize)
            .Take(PageSize)
            .Select(loan => new LoanSlipRowViewModel
            {
                Id = loan.Id,
                Code = loan.Code,
                BorrowerName = loan.BorrowerName,
                LoanDate = loan.LoanDate,
                DueDate = loan.DueDate,
                LoanFee = loan.LoanFee,
                BookCode = loan.Book.Code,
                BookTitle = loan.Book.Title
            })
            .ToListAsync();

        return new LoanSlipListViewModel
        {
            SearchTerm = search,
            SelectedBookId = bookId,
            CurrentPage = currentPage,
            TotalPages = totalPages,
            TotalItems = totalItems,
            BookOptions = await GetBookOptionsAsync(bookId),
            Items = items
        };
    }

    private Task<LoanSlipRowViewModel?> GetRowAsync(int id)
    {
        return dbContext.LoanSlips.AsNoTracking()
            .Include(loan => loan.Book)
            .Where(loan => loan.Id == id)
            .Select(loan => new LoanSlipRowViewModel
            {
                Id = loan.Id,
                Code = loan.Code,
                BorrowerName = loan.BorrowerName,
                LoanDate = loan.LoanDate,
                DueDate = loan.DueDate,
                LoanFee = loan.LoanFee,
                BookCode = loan.Book.Code,
                BookTitle = loan.Book.Title
            })
            .SingleOrDefaultAsync();
    }

    private async Task<IReadOnlyList<SelectListItem>> GetBookOptionsAsync(int? selectedBookId = null)
    {
        var books = await dbContext.Books.AsNoTracking()
            .OrderBy(book => book.Code)
            .Select(book => new { book.Id, book.Code, book.Title, book.IsCirculating })
            .ToListAsync();
        return books.Select(book => new SelectListItem
        {
            Value = book.Id.ToString(),
            Text = $"{book.Code} - {book.Title}{(book.IsCirculating ? string.Empty : " (Ngừng lưu hành)")}",
            Selected = book.Id == selectedBookId
        }).ToList();
    }

    private BadRequestObjectResult ValidationFailure()
    {
        var errors = ModelState.Where(entry => entry.Value?.Errors.Count > 0)
            .ToDictionary(entry => entry.Key, entry => entry.Value!.Errors
                .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                    ? "Giá trị không hợp lệ." : error.ErrorMessage)
                .ToArray());
        return BadRequest(new { message = "Vui lòng kiểm tra dữ liệu.", errors });
    }
}
