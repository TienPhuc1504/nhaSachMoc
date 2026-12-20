using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MVC_nhaSach.Data;
using MVC_nhaSach.Extensions;
using MVC_nhaSach.Services;
using MVC_nhaSach.ViewModels.Books;

namespace MVC_nhaSach.Controllers;

public class BooksController(ApplicationDbContext context, ICartService cartService) : Controller
{
    private const string AccentInsensitiveSearchCollation = "Latin1_General_100_CI_AI";

    public async Task<IActionResult> Index(BookSearchViewModel model)
    {
        model.Page = Math.Max(1, model.Page);
        model.PageSize = model.PageSize > 0 ? model.PageSize : 8;

        var validPriceRanges = BookSearchViewModel.PriceOptions
            .Select(option => option.Value)
            .Where(value => !string.IsNullOrEmpty(value))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        model.PriceRange = !string.IsNullOrWhiteSpace(model.PriceRange)
            && validPriceRanges.Contains(model.PriceRange.Trim())
            ? model.PriceRange.Trim().ToLowerInvariant()
            : null;

        var booksQuery = ApplyKeywordFilter(
            context.Books.AsNoTracking().Include(book => book.Category),
            model.Query);

        if (model.CategoryId.HasValue)
        {
            booksQuery = booksQuery.Where(book => book.CategoryId == model.CategoryId.Value);
        }

        if (!string.IsNullOrEmpty(model.PriceRange))
        {
            booksQuery = model.PriceRange switch
            {
                "under_150" => booksQuery.Where(book => book.Price < 150000),
                "150_300" => booksQuery.Where(book => book.Price >= 150000 && book.Price < 300000),
                "300_500" => booksQuery.Where(book => book.Price >= 300000 && book.Price < 500000),
                "500_700" => booksQuery.Where(book => book.Price >= 500000 && book.Price < 700000),
                "over_700" => booksQuery.Where(book => book.Price >= 700000),
                _ => booksQuery
            };
        }

        booksQuery = model.Sort switch
        {
            "price_asc" => booksQuery.OrderBy(book => book.Price).ThenBy(book => book.Title),
            "price_desc" => booksQuery.OrderByDescending(book => book.Price).ThenBy(book => book.Title),
            "title_asc" => booksQuery.OrderBy(book => book.Title),
            _ => booksQuery.OrderByDescending(book => book.CreatedDate)
        };

        model.TotalItems = await booksQuery.CountAsync();
        if (model.TotalPages > 0 && model.Page > model.TotalPages)
        {
            model.Page = model.TotalPages;
        }

        model.Books = await booksQuery.Skip((model.Page - 1) * model.PageSize).Take(model.PageSize).ToListAsync();
        model.Categories = await context.Categories.AsNoTracking().OrderBy(category => category.Name)
            .Select(category => new SelectListItem(category.Name, category.Id.ToString())).ToListAsync();
        return View(model);
    }

    [HttpGet("sach/{slug}", Name = "BookDetailsBySlug")]
    public async Task<IActionResult> DetailsBySlug(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return NotFound();
        }

        var normalizedSlug = slug.Trim().ToLowerInvariant();
        var book = await context.Books.AsNoTracking()
            .Include(item => item.Category)
            .FirstOrDefaultAsync(item => item.Slug == normalizedSlug);
        if (book is null)
        {
            return NotFound();
        }

        if (!string.Equals(slug, book.Slug, StringComparison.Ordinal))
        {
            return RedirectToRoutePermanent("BookDetailsBySlug", new { slug = book.Slug });
        }

        return await RenderBookDetailsAsync(book);
    }

    public async Task<IActionResult> Details(int id)
    {
        var book = await context.Books.AsNoTracking()
            .Include(item => item.Category)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (book is null)
        {
            return NotFound();
        }

        if (!string.IsNullOrWhiteSpace(book.Slug))
        {
            return RedirectToRoutePermanent("BookDetailsBySlug", new { slug = book.Slug });
        }

        return await RenderBookDetailsAsync(book);
    }

    private async Task<IActionResult> RenderBookDetailsAsync(Models.Book book)
    {
        var inCart = cartService.GetItems().FirstOrDefault(item => item.BookId == book.Id)?.Quantity ?? 0;
        var related = await context.Books.AsNoTracking()
            .Include(item => item.Category)
            .Where(item => item.CategoryId == book.CategoryId && item.Id != book.Id)
            .OrderByDescending(item => item.IsFeatured)
            .ThenByDescending(item => item.CreatedDate)
            .Take(4)
            .ToListAsync();

        return View("Details", new BookDetailViewModel
        {
            Book = book,
            QuantityInCart = inCart,
            RelatedBooks = related
        });
    }

    [HttpGet]
    public async Task<IActionResult> QuickView(int id)
    {
        var book = await context.Books.AsNoTracking()
            .Include(item => item.Category)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (book is null)
        {
            return NotFound();
        }

        var inCart = cartService.GetItems().FirstOrDefault(item => item.BookId == id)?.Quantity ?? 0;
        var availableToAdd = Math.Max(0, book.StockQuantity - inCart);
        var description = string.IsNullOrWhiteSpace(book.Description)
            ? "Thông tin giới thiệu chi tiết về ấn phẩm này đang được cập nhật."
            : book.Description;

        return Json(new
        {
            id = book.Id,
            title = book.Title,
            author = book.Author,
            categoryName = book.Category.Name,
            categoryId = book.CategoryId,
            priceFormatted = book.Price.ToString("N0") + " đ",
            stockQuantity = book.StockQuantity,
            quantityInCart = inCart,
            availableToAdd,
            description,
            imagePath = book.ImagePath,
            detailsUrl = !string.IsNullOrWhiteSpace(book.Slug)
                ? Url.RouteUrl("BookDetailsBySlug", new { slug = book.Slug })
                : Url.Action(nameof(Details), new { id = book.Id })
        });
    }

    [HttpGet]
    public async Task<IActionResult> Suggest(string? q)
    {
        var trimmed = q?.Trim();
        var hasQuery = !string.IsNullOrWhiteSpace(trimmed);
        var booksQuery = ApplyKeywordFilter(
            context.Books.AsNoTracking().Include(book => book.Category),
            trimmed);

        var books = await booksQuery
            .OrderByDescending(book => book.StockQuantity > 0)
            .ThenByDescending(book => book.IsFeatured)
            .ThenByDescending(book => book.CreatedDate)
            .Take(hasQuery ? 6 : 4)
            .ToListAsync();

        var items = books.Select(book => new
        {
            id = book.Id,
            title = book.Title,
            author = book.Author,
            categoryName = book.Category.Name,
            priceFormatted = book.Price.ToString("N0") + " đ",
            stockQuantity = book.StockQuantity,
            imagePath = book.ImagePath,
            detailsUrl = !string.IsNullOrWhiteSpace(book.Slug)
                ? Url.RouteUrl("BookDetailsBySlug", new { slug = book.Slug })
                : Url.Action(nameof(Details), new { id = book.Id })
        });

        return Json(new { query = trimmed ?? string.Empty, items });
    }

    private static IQueryable<Models.Book> ApplyKeywordFilter(IQueryable<Models.Book> query, string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return query;
        }

        var normalized = VietnameseTextExtensions.ReplaceD(keyword.Trim());
        return query.Where(book =>
            EF.Functions.Collate(book.Title.Replace("Đ", "D").Replace("đ", "d"), AccentInsensitiveSearchCollation).Contains(normalized)
            || EF.Functions.Collate(book.Author.Replace("Đ", "D").Replace("đ", "d"), AccentInsensitiveSearchCollation).Contains(normalized));
    }
}
