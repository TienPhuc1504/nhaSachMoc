using System.Data;
using Microsoft.EntityFrameworkCore;
using MVC_nhaSach.Data;
using MVC_nhaSach.Extensions;
using MVC_nhaSach.Models;
using MVC_nhaSach.Models.Enums;
using MVC_nhaSach.ViewModels.Orders;

namespace MVC_nhaSach.Services;

public class OrderService(ApplicationDbContext context) : IOrderService
{
    public async Task<int> PlaceOrderAsync(
        string userId,
        CheckoutViewModel checkout,
        IReadOnlyList<CartItem> cartItems,
        CancellationToken cancellationToken = default,
        OrderPaymentInfo? paymentInfo = null)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new OrderException("Không xác định được người đặt hàng.");
        }

        if (!string.IsNullOrWhiteSpace(paymentInfo?.TransactionId))
        {
            var existingOrderId = await context.Orders.AsNoTracking()
                .Where(item => item.PaymentTransactionId == paymentInfo.TransactionId && item.UserId == userId)
                .Select(item => item.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (existingOrderId > 0)
            {
                return existingOrderId;
            }
        }

        if (cartItems.Count == 0)
        {
            throw new OrderException("Giỏ hàng đang trống.");
        }

        var requestedItems = cartItems
            .GroupBy(item => item.BookId)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.Quantity));
        if (requestedItems.Values.Any(quantity => quantity < 1))
        {
            throw new OrderException("Số lượng sản phẩm không hợp lệ.");
        }

        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            try
            {
                var bookIds = requestedItems.Keys.ToList();
                var books = await context.Books.Where(book => bookIds.Contains(book.Id))
                    .ToDictionaryAsync(book => book.Id, cancellationToken);
                if (books.Count != requestedItems.Count)
                {
                    throw new OrderException("Một hoặc nhiều sách trong giỏ không còn tồn tại.");
                }

                foreach (var requested in requestedItems)
                {
                    var book = books[requested.Key];
                    if (requested.Value > book.StockQuantity)
                    {
                        throw new OrderException($"Sách “{book.Title}” chỉ còn {book.StockQuantity} sản phẩm.");
                    }
                }

                var payment = paymentInfo ?? new OrderPaymentInfo(
                    checkout.PaymentMethod,
                    PaymentStatus.Unpaid,
                    InitialStatus: OrderStatus.Pending);

                var order = new Order
                {
                    CustomerName = checkout.CustomerName.Trim(),
                    Phone = checkout.Phone.Trim(),
                    Address = checkout.Address.Trim(),
                    Note = string.IsNullOrWhiteSpace(checkout.Note) ? null : checkout.Note.Trim(),
                    OrderDate = DateTime.UtcNow,
                    Status = payment.InitialStatus,
                    PaymentMethod = payment.PaymentMethod,
                    PaymentStatus = payment.PaymentStatus,
                    PaymentTransactionId = payment.TransactionId,
                    PaymentInvoiceId = payment.InvoiceId,
                    PaidAt = payment.PaidAt,
                    PaidUsdAmount = payment.PaidUsdAmount,
                    UserId = userId
                };

                foreach (var requested in requestedItems)
                {
                    var book = books[requested.Key];
                    book.StockQuantity -= requested.Value;
                    order.OrderDetails.Add(new OrderDetail
                    {
                        BookId = book.Id,
                        Quantity = requested.Value,
                        UnitPrice = book.Price
                    });
                }
                order.TotalAmount = order.OrderDetails.Sum(detail => detail.Quantity * detail.UnitPrice);

                context.Orders.Add(order);
                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return order.Id;
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        });
    }

    public async Task UpdateStatusAsync(
        int orderId,
        OrderStatus newStatus,
        CancellationToken cancellationToken = default)
    {
        var strategy = context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            try
            {
                var order = await context.Orders
                    .Include(item => item.OrderDetails)
                    .ThenInclude(detail => detail.Book)
                    .FirstOrDefaultAsync(item => item.Id == orderId, cancellationToken)
                    ?? throw new OrderException("Đơn hàng không tồn tại.");

                if (order.Status == newStatus)
                {
                    await transaction.CommitAsync(cancellationToken);
                    return;
                }

                if (!IsValidTransition(order.Status, newStatus))
                {
                    throw new OrderException($"Không thể chuyển trạng thái từ \"{order.Status.GetDisplayName()}\" sang \"{newStatus.GetDisplayName()}\".");
                }

                if (newStatus == OrderStatus.Cancelled && !order.IsStockRestored)
                {
                    foreach (var detail in order.OrderDetails)
                    {
                        detail.Book.StockQuantity += detail.Quantity;
                    }
                    order.IsStockRestored = true;
                    if (order.PaymentStatus == PaymentStatus.Paid)
                    {
                        order.PaymentStatus = PaymentStatus.Refunded;
                    }
                }
                else if (newStatus == OrderStatus.Completed && order.PaymentStatus == PaymentStatus.Unpaid)
                {
                    order.PaymentStatus = PaymentStatus.Paid;
                    order.PaidAt ??= DateTime.UtcNow;
                }

                order.Status = newStatus;
                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        });
    }

    public async Task CancelByCustomerAsync(
        int orderId,
        string userId,
        CancellationToken cancellationToken = default)
    {
        var strategy = context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            try
            {
                var order = await context.Orders
                    .Include(item => item.OrderDetails)
                    .ThenInclude(detail => detail.Book)
                    .FirstOrDefaultAsync(item => item.Id == orderId && item.UserId == userId, cancellationToken)
                    ?? throw new OrderException("Đơn hàng không tồn tại.");

                if (order.Status != OrderStatus.Pending)
                {
                    throw new OrderException("Chỉ có thể hủy đơn hàng khi đang ở trạng thái Chờ xác nhận.");
                }

                if (!order.IsStockRestored)
                {
                    foreach (var detail in order.OrderDetails)
                    {
                        detail.Book.StockQuantity += detail.Quantity;
                    }
                    order.IsStockRestored = true;
                }

                order.Status = OrderStatus.Cancelled;
                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        });
    }

    public static IReadOnlyList<OrderStatus> GetAllowedNextStatuses(OrderStatus current) => current switch
    {
        OrderStatus.Pending => [OrderStatus.Confirmed, OrderStatus.Cancelled],
        OrderStatus.Confirmed => [OrderStatus.Shipping, OrderStatus.Cancelled],
        OrderStatus.Shipping => [OrderStatus.Completed, OrderStatus.Cancelled],
        _ => []
    };

    private static bool IsValidTransition(OrderStatus current, OrderStatus next) =>
        GetAllowedNextStatuses(current).Contains(next);
}
