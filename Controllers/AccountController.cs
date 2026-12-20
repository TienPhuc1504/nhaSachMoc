using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MVC_nhaSach.Data;
using MVC_nhaSach.Models;
using MVC_nhaSach.Services;
using MVC_nhaSach.ViewModels.Account;

namespace MVC_nhaSach.Controllers;

public class AccountController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IShippingAddressService addressService) : Controller
{
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim()
        };

        var createResult = await userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            AddIdentityErrors(createResult);
            return View(model);
        }

        var roleResult = await userManager.AddToRoleAsync(user, IdentitySeeder.CustomerRole);
        if (!roleResult.Succeeded)
        {
            await userManager.DeleteAsync(user);
            AddIdentityErrors(roleResult);
            return View(model);
        }

        await signInManager.SignInAsync(user, isPersistent: false);
        TempData["SuccessMessage"] = "Đăng ký tài khoản thành công.";
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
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
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await signInManager.PasswordSignInAsync(
            model.Email.Trim(), model.Password, model.RememberMe, lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.IsLockedOut
                ? "Tài khoản tạm thời bị khóa do đăng nhập sai nhiều lần."
                : "Email hoặc mật khẩu không đúng.");
            return View(model);
        }

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return LocalRedirect(model.ReturnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Profile(bool edit = false)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        await PopulateProfileViewDataAsync(user);
        ViewBag.IsEditingProfile = edit;
        return View(new ProfileViewModel
        {
            FullName = user.FullName,
            Phone = user.PhoneNumber ?? string.Empty
        });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        if (!ModelState.IsValid)
        {
            await PopulateProfileViewDataAsync(user);
            ViewBag.IsEditingProfile = true;
            return View(model);
        }

        user.FullName = model.FullName.Trim();
        user.PhoneNumber = model.Phone.Trim();
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            await PopulateProfileViewDataAsync(user);
            ViewBag.IsEditingProfile = true;
            return View(model);
        }

        TempData["SuccessMessage"] = "Đã cập nhật thông tin cá nhân.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Addresses()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        var addresses = await addressService.GetAddressesAsync(user.Id, HttpContext.RequestAborted);
        ViewBag.AddressCount = addresses.Count;
        return View(new AddressBookViewModel
        {
            Email = user.Email ?? string.Empty,
            Addresses = addresses,
            Form = new UserAddressFormViewModel
            {
                Label = "Nhà riêng",
                RecipientName = user.FullName,
                Phone = user.PhoneNumber ?? string.Empty,
                IsDefault = addresses.Count == 0
            }
        });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAddress([Bind(Prefix = "Form")] UserAddressFormViewModel form)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        if (!ModelState.IsValid)
        {
            var addresses = await addressService.GetAddressesAsync(user.Id, HttpContext.RequestAborted);
            ViewBag.AddressCount = addresses.Count;
            return View(nameof(Addresses), new AddressBookViewModel
            {
                Email = user.Email ?? string.Empty,
                Addresses = addresses,
                Form = form,
                OpenModal = true
            });
        }

        var input = new UserAddressInput(
            form.Label,
            form.RecipientName,
            form.Phone,
            form.AddressLine,
            form.IsDefault);

        var result = form.Id > 0
            ? await addressService.UpdateAsync(user.Id, form.Id, input, HttpContext.RequestAborted)
            : await addressService.CreateAsync(user.Id, input, HttpContext.RequestAborted);

        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Không thể lưu địa chỉ giao hàng.";
            return RedirectToAction(nameof(Addresses));
        }

        TempData["SuccessMessage"] = form.Id > 0
            ? "Đã cập nhật địa chỉ giao hàng."
            : "Đã thêm địa chỉ giao hàng mới.";
        return RedirectToAction(nameof(Addresses));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetDefaultAddress(int id)
    {
        var userId = userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId)) return Challenge();

        var result = await addressService.SetDefaultAsync(userId, id, HttpContext.RequestAborted);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded
            ? "Đã đặt địa chỉ giao hàng mặc định."
            : (result.ErrorMessage ?? "Không thể cập nhật địa chỉ mặc định.");

        return RedirectToAction(nameof(Addresses));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAddress(int id)
    {
        var userId = userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId)) return Challenge();

        var result = await addressService.DeleteAsync(userId, id, HttpContext.RequestAborted);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Không thể xóa địa chỉ giao hàng.";
        }
        else if (result.PromotedDefault is not null)
        {
            TempData["SuccessMessage"] = $"Đã xóa địa chỉ. Hệ thống tự đặt \"{result.PromotedDefault.Label} — {result.PromotedDefault.RecipientName}\" làm mặc định.";
        }
        else
        {
            TempData["SuccessMessage"] = "Đã xóa địa chỉ giao hàng.";
        }

        return RedirectToAction(nameof(Addresses));
    }

    private async Task PopulateProfileViewDataAsync(ApplicationUser user)
    {
        var addresses = await addressService.GetAddressesAsync(user.Id, HttpContext.RequestAborted);
        ViewBag.Email = user.Email;
        ViewBag.DefaultAddress = addresses.FirstOrDefault(address => address.IsDefault) ?? addresses.FirstOrDefault();
        ViewBag.AddressCount = addresses.Count;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }
}
