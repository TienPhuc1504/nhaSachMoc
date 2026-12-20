using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MVC_nhaSach.Data;
using MVC_nhaSach.Models;
using MVC_nhaSach.ViewModels.Home;

namespace MVC_nhaSach.Controllers;

public class HomeController(ApplicationDbContext context) : Controller
{
    public async Task<IActionResult> Index()
    {
        var categorySummaries = await context.Categories.AsNoTracking()
            .OrderBy(category => category.Name)
            .Select(category => new CategorySummaryItem(
                category.Id,
                category.Name,
                category.Books.Count,
                category.Books.Select(book => (decimal?)book.Price).Min()))
            .ToListAsync();

        var model = new HomeViewModel
        {
            FeaturedBooks = await context.Books.AsNoTracking().Include(book => book.Category)
                .Where(book => book.IsFeatured).OrderByDescending(book => book.CreatedDate).Take(10).ToListAsync(),
            LatestBooks = await context.Books.AsNoTracking().Include(book => book.Category)
                .OrderByDescending(book => book.CreatedDate).Take(4).ToListAsync(),
            CategorySummaries = categorySummaries,
            TotalBooks = await context.Books.AsNoTracking().CountAsync(),
            TotalCategories = categorySummaries.Count
        };
        return View(model);
    }

    public IActionResult Privacy() => View();

    public IActionResult Credits() => View();

    public async Task<IActionResult> About()
    {
        var members = await context.TeamMembers.AsNoTracking()
            .OrderBy(member => member.SortOrder)
            .ToListAsync();
        return View(members);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
