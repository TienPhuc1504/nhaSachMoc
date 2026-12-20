namespace MVC_nhaSach.Services;

public interface IVnPayService
{
    VnPayOptions Options { get; }
    string CreatePaymentUrl(HttpContext context, VnPaymentRequestModel model);
    VnPaymentResponseModel PaymentExecute(IQueryCollection collections);
}
