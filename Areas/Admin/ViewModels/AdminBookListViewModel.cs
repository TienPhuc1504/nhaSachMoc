using Microsoft.AspNetCore.Mvc.Rendering;
using MVC_nhaSach.Models;

namespace MVC_nhaSach.Areas.Admin.ViewModels;

public class AdminBookListViewModel
{
    public string? Query { get; set; }
    public int? CategoryId { get; set; }
    public string StockFilter { get; set; } = "all";
    public string FeaturedFilter { get; set; } = "all";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public int TotalItems { get; set; }
    public int TotalPages => TotalItems == 0 ? 0 : (int)Math.Ceiling(TotalItems / (double)PageSize);
    public IReadOnlyList<Book> Books { get; set; } = [];
    public IEnumerable<SelectListItem> Categories { get; set; } = [];
}
