using Microsoft.AspNetCore.Mvc;
using MVC_nhaSach.Services;
using MVC_nhaSach.ViewModels.Cart;

namespace MVC_nhaSach.Controllers;

public class CartController(ICartService cartService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var sync = await cartService.SyncAndGetItemsAsync(HttpContext.RequestAborted);
        if (sync.Notices.Count > 0)
        {
            TempData["InfoMessage"] = string.Join(" ", sync.Notices);
        }

        return View(new CartViewModel { Items = sync.Items });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int bookId, int quantity = 1, string? returnUrl = null)
    {
        string message;
        var success = false;
        try
        {
            await cartService.AddAsync(bookId, quantity, HttpContext.RequestAborted);
            success = true;
            message = "Đã thêm sách vào giỏ hàng.";
        }
        catch (CartException exception)
        {
            message = exception.Message;
        }

        if (IsAjaxRequest())
        {
            var items = cartService.GetItems();
            var item = items.FirstOrDefault(cartItem => cartItem.BookId == bookId);
            return Json(new
            {
                success,
                message,
                cartCount = items.Sum(cartItem => cartItem.Quantity),
                totalAmount = items.Sum(cartItem => cartItem.LineTotal).ToString("N0") + " đ",
                availableToAdd = item is null ? 0 : Math.Max(0, item.StockQuantity - item.Quantity),
                quantityInCart = item?.Quantity ?? 0
            });
        }

        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(int bookId, int quantity)
    {
        string message;
        var success = false;
        try
        {
            await cartService.UpdateQuantityAsync(bookId, quantity, HttpContext.RequestAborted);
            success = true;
            message = "Đã cập nhật giỏ hàng.";
        }
        catch (CartException exception)
        {
            message = exception.Message;
        }

        if (IsAjaxRequest())
        {
            var items = cartService.GetItems();
            var item = items.FirstOrDefault(cartItem => cartItem.BookId == bookId);
            return Json(new
            {
                success,
                message,
                cartCount = items.Sum(cartItem => cartItem.Quantity),
                totalAmount = items.Sum(cartItem => cartItem.LineTotal).ToString("N0") + " đ",
                itemQuantity = item?.Quantity ?? 0,
                itemSubtotal = (item?.LineTotal ?? 0m).ToString("N0") + " đ",
                isEmpty = items.Count == 0
            });
        }

        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Remove(int bookId)
    {
        cartService.Remove(bookId);
        const string message = "Đã xóa sản phẩm khỏi giỏ hàng.";
        if (IsAjaxRequest())
        {
            var items = cartService.GetItems();
            return Json(new
            {
                success = true,
                message,
                removedBookId = bookId,
                cartCount = items.Sum(cartItem => cartItem.Quantity),
                totalAmount = items.Sum(cartItem => cartItem.LineTotal).ToString("N0") + " đ",
                isEmpty = items.Count == 0
            });
        }

        TempData["SuccessMessage"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Clear()
    {
        cartService.Clear();
        const string message = "Đã xóa toàn bộ giỏ hàng.";
        if (IsAjaxRequest())
        {
            return Json(new
            {
                success = true,
                message,
                cartCount = 0,
                totalAmount = "0 đ",
                isEmpty = true
            });
        }

        TempData["SuccessMessage"] = message;
        return RedirectToAction(nameof(Index));
    }

    private bool IsAjaxRequest() =>
        string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
}
