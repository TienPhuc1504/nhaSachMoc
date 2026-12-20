namespace MVC_nhaSach.Services;

public sealed class VnPaymentRequestModel
{
    public string TxnRef { get; set; } = string.Empty;
    public string OrderInfo { get; set; } = string.Empty;
    public decimal AmountVnd { get; set; }
    public DateTime CreatedDateUtc { get; set; } = DateTime.UtcNow;
    public string? ReturnUrl { get; set; }
}

public sealed class VnPaymentResponseModel
{
    public bool Success { get; set; }
    public bool SignatureValid { get; set; }
    public string PaymentMethod { get; set; } = "VnPay";
    public string OrderDescription { get; set; } = string.Empty;
    public string TxnRef { get; set; } = string.Empty;
    public string TransactionId { get; set; } = string.Empty;
    public string BankCode { get; set; } = string.Empty;
    public decimal AmountVnd { get; set; }
    public string VnPayResponseCode { get; set; } = string.Empty;
    public string TransactionStatus { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}
