using MVC_nhaSach.Models;
using MVC_nhaSach.Models.Enums;
using MVC_nhaSach.ViewModels.Orders;

namespace MVC_nhaSach.Services;

public sealed record OrderPaymentInfo(
    PaymentMethod PaymentMethod,
    PaymentStatus PaymentStatus,
    string? TransactionId = null,
    DateTime? PaidAt = null,
    decimal? PaidUsdAmount = null,
    OrderStatus InitialStatus = OrderStatus.Pending,
    string? InvoiceId = null);

public interface IOrderService
{
    Task<int> PlaceOrderAsync(
        string userId,
        CheckoutViewModel checkout,
        IReadOnlyList<CartItem> cartItems,
        CancellationToken cancellationToken = default,
        OrderPaymentInfo? paymentInfo = null);

    Task UpdateStatusAsync(
        int orderId,
        OrderStatus newStatus,
        CancellationToken cancellationToken = default);

    Task CancelByCustomerAsync(
        int orderId,
        string userId,
        CancellationToken cancellationToken = default);
}
