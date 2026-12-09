using System.Text.Encodings.Web;
using _678iop.Data;
using _678iop.Models;
using _678iop.Services;
using _678iop.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace _678iop.Controllers;

public class AccountController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    IAuthEmailSender emailSender,
    AppBaseUrlResolver baseUrlResolver) : Controller
{
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AllowAnonymous]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var existingUser = await userManager.FindByEmailAsync(model.Email);
        if (existingUser is not null)
        {
            ModelState.AddModelError(nameof(model.Email), "Email này đã được đăng ký.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email
        };

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var createResult = await userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(createResult);
            return View(model);
        }

        var roleResult = await userManager.AddToRoleAsync(user, "User");
        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(roleResult);
            return View(model);
        }

        await transaction.CommitAsync();
        var sent = await SendConfirmationEmailAsync(user);
        return View("EmailResult", new EmailResultViewModel
        {
            Title = sent ? "Kiểm tra email" : "Tài khoản đã tạo",
            Message = sent
                ? "Nếu email hợp lệ, hướng dẫn xác nhận tài khoản đã được gửi."
                : "Tài khoản đã được tạo nhưng email chưa gửi. Kiểm tra cấu hình SMTP; liên kết xác nhận được ghi trong log Development.",
            Succeeded = sent
        });
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? token)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
        {
            return View("EmailResult", new EmailResultViewModel
            {
                Title = "Liên kết không hợp lệ",
                Message = "Liên kết xác nhận email không hợp lệ hoặc đã hết hạn.",
                Succeeded = false
            });
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return View("EmailResult", new EmailResultViewModel
            {
                Title = "Liên kết không hợp lệ",
                Message = "Liên kết xác nhận email không hợp lệ hoặc đã hết hạn.",
                Succeeded = false
            });
        }

        if (user.EmailConfirmed)
        {
            return View("EmailResult", new EmailResultViewModel
            {
                Title = "Email đã được xác nhận",
                Message = "Email của bạn đã được xác nhận. Bạn có thể đăng nhập.",
                Succeeded = true
            });
        }

        var result = await userManager.ConfirmEmailAsync(user, token);
        return View("EmailResult", new EmailResultViewModel
        {
            Title = result.Succeeded ? "Xác nhận email thành công" : "Liên kết không hợp lệ",
            Message = result.Succeeded
                ? "Tài khoản đã được kích hoạt. Bạn có thể đăng nhập."
                : "Liên kết xác nhận email không hợp lệ hoặc đã hết hạn.",
            Succeeded = result.Succeeded
        });
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResendEmailConfirmation(string? email = null)
    {
        return View(new EmailActionViewModel { Email = email ?? string.Empty });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AllowAnonymous]
    public async Task<IActionResult> ResendEmailConfirmation(EmailActionViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is not null && !user.EmailConfirmed)
        {
            var sent = await SendConfirmationEmailAsync(user);
            if (!sent)
            {
                return View("EmailResult", new EmailResultViewModel
                {
                    Title = "Email chưa được gửi",
                    Message = "Kiểm tra cấu hình SMTP; liên kết xác nhận được ghi trong log Development.",
                    Succeeded = false
                });
            }
        }

        return View("EmailResult", new EmailResultViewModel
        {
            Title = "Kiểm tra email",
            Message = "Nếu tài khoản tồn tại và chưa được xác nhận, hướng dẫn đã được gửi.",
            Succeeded = true
        });
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPassword()
    {
        return View(new EmailActionViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword(EmailActionViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is not null && user.EmailConfirmed)
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var resetUrl = CreateAuthenticationUrl(
                nameof(ResetPassword),
                new { email = user.Email, code = token });
            var encodedUrl = HtmlEncoder.Default.Encode(resetUrl);
            var body = $"<p>Để đặt lại mật khẩu, hãy mở liên kết sau:</p><p><a href=\"{encodedUrl}\">Đặt lại mật khẩu</a></p>";

            var sent = await emailSender.SendAsync(
                user.Email!,
                "Đặt lại mật khẩu",
                body,
                resetUrl);
            if (!sent)
            {
                return View("EmailResult", new EmailResultViewModel
                {
                    Title = "Email chưa được gửi",
                    Message = "Kiểm tra cấu hình SMTP; liên kết đặt lại mật khẩu được ghi trong log Development.",
                    Succeeded = false
                });
            }
        }

        return View("EmailResult", new EmailResultViewModel
        {
            Title = "Kiểm tra email",
            Message = "Nếu tài khoản tồn tại và đã xác nhận email, hướng dẫn đặt lại mật khẩu đã được gửi.",
            Succeeded = true
        });
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResetPassword(string? email, string? code)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code))
        {
            return View("EmailResult", new EmailResultViewModel
            {
                Title = "Liên kết không hợp lệ",
                Message = "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.",
                Succeeded = false
            });
        }

        return View(new ResetPasswordViewModel { Email = email, Code = code });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is null)
        {
            return View("EmailResult", new EmailResultViewModel
            {
                Title = "Không thể đặt lại mật khẩu",
                Message = "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.",
                Succeeded = false
            });
        }

        var result = await userManager.ResetPasswordAsync(user, model.Code, model.Password);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return View(model);
        }

        return View("EmailResult", new EmailResultViewModel
        {
            Title = "Đặt lại mật khẩu thành công",
            Message = "Mật khẩu đã được cập nhật. Bạn có thể đăng nhập bằng mật khẩu mới.",
            Succeeded = true
        });
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await signInManager.PasswordSignInAsync(
            model.Email,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return RedirectToAction("Index", "Home");
        }

        ModelState.AddModelError(
            string.Empty,
            result.IsLockedOut
                ? "Tài khoản đã bị khóa."
                : result.IsNotAllowed
                ? "Tài khoản chưa được xác nhận email."
                : "Email hoặc mật khẩu không chính xác.");

        return View(model);
    }

    private async Task<bool> SendConfirmationEmailAsync(ApplicationUser user)
    {
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var confirmationUrl = CreateAuthenticationUrl(
            nameof(ConfirmEmail),
            new { userId = user.Id, token });
        var encodedUrl = HtmlEncoder.Default.Encode(confirmationUrl);
        var body = $"<p>Để xác nhận email và kích hoạt tài khoản, hãy mở liên kết sau:</p><p><a href=\"{encodedUrl}\">Xác nhận email</a></p>";

        return await emailSender.SendAsync(
            user.Email!,
            "Xác nhận tài khoản",
            body,
            confirmationUrl);
    }

    private string CreateAuthenticationUrl(string action, object routeValues)
    {
        var path = Url.Action(action, "Account", routeValues);
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException($"Could not generate the {action} link.");
        }

        var baseUrl = baseUrlResolver.Resolve(Request);
        return new Uri(new Uri($"{baseUrl.TrimEnd('/')}/"), path.TrimStart('/')).AbsoluteUri;
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }
}
