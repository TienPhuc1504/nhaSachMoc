using System.ComponentModel.DataAnnotations;
using MVC_nhaSach.Models;
using MVC_nhaSach.Services;

namespace MVC_nhaSach.ViewModels.Account;

public class AddressBookViewModel
{
    public IReadOnlyList<UserAddress> Addresses { get; set; } = [];
    public int MaxAddresses { get; set; } = IShippingAddressService.MaxAddressesPerUser;
    public UserAddressFormViewModel Form { get; set; } = new();
    public bool OpenModal { get; set; }
    public string Email { get; set; } = string.Empty;
    public bool CanAddMore => Addresses.Count < MaxAddresses;
}

public class UserAddressFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn hoặc nhập nhãn địa chỉ.")]
    [StringLength(30, ErrorMessage = "Nhãn địa chỉ không được vượt quá 30 ký tự.")]
    [Display(Name = "Nhãn địa chỉ")]
    public string Label { get; set; } = "Nhà riêng";

    [Required(ErrorMessage = "Vui lòng nhập tên người nhận.")]
    [StringLength(100, ErrorMessage = "Tên người nhận không được vượt quá 100 ký tự.")]
    [Display(Name = "Họ tên người nhận")]
    public string RecipientName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
    [StringLength(20, MinimumLength = 8, ErrorMessage = "Số điện thoại phải có từ 8 đến 20 ký tự.")]
    [Phone(ErrorMessage = "Số điện thoại không hợp lệ.")]
    [Display(Name = "Số điện thoại")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập địa chỉ chi tiết.")]
    [StringLength(300, ErrorMessage = "Địa chỉ không được vượt quá 300 ký tự.")]
    [Display(Name = "Địa chỉ giao hàng")]
    public string AddressLine { get; set; } = string.Empty;

    [Display(Name = "Đặt làm địa chỉ mặc định")]
    public bool IsDefault { get; set; }
}
