using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MVC_nhaSach.Data;
using MVC_nhaSach.Models;
using MVC_nhaSach.Models.Enums;
using MVC_nhaSach.Services;
using MVC_nhaSach.ViewModels.Orders;

namespace MVC_nhaSach.Controllers;

[Authorize]
public class OrdersController(
    ApplicationDbContext context,
    UserManager<ApplicationUser> userManager,
    ICartService cartService,
    IOrderService orderService,
    IShippingAddressService addressService,
    PaypalClient paypalClient,
    IVnPayService vnPayService,
    ILogger<OrdersController> logger) : Controller
{
    private const string PendingPayPalSessionKey = "MVCNhaSach.PendingPayPalCheckout";
    private const string PendingVnPaySessionKey = "MVCNhaSach.PendingVnPayCheckout";

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = userManager.GetUserId(User)!;
        var orders = await context.Orders.AsNoTracking()
            .Where(order => order.UserId == userId)
            .Include(order => order.OrderDetails)
            .OrderByDescending(order => order.OrderDate)
            .ToListAsync();
        return View(orders);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var userId = userManager.GetUserId(User)!;
        var order = await context.Orders.AsNoTracking()
            .Where(item => item.Id == id && item.UserId == userId)
            .Include(item => item.OrderDetails)
            .ThenInclude(detail => detail.Book)
            .FirstOrDefaultAsync();
        return order is null ? NotFound() : View(order);
    }

    [HttpGet]
    public async Task<IActionResult> Checkout()
    {
        var sync = await cartService.SyncAndGetItemsAsync(HttpContext.RequestAborted);
        if (sync.Notices.Count > 0)
        {
            TempData["InfoMessage"] = string.Join(" ", sync.Notices);
        }

        if (sync.Items.Count == 0)
        {
            TempData["ErrorMessage"] = "Giỏ hàng đang trống.";
            return RedirectToAction("Index", "Cart");
        }

        var user = await PopulateCheckoutViewDataAsync(sync.Items);
        var defaultAddress = ViewBag.DefaultAddress as UserAddress;
        return View(new CheckoutViewModel
        {
            DeliverToMyself = true,
            PaymentMethod = PaymentMethod.Cod,
            CustomerName = defaultAddress?.RecipientName ?? user?.FullName ?? string.Empty,
            Phone = defaultAddress?.Phone ?? user?.PhoneNumber ?? string.Empty,
            Address = defaultAddress?.AddressLine ?? user?.ShippingAddress ?? string.Empty
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(CheckoutViewModel model)
    {
        var sync = await cartService.SyncAndGetItemsAsync(HttpContext.RequestAborted);
        var cartItems = sync.Items;
        if (cartItems.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "Giỏ hàng đang trống.");
        }

        if (model.PaymentMethod == PaymentMethod.PayPal)
        {
            ModelState.AddModelError(string.Empty, "Vui lòng nhấn nút thanh toán PayPal ở bên dưới để hoàn tất giao dịch.");
        }

        if (model.PaymentMethod == PaymentMethod.VnPay && !vnPayService.Options.IsConfigured)
        {
            ModelState.AddModelError(string.Empty, "Cổng thanh toán VNPAY chưa được cấu hình.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateCheckoutViewDataAsync(cartItems);
            return View(model);
        }

        if (model.PaymentMethod == PaymentMethod.VnPay)
        {
            var stockError = await ValidateCartStockAsync(cartItems, HttpContext.RequestAborted);
            if (stockError is not null)
            {
                ModelState.AddModelError(string.Empty, stockError);
                await PopulateCheckoutViewDataAsync(cartItems);
                return View(model);
            }

            var totalVnd = cartItems.Sum(item => item.LineTotal);
            var txnRef = $"{DateTime.UtcNow:yyyyMMddHHmmss}{Random.Shared.Next(1000, 9999)}";
            var returnUrl = !string.IsNullOrWhiteSpace(vnPayService.Options.PaymentBackReturnUrl)
                ? vnPayService.Options.PaymentBackReturnUrl
                : Url.Action(nameof(VnPayCallback), "Orders", null, Request.Scheme)
                    ?? $"{Request.Scheme}://{Request.Host}/Orders/VnPayCallback";

            var pendingVnPay = new PendingVnPayCheckout(
                txnRef,
                model.CustomerName.Trim(),
                model.Phone.Trim(),
                model.Address.Trim(),
                string.IsNullOrWhiteSpace(model.Note) ? null : model.Note.Trim(),
                model.DeliverToMyself,
                model.SaveNewAddress,
                model.NewAddressLabel,
                totalVnd);

            HttpContext.Session.SetString(PendingVnPaySessionKey, JsonSerializer.Serialize(pendingVnPay));

            var paymentUrl = vnPayService.CreatePaymentUrl(HttpContext, new VnPaymentRequestModel
            {
                TxnRef = txnRef,
                OrderInfo = $"Thanh toan don hang Nha sach Moc {txnRef}",
                AmountVnd = totalVnd,
                CreatedDateUtc = DateTime.UtcNow,
                ReturnUrl = returnUrl
            });

            return Redirect(paymentUrl);
        }

        try
        {
            var userId = userManager.GetUserId(User)!;
            var (profileOk, profileSaved, profileErrors) = await TryUpdateProfileIfRequestedAsync(model);
            if (!profileOk)
            {
                if (profileErrors.Count == 0)
                {
                    return Challenge();
                }

                foreach (var error in profileErrors)
                {
                    ModelState.AddModelError(string.Empty, error);
                }

                await PopulateCheckoutViewDataAsync(cartItems);
                return View(model);
            }

            var orderId = await orderService.PlaceOrderAsync(
                userId,
                model,
                cartItems,
                HttpContext.RequestAborted,
                new OrderPaymentInfo(
                    PaymentMethod.Cod,
                    PaymentStatus.Unpaid,
                    InitialStatus: OrderStatus.Pending));

            cartService.Clear();
            TempData["SuccessMessage"] = profileSaved
                ? $"Đặt hàng thành công. Mã đơn hàng: #{orderId}. Thông tin giao hàng đã được lưu vào hồ sơ."
                : $"Đặt hàng thành công. Mã đơn hàng: #{orderId}.";
            return RedirectToAction(nameof(Details), new { id = orderId });
        }
        catch (OrderException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            await PopulateCheckoutViewDataAsync(cartItems);
            return View(model);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Không thể tạo đơn hàng cho người dùng {UserId}.", userManager.GetUserId(User));
            ModelState.AddModelError(string.Empty, "Không thể hoàn tất đơn hàng lúc này. Vui lòng thử lại.");
            await PopulateCheckoutViewDataAsync(cartItems);
            return View(model);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreatePayPalOrder([FromBody] CheckoutViewModel? model)
    {
        if (!paypalClient.Options.IsConfigured)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Cổng thanh toán PayPal chưa được cấu hình."
            });
        }

        if (model is null)
        {
            return BadRequest(new { message = "Vui lòng điền đầy đủ thông tin giao hàng trước khi thanh toán." });
        }

        model.PaymentMethod = PaymentMethod.PayPal;
        ModelState.Clear();
        if (!TryValidateModel(model))
        {
            var firstError = ModelState.Values
                .SelectMany(entry => entry.Errors)
                .Select(error => error.ErrorMessage)
                .FirstOrDefault(message => !string.IsNullOrWhiteSpace(message))
                ?? "Thông tin giao hàng chưa hợp lệ.";
            return BadRequest(new { message = firstError });
        }

        var sync = await cartService.SyncAndGetItemsAsync(HttpContext.RequestAborted);
        if (sync.Items.Count == 0)
        {
            return BadRequest(new { message = "Giỏ hàng đang trống. Vui lòng thêm sách trước khi thanh toán." });
        }

        var stockError = await ValidateCartStockAsync(sync.Items, HttpContext.RequestAborted);
        if (stockError is not null)
        {
            return BadRequest(new { message = stockError });
        }

        var totalVnd = sync.Items.Sum(item => item.LineTotal);
        var paypalItems = sync.Items
            .Select(item => new PayPalOrderItemInput(
                $"BOOK-{item.BookId}",
                item.Title,
                paypalClient.ConvertVndToUsd(item.UnitPrice),
                item.Quantity))
            .ToList();
        var totalUsd = paypalItems.Sum(item => item.UnitAmountUsd * item.Quantity);
        var totalQuantity = paypalItems.Sum(item => item.Quantity);
        var reference = $"MOC-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var customerName = model.CustomerName.Trim();
        var phone = model.Phone.Trim();
        var address = model.Address.Trim();
        var note = string.IsNullOrWhiteSpace(model.Note) ? null : model.Note.Trim();
        var summaryTitles = string.Join(", ", sync.Items.Take(2).Select(item => item.Title));
        var extraCount = sync.Items.Count > 2 ? $" +{sync.Items.Count - 2} khac" : string.Empty;
        var description = $"Don hang {reference} ({totalQuantity} sach): {summaryTitles}{extraCount}";
        var customId = $"{customerName} | {phone} | {address}";

        try
        {
            var response = await paypalClient.CreateOrderAsync(
                totalUsd,
                paypalClient.Options.Currency,
                reference,
                new PayPalOrderDetails(
                    Description: description,
                    InvoiceId: reference,
                    CustomId: customId,
                    RecipientName: customerName,
                    ShippingAddress: address,
                    Items: paypalItems),
                HttpContext.RequestAborted);

            var pending = new PendingPayPalCheckout(
                response.Id,
                customerName,
                phone,
                address,
                note,
                model.DeliverToMyself,
                model.SaveNewAddress,
                model.NewAddressLabel,
                totalVnd,
                totalUsd,
                reference);

            HttpContext.Session.SetString(PendingPayPalSessionKey, JsonSerializer.Serialize(pending));
            return Ok(new { id = response.Id, usdAmount = totalUsd });
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Lỗi tạo đơn PayPal cho người dùng {UserId}.", userManager.GetUserId(User));
            return StatusCode(StatusCodes.Status502BadGateway, new
            {
                message = "Không thể khởi tạo giao dịch PayPal lúc này. Vui lòng thử lại."
            });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CapturePayPalOrder(string orderId, [FromBody] CheckoutViewModel? fallbackModel)
    {
        if (string.IsNullOrWhiteSpace(orderId))
        {
            return BadRequest(new { message = "Thiếu mã đơn PayPal để xác nhận thanh toán." });
        }

        var sync = await cartService.SyncAndGetItemsAsync(HttpContext.RequestAborted);
        if (sync.Items.Count == 0)
        {
            return BadRequest(new { message = "Giỏ hàng đang trống hoặc đã được thanh toán." });
        }

        var pending = ReadPendingPayPalCheckout();
        CheckoutViewModel checkout;
        decimal expectedUsd;

        if (pending is not null && string.Equals(pending.PayPalOrderId, orderId, StringComparison.Ordinal))
        {
            checkout = new CheckoutViewModel
            {
                CustomerName = pending.CustomerName,
                Phone = pending.Phone,
                Address = pending.Address,
                Note = pending.Note,
                DeliverToMyself = pending.DeliverToMyself,
                SaveNewAddress = pending.SaveNewAddress,
                NewAddressLabel = pending.NewAddressLabel ?? "Nhà riêng",
                PaymentMethod = PaymentMethod.PayPal
            };
            expectedUsd = pending.TotalUsd;
        }
        else if (fallbackModel is not null)
        {
            fallbackModel.PaymentMethod = PaymentMethod.PayPal;
            ModelState.Clear();
            if (!TryValidateModel(fallbackModel))
            {
                return BadRequest(new { message = "Thông tin giao hàng không hợp lệ." });
            }

            checkout = fallbackModel;
            expectedUsd = paypalClient.ConvertVndToUsd(sync.Items.Sum(item => item.LineTotal));
        }
        else
        {
            return BadRequest(new { message = "Phiên thanh toán PayPal đã hết hạn. Vui lòng tải lại trang thanh toán." });
        }

        var stockError = await ValidateCartStockAsync(sync.Items, HttpContext.RequestAborted);
        if (stockError is not null)
        {
            return BadRequest(new { message = stockError });
        }

        try
        {
            var capture = await paypalClient.CaptureOrderAsync(orderId, HttpContext.RequestAborted);
            if (!string.Equals(capture.Status, "COMPLETED", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new
                {
                    message = $"Giao dịch PayPal chưa hoàn tất (trạng thái: {capture.Status})."
                });
            }

            var userId = userManager.GetUserId(User)!;
            var captureId = capture.GetPrimaryCaptureId();
            var capturedUsd = capture.GetCapturedAmount() ?? expectedUsd;

            var (profileOk, profileSaved, _) = await TryUpdateProfileIfRequestedAsync(checkout);
            if (!profileOk)
            {
                logger.LogWarning("Không thể cập nhật hồ sơ sau thanh toán PayPal cho {UserId}.", userId);
            }

            var createdOrderId = await orderService.PlaceOrderAsync(
                userId,
                checkout,
                sync.Items,
                HttpContext.RequestAborted,
                new OrderPaymentInfo(
                    PaymentMethod.PayPal,
                    PaymentStatus.Paid,
                    captureId,
                    DateTime.UtcNow,
                    capturedUsd,
                    OrderStatus.Confirmed,
                    InvoiceId: pending?.InvoiceId));

            cartService.Clear();
            HttpContext.Session.Remove(PendingPayPalSessionKey);

            TempData["SuccessMessage"] = profileSaved
                ? $"Thanh toán PayPal thành công cho đơn hàng #{createdOrderId}. Hồ sơ giao hàng đã được cập nhật."
                : $"Thanh toán PayPal thành công cho đơn hàng #{createdOrderId}.";

            return Ok(new
            {
                success = true,
                orderId = createdOrderId,
                transactionId = captureId,
                redirectUrl = Url.Action(nameof(PaymentSuccess), new { id = createdOrderId })
            });
        }
        catch (OrderException exception)
        {
            logger.LogWarning(exception, "Lỗi lưu đơn sau capture PayPal {PayPalOrderId}.", orderId);
            return BadRequest(new { message = exception.Message });
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Lỗi capture PayPal {PayPalOrderId} cho {UserId}.", orderId, userManager.GetUserId(User));
            return StatusCode(StatusCodes.Status502BadGateway, new
            {
                message = "Không thể xác nhận giao dịch PayPal lúc này. Vui lòng thử lại."
            });
        }
    }

    [HttpGet]
    public async Task<IActionResult> VnPayCallback()
    {
        if (!vnPayService.Options.IsConfigured)
        {
            return RedirectToAction(nameof(PaymentFail), new { reason = "Cổng thanh toán VNPAY chưa được cấu hình." });
        }

        var response = vnPayService.PaymentExecute(Request.Query);
        if (!response.Success)
        {
            logger.LogWarning(
                "VNPAY callback thất bại: TxnRef={TxnRef}, Code={Code}, SignatureValid={SignatureValid}",
                response.TxnRef, response.VnPayResponseCode, response.SignatureValid);
            return RedirectToAction(nameof(PaymentFail), new { reason = response.Message });
        }

        var userId = userManager.GetUserId(User)!;
        var existingOrderId = await context.Orders.AsNoTracking()
            .Where(order => order.PaymentTransactionId == response.TransactionId && order.UserId == userId)
            .Select(order => order.Id)
            .FirstOrDefaultAsync(HttpContext.RequestAborted);
        if (existingOrderId > 0)
        {
            return RedirectToAction(nameof(PaymentSuccess), new { id = existingOrderId });
        }

        var pending = ReadPendingVnPayCheckout();
        if (pending is null || !string.Equals(pending.TxnRef, response.TxnRef, StringComparison.Ordinal))
        {
            return RedirectToAction(nameof(PaymentFail), new
            {
                reason = "Phiên thanh toán VNPAY đã hết hạn hoặc không khớp mã tham chiếu. Vui lòng kiểm tra lại đơn hàng."
            });
        }

        if (response.AmountVnd != pending.TotalVnd)
        {
            logger.LogWarning(
                "VNPAY callback lệch số tiền: Expected={Expected}, Actual={Actual}, TxnRef={TxnRef}",
                pending.TotalVnd, response.AmountVnd, response.TxnRef);
            return RedirectToAction(nameof(PaymentFail), new
            {
                reason = "Số tiền thanh toán từ VNPAY không khớp với giá trị đơn hàng."
            });
        }

        var sync = await cartService.SyncAndGetItemsAsync(HttpContext.RequestAborted);
        if (sync.Items.Count == 0)
        {
            return RedirectToAction(nameof(PaymentFail), new
            {
                reason = "Giỏ hàng đang trống hoặc đơn hàng đã được xử lý trước đó."
            });
        }

        var checkout = new CheckoutViewModel
        {
            CustomerName = pending.CustomerName,
            Phone = pending.Phone,
            Address = pending.Address,
            Note = pending.Note,
            DeliverToMyself = pending.DeliverToMyself,
            SaveNewAddress = pending.SaveNewAddress,
            NewAddressLabel = pending.NewAddressLabel ?? "Nhà riêng",
            PaymentMethod = PaymentMethod.VnPay
        };

        try
        {
            var (profileOk, profileSaved, _) = await TryUpdateProfileIfRequestedAsync(checkout);
            if (!profileOk)
            {
                logger.LogWarning("Không thể cập nhật hồ sơ sau thanh toán VNPAY cho {UserId}.", userId);
            }

            var createdOrderId = await orderService.PlaceOrderAsync(
                userId,
                checkout,
                sync.Items,
                HttpContext.RequestAborted,
                new OrderPaymentInfo(
                    PaymentMethod.VnPay,
                    PaymentStatus.Paid,
                    response.TransactionId,
                    DateTime.UtcNow,
                    null,
                    OrderStatus.Confirmed,
                    InvoiceId: response.TxnRef));

            cartService.Clear();
            HttpContext.Session.Remove(PendingVnPaySessionKey);

            TempData["SuccessMessage"] = profileSaved
                ? $"Thanh toán VNPAY thành công cho đơn hàng #{createdOrderId}. Hồ sơ giao hàng đã được cập nhật."
                : $"Thanh toán VNPAY thành công cho đơn hàng #{createdOrderId}.";

            return RedirectToAction(nameof(PaymentSuccess), new { id = createdOrderId });
        }
        catch (OrderException exception)
        {
            logger.LogWarning(exception, "Lỗi lưu đơn sau thanh toán VNPAY {TxnRef}.", response.TxnRef);
            return RedirectToAction(nameof(PaymentFail), new { reason = exception.Message });
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Lỗi xử lý VNPAY callback {TxnRef} cho {UserId}.", response.TxnRef, userId);
            return RedirectToAction(nameof(PaymentFail), new
            {
                reason = "Giao dịch VNPAY đã được ghi nhận nhưng hệ thống gặp lỗi khi lưu đơn. Vui lòng liên hệ hỗ trợ."
            });
        }
    }

    [HttpGet]
    public async Task<IActionResult> PaymentSuccess(int id)
    {
        var userId = userManager.GetUserId(User)!;
        var order = await context.Orders.AsNoTracking()
            .Where(item => item.Id == id && item.UserId == userId)
            .Include(item => item.OrderDetails)
            .ThenInclude(detail => detail.Book)
            .FirstOrDefaultAsync();

        return order is null ? NotFound() : View(order);
    }

    [HttpGet]
    public IActionResult PaymentFail(string? reason = null)
    {
        ViewBag.Reason = string.IsNullOrWhiteSpace(reason)
            ? "Giao dịch thanh toán trực tuyến chưa được hoàn tất hoặc đã bị hủy."
            : reason.Trim();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? returnTo = null)
    {
        var userId = userManager.GetUserId(User)!;
        try
        {
            await orderService.CancelByCustomerAsync(id, userId, HttpContext.RequestAborted);
            TempData["SuccessMessage"] = $"Đã hủy đơn hàng #{id} và hoàn trả tồn kho.";
        }
        catch (OrderException exception)
        {
            TempData["ErrorMessage"] = exception.Message;
        }

        return string.Equals(returnTo, "index", StringComparison.OrdinalIgnoreCase)
            ? RedirectToAction(nameof(Index))
            : RedirectToAction(nameof(Details), new { id });
    }

    private async Task<string?> ValidateCartStockAsync(
        IReadOnlyList<CartItem> cartItems,
        CancellationToken cancellationToken)
    {
        var requestedByBook = cartItems
            .GroupBy(item => item.BookId)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.Quantity));

        var bookIds = requestedByBook.Keys.ToList();
        var books = await context.Books.AsNoTracking()
            .Where(book => bookIds.Contains(book.Id))
            .ToDictionaryAsync(book => book.Id, cancellationToken);

        foreach (var entry in requestedByBook)
        {
            if (!books.TryGetValue(entry.Key, out var book))
            {
                return "Một hoặc nhiều sách trong giỏ không còn tồn tại.";
            }

            if (entry.Value > book.StockQuantity)
            {
                return $"Sách “{book.Title}” chỉ còn {book.StockQuantity} cuốn trong kho.";
            }
        }

        return null;
    }

    private async Task<(bool Ok, bool Saved, List<string> Errors)> TryUpdateProfileIfRequestedAsync(CheckoutViewModel model)
    {
        var userId = userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId))
        {
            return (false, false, []);
        }

        if (model.DeliverToMyself)
        {
            var saved = await addressService.SyncDefaultFromCheckoutAsync(
                userId,
                model.CustomerName,
                model.Phone,
                model.Address,
                HttpContext.RequestAborted);
            return (true, saved, []);
        }

        if (model.SaveNewAddress)
        {
            var saved = await addressService.SaveNewFromCheckoutAsync(
                userId,
                model.NewAddressLabel,
                model.CustomerName,
                model.Phone,
                model.Address,
                HttpContext.RequestAborted);
            return (true, saved, []);
        }

        return (true, false, []);
    }

    private PendingPayPalCheckout? ReadPendingPayPalCheckout()
    {
        var raw = HttpContext.Session.GetString(PendingPayPalSessionKey);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<PendingPayPalCheckout>(raw);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private PendingVnPayCheckout? ReadPendingVnPayCheckout()
    {
        var raw = HttpContext.Session.GetString(PendingVnPaySessionKey);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<PendingVnPayCheckout>(raw);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<ApplicationUser?> PopulateCheckoutViewDataAsync(IReadOnlyList<CartItem>? cartItems = null)
    {
        var items = cartItems ?? cartService.GetItems();
        var totalVnd = items.Sum(item => item.LineTotal);
        var user = await userManager.GetUserAsync(User);
        var savedAddresses = user is not null
            ? await addressService.GetAddressesAsync(user.Id, HttpContext.RequestAborted)
            : [];
        var defaultAddress = savedAddresses.FirstOrDefault(address => address.IsDefault)
            ?? savedAddresses.FirstOrDefault();

        ViewBag.CartItems = items;
        ViewBag.SavedAddresses = savedAddresses;
        ViewBag.DefaultAddress = defaultAddress;
        ViewBag.CanSaveMoreAddresses = savedAddresses.Count < IShippingAddressService.MaxAddressesPerUser;
        ViewBag.ProfileName = defaultAddress?.RecipientName ?? user?.FullName ?? string.Empty;
        ViewBag.ProfilePhone = defaultAddress?.Phone ?? user?.PhoneNumber ?? string.Empty;
        ViewBag.ProfileAddress = defaultAddress?.AddressLine ?? user?.ShippingAddress ?? string.Empty;

        ViewBag.PaypalConfigured = paypalClient.Options.IsConfigured;
        ViewBag.PaypalClientId = paypalClient.Options.ClientId;
        ViewBag.PaypalCurrency = paypalClient.Options.Currency;
        ViewBag.PaypalMode = paypalClient.Options.Mode;
        ViewBag.VndPerUsdRate = paypalClient.Options.VndPerUsdRate;
        ViewBag.PaypalUsdTotal = totalVnd > 0 ? paypalClient.ConvertVndToUsd(totalVnd) : 0m;
        ViewBag.VnPayConfigured = vnPayService.Options.IsConfigured;

        return user;
    }

    private sealed record PendingPayPalCheckout(
        string PayPalOrderId,
        string CustomerName,
        string Phone,
        string Address,
        string? Note,
        bool DeliverToMyself,
        bool SaveNewAddress,
        string? NewAddressLabel,
        decimal TotalVnd,
        decimal TotalUsd,
        string? InvoiceId = null);

    private sealed record PendingVnPayCheckout(
        string TxnRef,
        string CustomerName,
        string Phone,
        string Address,
        string? Note,
        bool DeliverToMyself,
        bool SaveNewAddress,
        string? NewAddressLabel,
        decimal TotalVnd);
}
