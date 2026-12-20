using System.ComponentModel.DataAnnotations;

namespace MVC_nhaSach.Models.Enums;

public enum PaymentMethod
{
    [Display(Name = "Thanh toán khi nhận hàng (COD)")]
    Cod,

    [Display(Name = "PayPal")]
    PayPal,

    [Display(Name = "VNPAY")]
    VnPay
}
