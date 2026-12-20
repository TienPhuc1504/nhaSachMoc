using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace MVC_nhaSach.Services;

public sealed class PaypalClient(HttpClient httpClient, IOptions<PaypalOptions> options)
{
    private readonly PaypalOptions _options = options.Value;

    public PaypalOptions Options => _options;

    public decimal ConvertVndToUsd(decimal vndAmount)
    {
        var rate = _options.VndPerUsdRate > 0 ? _options.VndPerUsdRate : 25000m;
        var converted = Math.Round(vndAmount / rate, 2, MidpointRounding.AwayFromZero);
        return Math.Max(0.01m, converted);
    }

    public async Task<PayPalAuthResponse> AuthenticateAsync(CancellationToken cancellationToken = default)
    {
        EnsureConfigured();

        var auth = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{_options.ClientId}:{_options.ClientSecret}"));

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_options.BaseUrl}/v1/oauth2/token");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", auth);
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials"
        });

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException(
                $"Không thể xác thực với PayPal ({(int)response.StatusCode}): {ExtractErrorMessage(body)}");
        }

        return await response.Content.ReadFromJsonAsync<PayPalAuthResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Phản hồi xác thực PayPal không hợp lệ.");
    }

    public async Task<PayPalCreateOrderResponse> CreateOrderAsync(
        decimal amountUsd,
        string currency,
        string reference,
        CancellationToken cancellationToken = default)
    {
        var auth = await AuthenticateAsync(cancellationToken);
        var formattedAmount = Math.Max(0.01m, Math.Round(amountUsd, 2, MidpointRounding.AwayFromZero))
            .ToString("0.00", CultureInfo.InvariantCulture);

        var payload = new PayPalCreateOrderRequest
        {
            Intent = "CAPTURE",
            PurchaseUnits =
            [
                new PayPalPurchaseUnit
                {
                    ReferenceId = reference,
                    Description = "Đơn hàng sách tại Nhà sách Mộc",
                    Amount = new PayPalAmount
                    {
                        CurrencyCode = string.IsNullOrWhiteSpace(currency) ? "USD" : currency.Trim().ToUpperInvariant(),
                        Value = formattedAmount
                    }
                }
            ],
            ApplicationContext = new PayPalApplicationContext
            {
                BrandName = "Nhà sách Mộc",
                ShippingPreference = "NO_SHIPPING",
                UserAction = "PAY_NOW"
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_options.BaseUrl}/v2/checkout/orders");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        request.Content = JsonContent.Create(payload);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException(
                $"Không thể tạo đơn PayPal ({(int)response.StatusCode}): {ExtractErrorMessage(body)}");
        }

        return await response.Content.ReadFromJsonAsync<PayPalCreateOrderResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Phản hồi tạo đơn PayPal không hợp lệ.");
    }

    public async Task<PayPalCaptureOrderResponse> CaptureOrderAsync(
        string orderId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(orderId))
        {
            throw new ArgumentException("Mã đơn PayPal không hợp lệ.", nameof(orderId));
        }

        var auth = await AuthenticateAsync(cancellationToken);

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{_options.BaseUrl}/v2/checkout/orders/{Uri.EscapeDataString(orderId.Trim())}/capture");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException(
                $"Không thể xác nhận thanh toán PayPal ({(int)response.StatusCode}): {ExtractErrorMessage(body)}");
        }

        return await response.Content.ReadFromJsonAsync<PayPalCaptureOrderResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Phản hồi capture PayPal không hợp lệ.");
    }

    private void EnsureConfigured()
    {
        if (!_options.IsConfigured)
        {
            throw new InvalidOperationException("Chưa cấu hình PaypalOptions:ClientId và PaypalOptions:ClientSecret.");
        }
    }

    private static string ExtractErrorMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return "Không có phản hồi chi tiết từ PayPal.";
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
            {
                return message.GetString() ?? body;
            }
            if (doc.RootElement.TryGetProperty("error_description", out var description) && description.ValueKind == JsonValueKind.String)
            {
                return description.GetString() ?? body;
            }
        }
        catch (JsonException)
        {
        }

        return body.Length > 240 ? body[..240] : body;
    }
}

public sealed class PayPalAuthResponse
{
    [JsonPropertyName("scope")]
    public string? Scope { get; set; }

    [JsonPropertyName("access_token")]
    public string AccessToken { get; set; } = string.Empty;

    [JsonPropertyName("token_type")]
    public string? TokenType { get; set; }

    [JsonPropertyName("app_id")]
    public string? AppId { get; set; }

    [JsonPropertyName("expires_in")]
    public int ExpiresIn { get; set; }
}

public sealed class PayPalCreateOrderRequest
{
    [JsonPropertyName("intent")]
    public string Intent { get; set; } = "CAPTURE";

    [JsonPropertyName("purchase_units")]
    public List<PayPalPurchaseUnit> PurchaseUnits { get; set; } = [];

    [JsonPropertyName("application_context")]
    public PayPalApplicationContext? ApplicationContext { get; set; }
}

public sealed class PayPalApplicationContext
{
    [JsonPropertyName("brand_name")]
    public string? BrandName { get; set; }

    [JsonPropertyName("shipping_preference")]
    public string? ShippingPreference { get; set; }

    [JsonPropertyName("user_action")]
    public string? UserAction { get; set; }
}

public sealed class PayPalPurchaseUnit
{
    [JsonPropertyName("reference_id")]
    public string? ReferenceId { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("amount")]
    public PayPalAmount Amount { get; set; } = new();

    [JsonPropertyName("payments")]
    public PayPalPayments? Payments { get; set; }
}

public sealed class PayPalAmount
{
    [JsonPropertyName("currency_code")]
    public string CurrencyCode { get; set; } = "USD";

    [JsonPropertyName("value")]
    public string Value { get; set; } = "0.00";
}

public sealed class PayPalCreateOrderResponse
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;
}

public sealed class PayPalCaptureOrderResponse
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("purchase_units")]
    public List<PayPalPurchaseUnit>? PurchaseUnits { get; set; }

    public string GetPrimaryCaptureId() =>
        PurchaseUnits?
            .SelectMany(unit => unit.Payments?.Captures ?? [])
            .Select(capture => capture.Id)
            .FirstOrDefault(id => !string.IsNullOrWhiteSpace(id))
        ?? Id;

    public decimal? GetCapturedAmount()
    {
        var rawValue = PurchaseUnits?
            .SelectMany(unit => unit.Payments?.Captures ?? [])
            .Select(capture => capture.Amount?.Value)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

        return decimal.TryParse(rawValue, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;
    }
}

public sealed class PayPalPayments
{
    [JsonPropertyName("captures")]
    public List<PayPalCapture>? Captures { get; set; }
}

public sealed class PayPalCapture
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("amount")]
    public PayPalAmount? Amount { get; set; }
}
