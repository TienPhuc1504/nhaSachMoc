using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MVC_nhaSach.Areas.Admin.ViewModels;
using MVC_nhaSach.Data;
using MVC_nhaSach.Models;
using MVC_nhaSach.Models.Enums;

namespace MVC_nhaSach.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = IdentitySeeder.AdminRole)]
public class DashboardController(
    ApplicationDbContext context,
    UserManager<ApplicationUser> userManager) : Controller
{
    private const int LowStockThreshold = 5;

    public async Task<IActionResult> Index()
    {
        var now = DateTime.UtcNow;
        var firstMonth = new DateTime(now.Year, now.Month, 1).AddMonths(-5);

        var monthlyData = await context.Orders.AsNoTracking()
            .Where(order => order.Status == OrderStatus.Completed && order.OrderDate >= firstMonth)
            .GroupBy(order => new { order.OrderDate.Year, order.OrderDate.Month })
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                Revenue = group.Sum(order => order.TotalAmount)
            })
            .ToListAsync();

        var revenueByMonth = Enumerable.Range(0, 6)
            .Select(offset => firstMonth.AddMonths(offset))
            .Select(month => new MonthlyRevenueViewModel
            {
                Label = $"{month.Month:00}/{month.Year}",
                Revenue = monthlyData.FirstOrDefault(item => item.Year == month.Year && item.Month == month.Month)?.Revenue ?? 0
            })
            .ToList();

        var statusGroups = await context.Orders.AsNoTracking()
            .GroupBy(order => order.Status)
            .Select(group => new
            {
                Status = group.Key,
                Count = group.Count(),
                TotalAmount = group.Sum(order => order.TotalAmount)
            })
            .ToListAsync();

        var statusLookup = statusGroups.ToDictionary(item => item.Status);
        var orderedStatuses = new[]
        {
            OrderStatus.Pending,
            OrderStatus.Confirmed,
            OrderStatus.Shipping,
            OrderStatus.Completed,
            OrderStatus.Cancelled
        };

        var orderStatusBreakdown = orderedStatuses
            .Select(status => new OrderStatusSummaryViewModel
            {
                Status = status,
                Count = statusLookup.TryGetValue(status, out var entry) ? entry.Count : 0,
                TotalAmount = statusLookup.TryGetValue(status, out var entryAmount) ? entryAmount.TotalAmount : 0
            })
            .ToList();

        var paymentGroups = await context.Orders.AsNoTracking()
            .Where(order => order.Status != OrderStatus.Cancelled)
            .GroupBy(order => order.PaymentMethod)
            .Select(group => new
            {
                Method = group.Key,
                OrderCount = group.Count(),
                PaidCount = group.Count(order => order.PaymentStatus == PaymentStatus.Paid),
                TotalAmount = group.Sum(order => order.TotalAmount)
            })
            .ToListAsync();

        var paymentLookup = paymentGroups.ToDictionary(item => item.Method);
        var orderedMethods = new[] { PaymentMethod.Cod, PaymentMethod.VnPay, PaymentMethod.PayPal };
        var paymentBreakdown = orderedMethods
            .Select(method => new PaymentMethodSummaryViewModel
            {
                Method = method,
                OrderCount = paymentLookup.TryGetValue(method, out var entry) ? entry.OrderCount : 0,
                PaidCount = paymentLookup.TryGetValue(method, out var paidEntry) ? paidEntry.PaidCount : 0,
                TotalAmount = paymentLookup.TryGetValue(method, out var amountEntry) ? amountEntry.TotalAmount : 0
            })
            .ToList();

        var pendingCount = statusLookup.TryGetValue(OrderStatus.Pending, out var p) ? p.Count : 0;
        var confirmedCount = statusLookup.TryGetValue(OrderStatus.Confirmed, out var cf) ? cf.Count : 0;
        var shippingCount = statusLookup.TryGetValue(OrderStatus.Shipping, out var sh) ? sh.Count : 0;
        var completedCount = statusLookup.TryGetValue(OrderStatus.Completed, out var cp) ? cp.Count : 0;
        var cancelledCount = statusLookup.TryGetValue(OrderStatus.Cancelled, out var cn) ? cn.Count : 0;

        var model = new DashboardViewModel
        {
            TotalRevenue = statusLookup.TryGetValue(OrderStatus.Completed, out var completedEntry) ? completedEntry.TotalAmount : 0,
            PaidOnlineRevenue = await context.Orders.AsNoTracking()
                .Where(order => order.PaymentMethod != PaymentMethod.Cod && order.PaymentStatus == PaymentStatus.Paid)
                .SumAsync(order => (decimal?)order.TotalAmount) ?? 0,
            TotalOrders = statusGroups.Sum(group => group.Count),
            PendingOrdersCount = pendingCount,
            ActiveOrdersCount = confirmedCount + shippingCount,
            CompletedOrdersCount = completedCount,
            CancelledOrdersCount = cancelledCount,
            TotalBooks = await context.Books.CountAsync(),
            TotalCategories = await context.Categories.CountAsync(),
            LowStockBooksCount = await context.Books.CountAsync(book => book.StockQuantity <= LowStockThreshold),
            OutOfStockBooksCount = await context.Books.CountAsync(book => book.StockQuantity == 0),
            TotalUsers = await userManager.Users.CountAsync(),
            TopSellingBooks = await context.OrderDetails.AsNoTracking()
                .Where(detail => detail.Order.Status == OrderStatus.Completed)
                .GroupBy(detail => new { detail.BookId, detail.Book.Title })
                .Select(group => new TopSellingBookViewModel
                {
                    BookId = group.Key.BookId,
                    Title = group.Key.Title,
                    QuantitySold = group.Sum(detail => detail.Quantity),
                    Revenue = group.Sum(detail => detail.Quantity * detail.UnitPrice)
                })
                .OrderByDescending(item => item.QuantitySold)
                .Take(5)
                .ToListAsync(),
            LatestOrders = await context.Orders.AsNoTracking()
                .Include(order => order.OrderDetails)
                .OrderByDescending(order => order.OrderDate)
                .Take(6)
                .ToListAsync(),
            LowStockBooks = await context.Books.AsNoTracking()
                .Include(book => book.Category)
                .Where(book => book.StockQuantity <= LowStockThreshold)
                .OrderBy(book => book.StockQuantity)
                .ThenBy(book => book.Title)
                .Take(6)
                .ToListAsync(),
            RevenueByMonth = revenueByMonth,
            OrderStatusBreakdown = orderStatusBreakdown,
            PaymentMethodBreakdown = paymentBreakdown
        };

        return View(model);
    }
}
