using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MVC_nhaSach.Extensions;

public static partial class VietnameseTextExtensions
{
    [GeneratedRegex(@"[^a-z0-9]+", RegexOptions.Compiled)]
    private static partial Regex NonAlphanumericRegex();

    public static string ReplaceD(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Replace('Đ', 'D').Replace('đ', 'd');
    }

    public static string NormalizeForSearch(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = ReplaceD(value.Trim()).Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(ch);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }

    public static string ToSlug(this string? value, int maxLength = 200)
    {
        var normalized = NormalizeForSearch(value);
        if (string.IsNullOrEmpty(normalized))
        {
            return string.Empty;
        }

        var slug = NonAlphanumericRegex().Replace(normalized, "-").Trim('-');
        if (maxLength > 0 && slug.Length > maxLength)
        {
            slug = slug[..maxLength].TrimEnd('-');
        }

        return slug;
    }
}
