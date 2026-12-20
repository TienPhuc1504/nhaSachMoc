using Microsoft.AspNetCore.Mvc;
using MVC_nhaSach.Services;

namespace MVC_nhaSach.ViewComponents;

public class CartSummaryViewComponent(ICartService cartService) : ViewComponent
{
    public IViewComponentResult Invoke(bool compact = false)
    {
        ViewData["Compact"] = compact;
        return View(cartService.GetTotalQuantity());
    }
}
