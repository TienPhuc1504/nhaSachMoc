using MVC_nhaSach.Models;

namespace MVC_nhaSach.Services;

public sealed record CartSyncResult(
    IReadOnlyList<CartItem> Items,
    bool Adjusted,
    IReadOnlyList<string> Notices);

public interface ICartService
{
    IReadOnlyList<CartItem> GetItems();
    int GetTotalQuantity();
    Task<CartSyncResult> SyncAndGetItemsAsync(CancellationToken cancellationToken = default);
    Task AddAsync(int bookId, int quantity, CancellationToken cancellationToken = default);
    Task UpdateQuantityAsync(int bookId, int quantity, CancellationToken cancellationToken = default);
    void Remove(int bookId);
    void Clear();
}
