using Microsoft.EntityFrameworkCore;
using MVC_nhaSach.Data;
using MVC_nhaSach.Models;

namespace MVC_nhaSach.Services;

public class ShippingAddressService(ApplicationDbContext context) : IShippingAddressService
{
    public async Task<IReadOnlyList<UserAddress>> GetAddressesAsync(string userId, CancellationToken cancellationToken = default)
    {
        return await context.UserAddresses.AsNoTracking()
            .Where(address => address.UserId == userId)
            .OrderByDescending(address => address.IsDefault)
            .ThenByDescending(address => address.UpdatedAt)
            .ThenByDescending(address => address.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<UserAddress?> GetDefaultAddressAsync(string userId, CancellationToken cancellationToken = default)
    {
        return await context.UserAddresses.AsNoTracking()
            .Where(address => address.UserId == userId)
            .OrderByDescending(address => address.IsDefault)
            .ThenByDescending(address => address.UpdatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<int> CountAsync(string userId, CancellationToken cancellationToken = default) =>
        context.UserAddresses.CountAsync(address => address.UserId == userId, cancellationToken);

    public async Task<ShippingAddressResult> CreateAsync(string userId, UserAddressInput input, CancellationToken cancellationToken = default)
    {
        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            var existingCount = await context.UserAddresses
                .CountAsync(address => address.UserId == userId, cancellationToken);
            if (existingCount >= IShippingAddressService.MaxAddressesPerUser)
            {
                return new ShippingAddressResult(false, $"Mỗi tài khoản chỉ có thể lưu tối đa {IShippingAddressService.MaxAddressesPerUser} địa chỉ giao hàng.");
            }

            var shouldBeDefault = existingCount == 0 || input.IsDefault;
            if (shouldBeDefault)
            {
                await ClearExistingDefaultAsync(userId, excludeAddressId: null, cancellationToken);
            }

            var now = DateTime.UtcNow;
            var entity = new UserAddress
            {
                UserId = userId,
                Label = NormalizeLabel(input.Label),
                RecipientName = input.RecipientName.Trim(),
                Phone = input.Phone.Trim(),
                AddressLine = input.AddressLine.Trim(),
                IsDefault = shouldBeDefault,
                CreatedAt = now,
                UpdatedAt = now
            };

            context.UserAddresses.Add(entity);
            await context.SaveChangesAsync(cancellationToken);

            if (shouldBeDefault)
            {
                await SyncUserShippingAddressAsync(userId, entity.AddressLine, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return new ShippingAddressResult(true, Address: entity);
        });
    }

    public async Task<ShippingAddressResult> UpdateAsync(string userId, int addressId, UserAddressInput input, CancellationToken cancellationToken = default)
    {
        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            var entity = await context.UserAddresses
                .FirstOrDefaultAsync(address => address.Id == addressId && address.UserId == userId, cancellationToken);
            if (entity is null)
            {
                return new ShippingAddressResult(false, "Không tìm thấy địa chỉ giao hàng.");
            }

            var otherAddresses = await context.UserAddresses
                .Where(address => address.UserId == userId && address.Id != addressId)
                .OrderByDescending(address => address.UpdatedAt)
                .ThenByDescending(address => address.Id)
                .ToListAsync(cancellationToken);

            var wasDefault = entity.IsDefault;
            var wantDefault = otherAddresses.Count == 0 || input.IsDefault;
            UserAddress? promoted = null;

            if (wantDefault && !wasDefault)
            {
                await ClearExistingDefaultAsync(userId, excludeAddressId: addressId, cancellationToken);
            }

            entity.Label = NormalizeLabel(input.Label);
            entity.RecipientName = input.RecipientName.Trim();
            entity.Phone = input.Phone.Trim();
            entity.AddressLine = input.AddressLine.Trim();
            entity.IsDefault = wantDefault;
            entity.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync(cancellationToken);

            if (wasDefault && !wantDefault && otherAddresses.Count > 0)
            {
                promoted = otherAddresses[0];
                promoted.IsDefault = true;
                await context.SaveChangesAsync(cancellationToken);
                await SyncUserShippingAddressAsync(userId, promoted.AddressLine, cancellationToken);
            }
            else if (wantDefault)
            {
                await SyncUserShippingAddressAsync(userId, entity.AddressLine, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return new ShippingAddressResult(true, Address: entity, PromotedDefault: promoted);
        });
    }

    public async Task<ShippingAddressResult> SetDefaultAsync(string userId, int addressId, CancellationToken cancellationToken = default)
    {
        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            var entity = await context.UserAddresses
                .FirstOrDefaultAsync(address => address.Id == addressId && address.UserId == userId, cancellationToken);
            if (entity is null)
            {
                return new ShippingAddressResult(false, "Không tìm thấy địa chỉ giao hàng.");
            }

            if (!entity.IsDefault)
            {
                await ClearExistingDefaultAsync(userId, excludeAddressId: addressId, cancellationToken);
                entity.IsDefault = true;
                entity.UpdatedAt = DateTime.UtcNow;
                await context.SaveChangesAsync(cancellationToken);
            }

            await SyncUserShippingAddressAsync(userId, entity.AddressLine, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new ShippingAddressResult(true, Address: entity);
        });
    }

    public async Task<ShippingAddressResult> DeleteAsync(string userId, int addressId, CancellationToken cancellationToken = default)
    {
        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            var entity = await context.UserAddresses
                .FirstOrDefaultAsync(address => address.Id == addressId && address.UserId == userId, cancellationToken);
            if (entity is null)
            {
                return new ShippingAddressResult(false, "Không tìm thấy địa chỉ giao hàng.");
            }

            var wasDefault = entity.IsDefault;
            context.UserAddresses.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);

            UserAddress? promoted = null;
            if (wasDefault)
            {
                promoted = await context.UserAddresses
                    .Where(address => address.UserId == userId)
                    .OrderByDescending(address => address.UpdatedAt)
                    .ThenByDescending(address => address.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (promoted is not null)
                {
                    promoted.IsDefault = true;
                    await context.SaveChangesAsync(cancellationToken);
                    await SyncUserShippingAddressAsync(userId, promoted.AddressLine, cancellationToken);
                }
                else
                {
                    await SyncUserShippingAddressAsync(userId, string.Empty, cancellationToken);
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return new ShippingAddressResult(true, PromotedDefault: promoted);
        });
    }

    public async Task<bool> SyncDefaultFromCheckoutAsync(
        string userId,
        string recipientName,
        string phone,
        string addressLine,
        CancellationToken cancellationToken = default)
    {
        var cleanName = recipientName.Trim();
        var cleanPhone = phone.Trim();
        var cleanAddress = addressLine.Trim();
        if (string.IsNullOrWhiteSpace(cleanAddress))
        {
            return false;
        }

        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            var defaultAddress = await context.UserAddresses
                .Where(address => address.UserId == userId)
                .OrderByDescending(address => address.IsDefault)
                .ThenByDescending(address => address.UpdatedAt)
                .FirstOrDefaultAsync(cancellationToken);

            var changed = false;
            if (defaultAddress is null)
            {
                var now = DateTime.UtcNow;
                context.UserAddresses.Add(new UserAddress
                {
                    UserId = userId,
                    Label = "Nhà riêng",
                    RecipientName = cleanName,
                    Phone = cleanPhone,
                    AddressLine = cleanAddress,
                    IsDefault = true,
                    CreatedAt = now,
                    UpdatedAt = now
                });
                changed = true;
            }
            else if (!string.Equals(defaultAddress.RecipientName, cleanName, StringComparison.Ordinal)
                     || !string.Equals(defaultAddress.Phone, cleanPhone, StringComparison.Ordinal)
                     || !string.Equals(defaultAddress.AddressLine, cleanAddress, StringComparison.Ordinal)
                     || !defaultAddress.IsDefault)
            {
                if (!defaultAddress.IsDefault)
                {
                    await ClearExistingDefaultAsync(userId, excludeAddressId: defaultAddress.Id, cancellationToken);
                    defaultAddress.IsDefault = true;
                }
                defaultAddress.RecipientName = cleanName;
                defaultAddress.Phone = cleanPhone;
                defaultAddress.AddressLine = cleanAddress;
                defaultAddress.UpdatedAt = DateTime.UtcNow;
                changed = true;
            }

            if (changed)
            {
                await context.SaveChangesAsync(cancellationToken);
            }

            var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
            if (user is not null)
            {
                var userChanged = false;
                if (string.IsNullOrWhiteSpace(user.FullName) && !string.IsNullOrWhiteSpace(cleanName))
                {
                    user.FullName = cleanName;
                    userChanged = true;
                }
                if (string.IsNullOrWhiteSpace(user.PhoneNumber) && !string.IsNullOrWhiteSpace(cleanPhone))
                {
                    user.PhoneNumber = cleanPhone;
                    userChanged = true;
                }
                if (user.ShippingAddress != cleanAddress)
                {
                    user.ShippingAddress = cleanAddress;
                    userChanged = true;
                }
                if (userChanged)
                {
                    await context.SaveChangesAsync(cancellationToken);
                    changed = true;
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return changed;
        });
    }

    public async Task<bool> SaveNewFromCheckoutAsync(
        string userId,
        string label,
        string recipientName,
        string phone,
        string addressLine,
        CancellationToken cancellationToken = default)
    {
        var cleanName = recipientName.Trim();
        var cleanPhone = phone.Trim();
        var cleanAddress = addressLine.Trim();
        if (string.IsNullOrWhiteSpace(cleanName) || string.IsNullOrWhiteSpace(cleanPhone) || string.IsNullOrWhiteSpace(cleanAddress))
        {
            return false;
        }

        var existing = await context.UserAddresses
            .Where(address => address.UserId == userId)
            .ToListAsync(cancellationToken);

        if (existing.Count >= IShippingAddressService.MaxAddressesPerUser)
        {
            return false;
        }

        var alreadyExists = existing.Any(address =>
            string.Equals(address.RecipientName, cleanName, StringComparison.OrdinalIgnoreCase)
            && string.Equals(address.Phone, cleanPhone, StringComparison.OrdinalIgnoreCase)
            && string.Equals(address.AddressLine, cleanAddress, StringComparison.OrdinalIgnoreCase));
        if (alreadyExists)
        {
            return false;
        }

        var result = await CreateAsync(
            userId,
            new UserAddressInput(
                Label: NormalizeLabel(label),
                RecipientName: cleanName,
                Phone: cleanPhone,
                AddressLine: cleanAddress,
                IsDefault: existing.Count == 0),
            cancellationToken);

        return result.Succeeded;
    }

    private async Task ClearExistingDefaultAsync(string userId, int? excludeAddressId, CancellationToken cancellationToken)
    {
        var defaults = await context.UserAddresses
            .Where(address => address.UserId == userId && address.IsDefault && (excludeAddressId == null || address.Id != excludeAddressId))
            .ToListAsync(cancellationToken);

        if (defaults.Count == 0)
        {
            return;
        }

        foreach (var item in defaults)
        {
            item.IsDefault = false;
        }
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task SyncUserShippingAddressAsync(string userId, string shippingAddress, CancellationToken cancellationToken)
    {
        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is not null && user.ShippingAddress != shippingAddress)
        {
            user.ShippingAddress = shippingAddress;
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private static string NormalizeLabel(string? label)
    {
        var clean = (label ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(clean))
        {
            return "Nhà riêng";
        }
        return clean.Length > 30 ? clean[..30] : clean;
    }
}
