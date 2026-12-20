using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using MVC_nhaSach.Services;

namespace MVC_nhaSach.Controllers;

public sealed class NewsletterSubscribeRequest
{
    [Required(ErrorMessage = "Vui lòng nhập địa chỉ email.")]
    [EmailAddress(ErrorMessage = "Địa chỉ email không đúng định dạng.")]
    [StringLength(160, ErrorMessage = "Email không được vượt quá 160 ký tự.")]
    public string Email { get; set; } = string.Empty;

    public string? Honeypot { get; set; }
}

public class NewsletterController(
    MailChimpService mailChimpService,
    ILogger<NewsletterController> logger) : Controller
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Subscribe(
        [FromForm] NewsletterSubscribeRequest model,
        CancellationToken cancellationToken)
    {
        var honeypotField = mailChimpService.Options.HoneypotFieldName;
        var honeypotValue = !string.IsNullOrWhiteSpace(honeypotField)
            ? Request.Form[honeypotField].ToString()
            : model.Honeypot;

        // Bot trap: silently pretend success without calling MailChimp.
        if (!string.IsNullOrWhiteSpace(honeypotValue))
        {
            return Respond(true, "Cảm ơn bạn đã đăng ký nhận bản tin Nhà sách Mộc.");
        }

        if (!ModelState.IsValid)
        {
            var error = ModelState.Values
                .SelectMany(entry => entry.Errors)
                .Select(err => err.ErrorMessage)
                .FirstOrDefault(msg => !string.IsNullOrWhiteSpace(msg))
                ?? "Vui lòng nhập địa chỉ email hợp lệ.";
            return Respond(false, error, StatusCodes.Status400BadRequest);
        }

        try
        {
            var result = await mailChimpService.SubscribeAsync(model.Email, cancellationToken);
            return Respond(
                result.Success,
                result.Message,
                result.Success ? StatusCodes.Status200OK : StatusCodes.Status400BadRequest);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Lỗi khi gửi đăng ký bản tin MailChimp.");
            return Respond(
                false,
                "Không thể kết nối tới dịch vụ bản tin lúc này. Vui lòng thử lại sau.",
                StatusCodes.Status502BadGateway);
        }
    }

    private IActionResult Respond(bool success, string message, int statusCode = StatusCodes.Status200OK)
    {
        if (string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase)
            || Request.Headers.Accept.Any(accept => accept?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true))
        {
            return StatusCode(statusCode, new { success, message });
        }

        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        var referer = Request.Headers.Referer.ToString();
        if (Uri.TryCreate(referer, UriKind.Absolute, out var uri)
            && string.Equals(uri.Host, Request.Host.Host, StringComparison.OrdinalIgnoreCase))
        {
            return LocalRedirect(uri.PathAndQuery);
        }

        return RedirectToAction("Index", "Home");
    }
}
