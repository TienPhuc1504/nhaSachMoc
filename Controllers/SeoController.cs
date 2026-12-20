using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MVC_nhaSach.Data;

namespace MVC_nhaSach.Controllers;

public class SeoController(ApplicationDbContext context) : Controller
{
    [HttpGet("/robots.txt")]
    [ResponseCache(Duration = 3600)]
    public IActionResult Robots()
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var content = new StringBuilder()
            .AppendLine("User-agent: *")
            .AppendLine("Allow: /")
            .AppendLine("Disallow: /Admin/")
            .AppendLine("Disallow: /Account/")
            .AppendLine("Disallow: /Cart/")
            .AppendLine("Disallow: /Orders/")
            .AppendLine($"Sitemap: {baseUrl}/sitemap.xml")
            .ToString();

        return Content(content, "text/plain; charset=utf-8");
    }

    [HttpGet("/sitemap.xml")]
    [ResponseCache(Duration = 1800)]
    public async Task<IActionResult> Sitemap(CancellationToken cancellationToken)
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

        var urls = new List<XElement>
        {
            BuildUrl(ns, $"{baseUrl}/", DateTime.UtcNow, "daily", "1.0"),
            BuildUrl(ns, $"{baseUrl}/Books", DateTime.UtcNow, "daily", "0.9"),
            BuildUrl(ns, $"{baseUrl}/Home/About", DateTime.UtcNow, "monthly", "0.6"),
            BuildUrl(ns, $"{baseUrl}/Home/Privacy", DateTime.UtcNow, "yearly", "0.4")
        };

        var books = await context.Books.AsNoTracking()
            .Where(book => !string.IsNullOrEmpty(book.Slug))
            .OrderByDescending(book => book.CreatedDate)
            .Select(book => new { book.Slug, book.CreatedDate })
            .ToListAsync(cancellationToken);

        foreach (var book in books)
        {
            urls.Add(BuildUrl(
                ns,
                $"{baseUrl}/sach/{Uri.EscapeDataString(book.Slug)}",
                book.CreatedDate,
                "weekly",
                "0.8"));
        }

        var doc = new XDocument(
            new XDeclaration("1.0", "utf-8", "yes"),
            new XElement(ns + "urlset", urls));

        return Content(doc.ToString(), "application/xml; charset=utf-8");
    }

    private static XElement BuildUrl(XNamespace ns, string loc, DateTime lastModUtc, string changeFreq, string priority) =>
        new(ns + "url",
            new XElement(ns + "loc", loc),
            new XElement(ns + "lastmod", lastModUtc.ToString("yyyy-MM-dd")),
            new XElement(ns + "changefreq", changeFreq),
            new XElement(ns + "priority", priority));
}
