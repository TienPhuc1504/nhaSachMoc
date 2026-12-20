using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MVC_nhaSach.Data;
using MVC_nhaSach.Models;

namespace MVC_nhaSach.Services;

public class CartService(IHttpContextAccessor httpContextAccessor, ApplicationDbContext context) : ICartService
{
    private const string CartKey = "ShoppingCart";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private ISession Session => httpContextAccessor.HttpContext?.Session
        ?? throw new InvalidOperationException("Session không khả dụng.");

    public IReadOnlyList<CartItem> GetItems() => ReadItems();
    public int GetTotalQuantity() => ReadItems().Sum(item => item.Quantity);

    public async Task<CartSyncResult> SyncAndGetItemsAsync(CancellationToken cancellationToken = default)
    {
        var items = ReadItems();
        if (items.Count == 0)
        {
            return new CartSyncResult(items, false, []);
        }

        var bookIds = items.Select(item => item.BookId).Distinct().ToList();
        var books = await context.Books.AsNoTracking()
            .Where(book => bookIds.Contains(book.Id))
            .ToDictionaryAsync(book => book.Id, cancellationToken);

        var updated = new List<CartItem>(items.Count);
        var notices = new List<string>();
        var changed = false;

        foreach (var item in items)
        {
            if (!books.TryGetValue(item.BookId, out var book))
            {
                changed = true;
                notices.Add($"\"{item.Title}\" không còn kinh doanh nên đã được xóa khỏi giỏ hàng.");
                continue;
            }

            if (book.StockQuantity < 1)
            {
                changed = true;
                notices.Add($"\"{book.Title}\" đã hết hàng nên đã được xóa khỏi giỏ hàng.");
                continue;
            }

            var targetQuantity = Math.Min(item.Quantity, book.StockQuantity);
            if (targetQuantity < item.Quantity)
            {
                changed = true;
                notices.Add($"Số lượng \"{book.Title}\" được điều chỉnh còn {targetQuantity} theo tồn kho hiện tại.");
            }

            if (item.UnitPrice != book.Price
                || item.StockQuantity != book.StockQuantity
                || item.Title != book.Title
                || item.Slug != book.Slug
                || item.Author != book.Author
                || item.ImagePath != book.ImagePath
                || targetQuantity != item.Quantity)
            {
                changed = true;
            }

            item.Slug = book.Slug;
            item.Title = book.Title;
            item.Author = book.Author;
            item.ImagePath = book.ImagePath;
            item.UnitPrice = book.Price;
            item.StockQuantity = book.StockQuantity;
            item.Quantity = targetQuantity;
            updated.Add(item);
        }

        if (changed)
        {
            WriteItems(updated);
        }

        return new CartSyncResult(updated, changed, notices);
    }

    public async Task AddAsync(int bookId, int quantity, CancellationToken cancellationToken = default)
    {
        if (quantity < 1)
        {
            throw new CartException("Số lượng phải ít nhất là 1.");
        }

        var book = await context.Books.AsNoTracking().FirstOrDefaultAsync(item => item.Id == bookId, cancellationToken)
            ?? throw new CartException("Sách không tồn tại.");
        if (book.StockQuantity < 1)
        {
            throw new CartException("Sách hiện đã hết hàng.");
        }

        var items = ReadItems();
        var existing = items.FirstOrDefault(item => item.BookId == bookId);
        var newQuantity = quantity + (existing?.Quantity ?? 0);
        if (newQuantity > book.StockQuantity)
        {
            throw new CartException($"Chỉ còn {book.StockQuantity} sản phẩm trong kho.");
        }

        if (existing is null)
        {
            items.Add(new CartItem
            {
                BookId = book.Id,
                Slug = book.Slug,
                Title = book.Title,
                Author = book.Author,
                ImagePath = book.ImagePath,
                UnitPrice = book.Price,
                Quantity = quantity,
                StockQuantity = book.StockQuantity
            });
        }
        else
        {
            existing.Slug = book.Slug;
            existing.Title = book.Title;
            existing.Author = book.Author;
            existing.ImagePath = book.ImagePath;
            existing.Quantity = newQuantity;
            existing.StockQuantity = book.StockQuantity;
            existing.UnitPrice = book.Price;
        }

        WriteItems(items);
    }

    public async Task UpdateQuantityAsync(int bookId, int quantity, CancellationToken cancellationToken = default)
    {
        if (quantity < 1)
        {
            throw new CartException("Số lượng phải ít nhất là 1. Hãy dùng nút xóa nếu không muốn mua sách này.");
        }

        var items = ReadItems();
        var item = items.FirstOrDefault(cartItem => cartItem.BookId == bookId)
            ?? throw new CartException("Sản phẩm không có trong giỏ hàng.");
        var book = await context.Books.AsNoTracking().FirstOrDefaultAsync(book => book.Id == bookId, cancellationToken)
            ?? throw new CartException("Sách không còn tồn tại.");
        if (quantity > book.StockQuantity)
        {
            throw new CartException($"Chỉ còn {book.StockQuantity} sản phẩm trong kho.");
        }

        item.Slug = book.Slug;
        item.Title = book.Title;
        item.Author = book.Author;
        item.ImagePath = book.ImagePath;
        item.Quantity = quantity;
        item.StockQuantity = book.StockQuantity;
        item.UnitPrice = book.Price;
        WriteItems(items);
    }

    public void Remove(int bookId)
    {
        var items = ReadItems();
        items.RemoveAll(item => item.BookId == bookId);
        WriteItems(items);
    }

    public void Clear() => Session.Remove(CartKey);

    private List<CartItem> ReadItems()
    {
        var json = Session.GetString(CartKey);
        return string.IsNullOrWhiteSpace(json)
            ? []
            : JsonSerializer.Deserialize<List<CartItem>>(json, JsonOptions) ?? [];
    }

    private void WriteItems(List<CartItem> items)
    {
        if (items.Count == 0)
        {
            Session.Remove(CartKey);
            return;
        }

        Session.SetString(CartKey, JsonSerializer.Serialize(items, JsonOptions));
    }
}
