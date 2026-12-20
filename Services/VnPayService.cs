using System.Globalization;
using Microsoft.Extensions.Options;

namespace MVC_nhaSach.Services;

public sealed class VnPayService(IOptions<VnPayOptions> options) : IVnPayService
{
    private readonly VnPayOptions _options = options.Value;

    public VnPayOptions Options => _options;

    public string CreatePaymentUrl(HttpContext context, VnPaymentRequestModel model)
    {
        if (!_options.IsConfigured)
        {
            throw new InvalidOperationException("Chưa cấu hình VnPay:TmnCode và VnPay:HashSecret.");
        }

        var returnUrl = !string.IsNullOrWhiteSpace(model.ReturnUrl)
            ? model.ReturnUrl
            : _options.PaymentBackReturnUrl;

        if (string.IsNullOrWhiteSpace(returnUrl))
        {
            throw new InvalidOperationException("Chưa xác định được ReturnUrl cho VNPAY.");
        }

        var vnNow = VnPayLibrary.ToVietnamTime(model.CreatedDateUtc);
        var amountInSubUnit = (long)Math.Round(model.AmountVnd * 100m, 0, MidpointRounding.AwayFromZero);

        var vnpay = new VnPayLibrary();
        vnpay.AddRequestData("vnp_Version", _options.Version);
        vnpay.AddRequestData("vnp_Command", _options.Command);
        vnpay.AddRequestData("vnp_TmnCode", _options.TmnCode);
        vnpay.AddRequestData("vnp_Amount", amountInSubUnit.ToString(CultureInfo.InvariantCulture));
        vnpay.AddRequestData("vnp_CreateDate", vnNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture));
        vnpay.AddRequestData("vnp_CurrCode", _options.CurrCode);
        vnpay.AddRequestData("vnp_IpAddr", VnPayLibrary.GetIpAddress(context));
        vnpay.AddRequestData("vnp_Locale", _options.Locale);
        vnpay.AddRequestData("vnp_OrderInfo", model.OrderInfo);
        vnpay.AddRequestData("vnp_OrderType", "other");
        vnpay.AddRequestData("vnp_ReturnUrl", returnUrl);
        vnpay.AddRequestData("vnp_TxnRef", model.TxnRef);
        vnpay.AddRequestData("vnp_ExpireDate", vnNow.AddMinutes(15).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture));

        return vnpay.CreateRequestUrl(_options.BaseUrl, _options.HashSecret);
    }

    public VnPaymentResponseModel PaymentExecute(IQueryCollection collections)
    {
        var vnpay = new VnPayLibrary();
        foreach (var (key, value) in collections)
        {
            if (!string.IsNullOrEmpty(key) && key.StartsWith("vnp_", StringComparison.OrdinalIgnoreCase))
            {
                vnpay.AddResponseData(key, value.ToString());
            }
        }

        var txnRef = vnpay.GetResponseData("vnp_TxnRef");
        var transactionNo = vnpay.GetResponseData("vnp_TransactionNo");
        var responseCode = vnpay.GetResponseData("vnp_ResponseCode");
        var transactionStatus = vnpay.GetResponseData("vnp_TransactionStatus");
        var orderInfo = vnpay.GetResponseData("vnp_OrderInfo");
        var bankCode = vnpay.GetResponseData("vnp_BankCode");
        var rawAmount = vnpay.GetResponseData("vnp_Amount");
        var secureHash = collections["vnp_SecureHash"].ToString();

        var amountVnd = long.TryParse(rawAmount, NumberStyles.Integer, CultureInfo.InvariantCulture, out var subUnits)
            ? subUnits / 100m
            : 0m;

        var signatureValid = vnpay.ValidateSignature(secureHash, _options.HashSecret);
        var isSuccess = signatureValid
            && string.Equals(responseCode, "00", StringComparison.Ordinal)
            && (string.IsNullOrEmpty(transactionStatus) || string.Equals(transactionStatus, "00", StringComparison.Ordinal));

        return new VnPaymentResponseModel
        {
            Success = isSuccess,
            SignatureValid = signatureValid,
            PaymentMethod = "VnPay",
            OrderDescription = orderInfo,
            TxnRef = txnRef,
            TransactionId = !string.IsNullOrWhiteSpace(transactionNo) && transactionNo != "0"
                ? $"VNP-{transactionNo}"
                : $"VNP-{txnRef}",
            BankCode = bankCode,
            AmountVnd = amountVnd,
            VnPayResponseCode = responseCode,
            TransactionStatus = transactionStatus,
            Message = !signatureValid
                ? "Chữ ký phản hồi từ VNPAY không hợp lệ."
                : VnPayLibrary.GetResponseMessage(responseCode)
        };
    }
}
