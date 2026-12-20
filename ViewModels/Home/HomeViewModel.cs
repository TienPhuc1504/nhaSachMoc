using MVC_nhaSach.Models;

namespace MVC_nhaSach.ViewModels.Home;

public sealed record CategorySummaryItem(int Id, string Name, int BookCount, decimal? MinPrice);

public class HomeViewModel
{
    public IReadOnlyList<Book> LatestBooks { get; set; } = [];
    public IReadOnlyList<Book> FeaturedBooks { get; set; } = [];
    public IReadOnlyList<CategorySummaryItem> CategorySummaries { get; set; } = [];
    public int TotalBooks { get; set; }
    public int TotalCategories { get; set; }
}
