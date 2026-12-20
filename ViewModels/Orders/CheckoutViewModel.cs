using System.ComponentModel.DataAnnotations;
using MVC_nhaSach.Models.Enums;

namespace MVC_nhaSach.ViewModels.Orders;

public class CheckoutViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên người nhận.")]
    [StringLength(100, ErrorMessage = "Họ tên không được vượt quá 100 ký tự.")]
    [Display(Name = "Họ tên người nhận")]
    public string CustomerName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
    [StringLength(20, MinimumLength = 8, ErrorMessage = "Số điện thoại phải có từ 8 đến 20 ký tự.")]
    [Phone(ErrorMessage = "Số điện thoại không hợp lệ.")]
    [Display(Name = "Số điện thoại")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập địa chỉ giao hàng.")]
    [StringLength(300, ErrorMessage = "Địa chỉ không được vượt quá 300 ký tự.")]
    [Display(Name = "Địa chỉ giao hàng")]
    public string Address { get; set; } = string.Empty;

    [Display(Name = "Đặt cho")]
    public bool DeliverToMyself { get; set; } = true;

    [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự.")]
    [Display(Name = "Ghi chú đơn hàng")]
    public string? Note { get; set; }

    [Display(Name = "Phương thức thanh toán")]
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cod;

    public int? SelectedAddressId { get; set; }

    [Display(Name = "Lưu địa chỉ này vào sổ địa chỉ cho lần sau")]
    public bool SaveNewAddress { get; set; }

    [StringLength(30, ErrorMessage = "Nhãn địa chỉ không được vượt quá 30 ký tự.")]
    [Display(Name = "Nhãn địa chỉ")]
    public string NewAddressLabel { get; set; } = "Nhà riêng";
}
