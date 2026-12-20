using MVC_nhaSach.Models;
using MVC_nhaSach.Models.Enums;

namespace MVC_nhaSach.Areas.Admin.ViewModels;

public class DashboardViewModel
{
    public decimal TotalRevenue { get; set; }
    public decimal PaidOnlineRevenue { get; set; }
    public int TotalOrders { get; set; }
    public int PendingOrdersCount { get; set; }
    public int ActiveOrdersCount { get; set; }
    public int CompletedOrdersCount { get; set; }
    public int CancelledOrdersCount { get; set; }
    public int TotalBooks { get; set; }
    public int TotalCategories { get; set; }
    public int LowStockBooksCount { get; set; }
    public int OutOfStockBooksCount { get; set; }
    public int TotalUsers { get; set; }
    public IReadOnlyList<TopSellingBookViewModel> TopSellingBooks { get; set; } = [];
    public IReadOnlyList<Order> LatestOrders { get; set; } = [];
    public IReadOnlyList<Book> LowStockBooks { get; set; } = [];
    public IReadOnlyList<MonthlyRevenueViewModel> RevenueByMonth { get; set; } = [];
    public IReadOnlyList<OrderStatusSummaryViewModel> OrderStatusBreakdown { get; set; } = [];
    public IReadOnlyList<PaymentMethodSummaryViewModel> PaymentMethodBreakdown { get; set; } = [];
}

public class TopSellingBookViewModel
{
    public int BookId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int QuantitySold { get; set; }
    public decimal Revenue { get; set; }
}

public class MonthlyRevenueViewModel
{
    public string Label { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
}

public class OrderStatusSummaryViewModel
{
    public OrderStatus Status { get; set; }
    public int Count { get; set; }
    public decimal TotalAmount { get; set; }
}

public class PaymentMethodSummaryViewModel
{
    public PaymentMethod Method { get; set; }
    public int OrderCount { get; set; }
    public int PaidCount { get; set; }
    public decimal TotalAmount { get; set; }
}
