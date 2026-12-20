using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace MVC_nhaSach.Services;

public sealed record MailChimpSubscribeResult(bool Success, string Message, bool AlreadySubscribed = false);

public sealed partial class MailChimpService(HttpClient httpClient, IOptions<SiteIntegrationsOptions> options)
{
    private readonly MailChimpOptions _options = options.Value.MailChimp;

    [GeneratedRegex("<.*?>", RegexOptions.Compiled)]
    private static partial Regex HtmlTagRegex();

    public MailChimpOptions Options => _options;

    public async Task<MailChimpSubscribeResult> SubscribeAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        if (!_options.IsEnabled)
        {
            return new MailChimpSubscribeResult(false, "Biểu mẫu đăng ký nhận bản tin chưa được cấu hình.");
        }

        var normalizedEmail = email.Trim();
        var endpoint = BuildPostJsonUrl(_options.FormActionUrl, normalizedEmail);

        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
        request.Headers.UserAgent.ParseAdd("MVCNhaSach/1.0");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var raw = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode || string.IsNullOrWhiteSpace(raw))
        {
            return new MailChimpSubscribeResult(false, "Không thể kết nối tới máy chủ bản tin lúc này. Vui lòng thử lại sau.");
        }

        var json = UnwrapJsonp(raw);
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var result = root.TryGetProperty("result", out var resultProp)
                ? resultProp.GetString()
                : null;
            var rawMsg = root.TryGetProperty("msg", out var msgProp)
                ? msgProp.GetString() ?? string.Empty
                : string.Empty;
            var cleanMsg = HtmlTagRegex().Replace(rawMsg, string.Empty).Trim();

            if (string.Equals(result, "success", StringComparison.OrdinalIgnoreCase))
            {
                if (cleanMsg.Contains("confirm", StringComparison.OrdinalIgnoreCase)
                    || cleanMsg.Contains("almost finished", StringComparison.OrdinalIgnoreCase))
                {
                    return new MailChimpSubscribeResult(
                        true,
                        "Gần hoàn tất! Vui lòng kiểm tra hộp thư để xác nhận đăng ký nhận bản tin Nhà sách Mộc.");
                }

                return new MailChimpSubscribeResult(
                    true,
                    "Đăng ký nhận bản tin thành công! Cảm ơn bạn đã theo dõi Nhà sách Mộc.");
            }

            if (cleanMsg.Contains("already subscribed", StringComparison.OrdinalIgnoreCase))
            {
                return new MailChimpSubscribeResult(
                    true,
                    "Email này đã đăng ký nhận bản tin Nhà sách Mộc trước đó.",
                    AlreadySubscribed: true);
            }

            if (cleanMsg.Contains("too many", StringComparison.OrdinalIgnoreCase))
            {
                return new MailChimpSubscribeResult(
                    false,
                    "Email này vừa gửi quá nhiều yêu cầu gần đây. Vui lòng thử lại sau ít phút.");
            }

            if (cleanMsg.Contains("fake", StringComparison.OrdinalIgnoreCase)
                || cleanMsg.Contains("invalid", StringComparison.OrdinalIgnoreCase)
                || cleanMsg.Contains("enter a value", StringComparison.OrdinalIgnoreCase))
            {
                return new MailChimpSubscribeResult(
                    false,
                    "Địa chỉ email chưa hợp lệ. Vui lòng kiểm tra lại.");
            }

            return new MailChimpSubscribeResult(
                false,
                string.IsNullOrWhiteSpace(cleanMsg)
                    ? "Không thể hoàn tất đăng ký nhận bản tin. Vui lòng thử lại."
                    : cleanMsg);
        }
        catch (JsonException)
        {
            return new MailChimpSubscribeResult(false, "Phản hồi từ dịch vụ bản tin không hợp lệ. Vui lòng thử lại.");
        }
    }

    private static string BuildPostJsonUrl(string formActionUrl, string email)
    {
        var baseUrl = formActionUrl.Trim().Replace("&amp;", "&", StringComparison.OrdinalIgnoreCase);
        if (baseUrl.Contains("/subscribe/post?", StringComparison.OrdinalIgnoreCase))
        {
            baseUrl = baseUrl.Replace("/subscribe/post?", "/subscribe/post-json?", StringComparison.OrdinalIgnoreCase);
        }
        else if (baseUrl.EndsWith("/subscribe/post", StringComparison.OrdinalIgnoreCase))
        {
            baseUrl = baseUrl[..^"/subscribe/post".Length] + "/subscribe/post-json";
        }

        var separator = baseUrl.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        return $"{baseUrl}{separator}EMAIL={Uri.EscapeDataString(email)}&c=mcCallback";
    }

    private static string UnwrapJsonp(string payload)
    {
        var trimmed = payload.Trim();
        var start = trimmed.IndexOf('(');
        var end = trimmed.LastIndexOf(')');
        if (start >= 0 && end > start)
        {
            return trimmed[(start + 1)..end];
        }

        return trimmed;
    }
}
