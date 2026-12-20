using MVC_nhaSach.Models;

namespace MVC_nhaSach.ViewModels.Books;

public class BookDetailViewModel
{
    public required Book Book { get; set; }
    public int QuantityInCart { get; set; }
    public int AvailableToAdd => Math.Max(0, Book.StockQuantity - QuantityInCart);
    public IReadOnlyList<Book> RelatedBooks { get; set; } = [];
}
