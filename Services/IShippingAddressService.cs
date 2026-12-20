using MVC_nhaSach.Models;

namespace MVC_nhaSach.Services;

public sealed record UserAddressInput(
    string Label,
    string RecipientName,
    string Phone,
    string AddressLine,
    bool IsDefault);

public sealed record ShippingAddressResult(
    bool Succeeded,
    string? ErrorMessage = null,
    UserAddress? Address = null,
    UserAddress? PromotedDefault = null);

public interface IShippingAddressService
{
    const int MaxAddressesPerUser = 10;

    Task<IReadOnlyList<UserAddress>> GetAddressesAsync(string userId, CancellationToken cancellationToken = default);
    Task<UserAddress?> GetDefaultAddressAsync(string userId, CancellationToken cancellationToken = default);
    Task<int> CountAsync(string userId, CancellationToken cancellationToken = default);
    Task<ShippingAddressResult> CreateAsync(string userId, UserAddressInput input, CancellationToken cancellationToken = default);
    Task<ShippingAddressResult> UpdateAsync(string userId, int addressId, UserAddressInput input, CancellationToken cancellationToken = default);
    Task<ShippingAddressResult> SetDefaultAsync(string userId, int addressId, CancellationToken cancellationToken = default);
    Task<ShippingAddressResult> DeleteAsync(string userId, int addressId, CancellationToken cancellationToken = default);
    Task<bool> SyncDefaultFromCheckoutAsync(string userId, string recipientName, string phone, string addressLine, CancellationToken cancellationToken = default);
    Task<bool> SaveNewFromCheckoutAsync(string userId, string label, string recipientName, string phone, string addressLine, CancellationToken cancellationToken = default);
}
