using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MVC_nhaSach.Areas.Admin.ViewModels;
using MVC_nhaSach.Data;
using MVC_nhaSach.Extensions;
using MVC_nhaSach.Models;
using MVC_nhaSach.Services;

namespace MVC_nhaSach.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = IdentitySeeder.AdminRole)]
public class BooksController(ApplicationDbContext context, IImageService imageService) : Controller
{
    private const string AccentInsensitiveSearchCollation = "Latin1_General_100_CI_AI";

    public async Task<IActionResult> Index(AdminBookListViewModel model)
    {
        model.Page = Math.Max(1, model.Page);
        model.PageSize = model.PageSize > 0 ? model.PageSize : 10;

        var query = context.Books.AsNoTracking()
            .Include(book => book.Category)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(model.Query))
        {
            var value = VietnameseTextExtensions.ReplaceD(model.Query.Trim());
            query = query.Where(book =>
                EF.Functions.Collate(book.Title.Replace("Đ", "D").Replace("đ", "d"), AccentInsensitiveSearchCollation).Contains(value)
                || EF.Functions.Collate(book.Author.Replace("Đ", "D").Replace("đ", "d"), AccentInsensitiveSearchCollation).Contains(value));
        }

        if (model.CategoryId.HasValue)
        {
            query = query.Where(book => book.CategoryId == model.CategoryId.Value);
        }

        query = model.StockFilter switch
        {
            "in_stock" => query.Where(book => book.StockQuantity > 0),
            "out_of_stock" => query.Where(book => book.StockQuantity <= 0),
            _ => query
        };

        query = model.FeaturedFilter switch
        {
            "featured" => query.Where(book => book.IsFeatured),
            "standard" => query.Where(book => !book.IsFeatured),
            _ => query
        };

        model.TotalItems = await query.CountAsync();
        if (model.TotalPages > 0 && model.Page > model.TotalPages)
        {
            model.Page = model.TotalPages;
        }

        model.Books = await query
            .OrderByDescending(book => book.CreatedDate)
            .Skip((model.Page - 1) * model.PageSize)
            .Take(model.PageSize)
            .ToListAsync();

        model.Categories = await context.Categories.AsNoTracking()
            .OrderBy(category => category.Name)
            .Select(category => new SelectListItem(category.Name, category.Id.ToString()))
            .ToListAsync();

        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        var book = await context.Books.AsNoTracking()
            .Include(item => item.Category)
            .FirstOrDefaultAsync(item => item.Id == id);
        return book is null ? NotFound() : View(book);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new BookFormViewModel();
        await PopulateCategoriesAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(ImageService.MaxFileSize + 100_000)]
    public async Task<IActionResult> Create(BookFormViewModel model, CancellationToken cancellationToken)
    {
        await ValidateCategoryAsync(model.CategoryId);
        if (!ModelState.IsValid)
        {
            await PopulateCategoriesAsync(model);
            return View(model);
        }

        string? imagePath = null;
        try
        {
            if (model.ImageFile is not null)
            {
                imagePath = await imageService.SaveBookImageAsync(model.ImageFile, cancellationToken);
            }

            var trimmedTitle = model.Title.Trim();
            var slug = await GenerateUniqueSlugAsync(model.Slug, trimmedTitle, excludeBookId: null, cancellationToken);

            var book = new Book
            {
                Title = trimmedTitle,
                Slug = slug,
                Author = model.Author.Trim(),
                Price = model.Price,
                StockQuantity = model.StockQuantity,
                Description = model.Description,
                ImagePath = imagePath,
                IsFeatured = model.IsFeatured,
                CategoryId = model.CategoryId,
                CreatedDate = DateTime.UtcNow
            };
            context.Books.Add(book);
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError(nameof(model.ImageFile), exception.Message);
            await PopulateCategoriesAsync(model);
            return View(model);
        }
        catch
        {
            imageService.DeleteBookImage(imagePath);
            throw;
        }

        TempData["SuccessMessage"] = "Thêm sách thành công.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var book = await context.Books.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id);
        if (book is null)
        {
            return NotFound();
        }

        var model = new BookFormViewModel
        {
            Id = book.Id,
            Title = book.Title,
            Slug = book.Slug,
            Author = book.Author,
            Price = book.Price,
            StockQuantity = book.StockQuantity,
            Description = book.Description,
            IsFeatured = book.IsFeatured,
            CategoryId = book.CategoryId,
            CurrentImagePath = book.ImagePath
        };
        await PopulateCategoriesAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(ImageService.MaxFileSize + 100_000)]
    public async Task<IActionResult> Edit(int id, BookFormViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var book = await context.Books.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (book is null)
        {
            return NotFound();
        }

        model.CurrentImagePath = book.ImagePath;
        await ValidateCategoryAsync(model.CategoryId);
        if (!ModelState.IsValid)
        {
            await PopulateCategoriesAsync(model);
            return View(model);
        }

        string? newImagePath = null;
        try
        {
            if (model.ImageFile is not null)
            {
                newImagePath = await imageService.SaveBookImageAsync(model.ImageFile, cancellationToken);
            }

            var oldImagePath = book.ImagePath;
            var trimmedTitle = model.Title.Trim();
            book.Title = trimmedTitle;
            book.Slug = await GenerateUniqueSlugAsync(model.Slug, trimmedTitle, excludeBookId: book.Id, cancellationToken);
            book.Author = model.Author.Trim();
            book.Price = model.Price;
            book.StockQuantity = model.StockQuantity;
            book.Description = model.Description;
            book.IsFeatured = model.IsFeatured;
            book.CategoryId = model.CategoryId;
            if (newImagePath is not null)
            {
                book.ImagePath = newImagePath;
            }
            else if (model.RemoveCoverImage)
            {
                book.ImagePath = null;
            }

            await context.SaveChangesAsync(cancellationToken);
            if (newImagePath is not null || model.RemoveCoverImage)
            {
                imageService.DeleteBookImage(oldImagePath);
            }
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError(nameof(model.ImageFile), exception.Message);
            await PopulateCategoriesAsync(model);
            return View(model);
        }
        catch
        {
            imageService.DeleteBookImage(newImagePath);
            throw;
        }

        TempData["SuccessMessage"] = "Cập nhật sách thành công.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var book = await context.Books.AsNoTracking()
            .Include(item => item.Category)
            .Include(item => item.OrderDetails)
            .FirstOrDefaultAsync(item => item.Id == id);
        return book is null ? NotFound() : View(book);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var book = await context.Books
            .Include(item => item.OrderDetails)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (book is null)
        {
            return NotFound();
        }

        if (book.OrderDetails.Count > 0)
        {
            TempData["ErrorMessage"] = "Không thể xóa sách đã xuất hiện trong đơn hàng.";
            return RedirectToAction(nameof(Index));
        }

        var imagePath = book.ImagePath;
        context.Books.Remove(book);
        await context.SaveChangesAsync();
        imageService.DeleteBookImage(imagePath);
        TempData["SuccessMessage"] = "Xóa sách thành công.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateCategoriesAsync(BookFormViewModel model)
    {
        model.Categories = await context.Categories.AsNoTracking()
            .OrderBy(category => category.Name)
            .Select(category => new SelectListItem(category.Name, category.Id.ToString()))
            .ToListAsync();
    }

    private async Task ValidateCategoryAsync(int categoryId)
    {
        if (categoryId > 0 && !await context.Categories.AnyAsync(category => category.Id == categoryId))
        {
            ModelState.AddModelError(nameof(BookFormViewModel.CategoryId), "Danh mục không tồn tại.");
        }
    }

    private async Task<string> GenerateUniqueSlugAsync(
        string? rawSlug,
        string fallbackTitle,
        int? excludeBookId,
        CancellationToken cancellationToken)
    {
        var baseSlug = (!string.IsNullOrWhiteSpace(rawSlug) ? rawSlug : fallbackTitle).ToSlug();
        if (string.IsNullOrEmpty(baseSlug))
        {
            baseSlug = $"sach-{DateTime.UtcNow:yyyyMMddHHmmss}";
        }

        var candidate = baseSlug;
        var suffix = 2;
        while (await context.Books.AsNoTracking().AnyAsync(
            item => item.Slug == candidate && (!excludeBookId.HasValue || item.Id != excludeBookId.Value),
            cancellationToken))
        {
            candidate = $"{baseSlug}-{suffix++}";
        }

        return candidate;
    }
}
