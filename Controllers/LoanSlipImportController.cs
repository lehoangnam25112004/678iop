using System.Security.Claims;
using _678iop.Services;
using _678iop.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace _678iop.Controllers;

[Authorize]
public class LoanSlipImportController(LoanSlipImportService importService) : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View(new LoanSlipImportViewModel { SuccessMessage = TempData["ImportSuccess"] as string });
    }

    [HttpGet]
    public IActionResult Template()
    {
        return File(importService.CreateTemplate(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "mau-phieu-muon.xlsx");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Preview(IFormFile? file)
    {
        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var model = new LoanSlipImportViewModel();
        try
        {
            model.Preview = await importService.PreviewAsync(file, ownerId);
        }
        catch (LoanSlipImportException exception)
        {
            model.ErrorMessage = exception.Message;
        }

        return View("Index", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(string? token, string? mode)
    {
        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        if (mode is not ("Skip" or "Overwrite"))
        {
            return View("Index", new LoanSlipImportViewModel { ErrorMessage = "Cách xử lý mã trùng không hợp lệ." });
        }

        try
        {
            TempData["ImportSuccess"] = await importService.ConfirmAsync(token, ownerId, mode == "Overwrite");
            return RedirectToAction(nameof(Index));
        }
        catch (LoanSlipImportException exception)
        {
            return View("Index", new LoanSlipImportViewModel { ErrorMessage = exception.Message });
        }
    }
}
