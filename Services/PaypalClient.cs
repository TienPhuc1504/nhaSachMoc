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
        PayPalOrderDetails? details = null,
        CancellationToken cancellationToken = default)
    {
        var auth = await AuthenticateAsync(cancellationToken);
        var normalizedCurrency = string.IsNullOrWhiteSpace(currency)
            ? "USD"
            : currency.Trim().ToUpperInvariant();

        List<PayPalItem>? paypalItems = null;
        PayPalAmountBreakdown? breakdown = null;
        decimal effectiveTotal = Math.Max(0.01m, Math.Round(amountUsd, 2, MidpointRounding.AwayFromZero));

        if (details?.Items is { Count: > 0 } inputItems)
        {
            paypalItems = [];
            decimal itemsSum = 0m;

            foreach (var item in inputItems)
            {
                if (item.Quantity < 1)
                {
                    continue;
                }

                var unitUsd = Math.Max(0.01m, Math.Round(item.UnitAmountUsd, 2, MidpointRounding.AwayFromZero));
                itemsSum += unitUsd * item.Quantity;

                paypalItems.Add(new PayPalItem
                {
                    Name = Truncate(string.IsNullOrWhiteSpace(item.Name) ? "Sach tai Nha sach Moc" : item.Name, 127)!,
                    Sku = Truncate(item.Sku, 127),
                    Quantity = item.Quantity.ToString(CultureInfo.InvariantCulture),
                    Category = "PHYSICAL_GOODS",
                    UnitAmount = new PayPalMoney
                    {
                        CurrencyCode = normalizedCurrency,
                        Value = unitUsd.ToString("0.00", CultureInfo.InvariantCulture)
                    }
                });
            }

            if (paypalItems.Count > 0)
            {
                effectiveTotal = Math.Max(0.01m, Math.Round(itemsSum, 2, MidpointRounding.AwayFromZero));
                breakdown = new PayPalAmountBreakdown
                {
                    ItemTotal = new PayPalMoney
                    {
                        CurrencyCode = normalizedCurrency,
                        Value = effectiveTotal.ToString("0.00", CultureInfo.InvariantCulture)
                    }
                };
            }
            else
            {
                paypalItems = null;
            }
        }

        var formattedAmount = effectiveTotal.ToString("0.00", CultureInfo.InvariantCulture);

        PayPalShipping? shipping = null;
        if (!string.IsNullOrWhiteSpace(details?.RecipientName)
            && !string.IsNullOrWhiteSpace(details?.ShippingAddress))
        {
            var rawAddress = details!.ShippingAddress!.Trim();
            var parts = rawAddress
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            string addressLine1;
            string adminArea2;
            if (parts.Length >= 2)
            {
                addressLine1 = Truncate(string.Join(", ", parts[..^1]), 300)!;
                adminArea2 = Truncate(parts[^1], 120)!;
            }
            else
            {
                addressLine1 = Truncate(rawAddress, 300)!;
                adminArea2 = "Vietnam";
            }

            shipping = new PayPalShipping
            {
                Type = "SHIPPING",
                Name = new PayPalShippingName
                {
                    FullName = Truncate(details.RecipientName, 300)!
                },
                Address = new PayPalShippingAddress
                {
                    AddressLine1 = addressLine1,
                    AdminArea2 = adminArea2,
                    CountryCode = "VN"
                }
            };
        }

        var payload = new PayPalCreateOrderRequest
        {
            Intent = "CAPTURE",
            PurchaseUnits =
            [
                new PayPalPurchaseUnit
                {
                    ReferenceId = Truncate(reference, 256),
                    InvoiceId = Truncate(details?.InvoiceId, 127),
                    CustomId = Truncate(details?.CustomId, 127),
                    Description = Truncate(
                        !string.IsNullOrWhiteSpace(details?.Description)
                            ? details.Description
                            : "Đơn hàng sách tại Nhà sách Mộc",
                        127),
                    Amount = new PayPalAmount
                    {
                        CurrencyCode = normalizedCurrency,
                        Value = formattedAmount,
                        Breakdown = breakdown
                    },
                    Items = paypalItems,
                    Shipping = shipping
                }
            ],
            ApplicationContext = new PayPalApplicationContext
            {
                BrandName = "Nhà sách Mộc",
                ShippingPreference = shipping is not null ? "SET_PROVIDED_ADDRESS" : "NO_SHIPPING",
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
            string? baseMessage = null;
            if (doc.RootElement.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
            {
                baseMessage = message.GetString();
            }
            else if (doc.RootElement.TryGetProperty("error_description", out var description) && description.ValueKind == JsonValueKind.String)
            {
                baseMessage = description.GetString();
            }

            if (doc.RootElement.TryGetProperty("details", out var details)
                && details.ValueKind == JsonValueKind.Array
                && details.GetArrayLength() > 0)
            {
                var first = details[0];
                var issue = first.TryGetProperty("issue", out var i) ? i.GetString() : null;
                var field = first.TryGetProperty("field", out var f) ? f.GetString() : null;
                var desc = first.TryGetProperty("description", out var d) ? d.GetString() : null;
                var detailText = string.Join(" | ", new[] { issue, field, desc }.Where(s => !string.IsNullOrWhiteSpace(s)));
                if (!string.IsNullOrWhiteSpace(detailText))
                {
                    return string.IsNullOrWhiteSpace(baseMessage) ? detailText : $"{baseMessage} [{detailText}]";
                }
            }

            if (!string.IsNullOrWhiteSpace(baseMessage))
            {
                return baseMessage;
            }
        }
        catch (JsonException)
        {
        }

        return body.Length > 240 ? body[..240] : body;
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}

public sealed record PayPalOrderItemInput(
    string Sku,
    string Name,
    decimal UnitAmountUsd,
    int Quantity);

public sealed record PayPalOrderDetails(
    string? Description = null,
    string? InvoiceId = null,
    string? CustomId = null,
    string? RecipientName = null,
    string? ShippingAddress = null,
    IReadOnlyList<PayPalOrderItemInput>? Items = null);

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
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ReferenceId { get; set; }

    [JsonPropertyName("invoice_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? InvoiceId { get; set; }

    [JsonPropertyName("custom_id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CustomId { get; set; }

    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; set; }

    [JsonPropertyName("amount")]
    public PayPalAmount Amount { get; set; } = new();

    [JsonPropertyName("items")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<PayPalItem>? Items { get; set; }

    [JsonPropertyName("shipping")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PayPalShipping? Shipping { get; set; }

    [JsonPropertyName("payments")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PayPalPayments? Payments { get; set; }
}

public sealed class PayPalAmount
{
    [JsonPropertyName("currency_code")]
    public string CurrencyCode { get; set; } = "USD";

    [JsonPropertyName("value")]
    public string Value { get; set; } = "0.00";

    [JsonPropertyName("breakdown")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PayPalAmountBreakdown? Breakdown { get; set; }
}

public sealed class PayPalAmountBreakdown
{
    [JsonPropertyName("item_total")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PayPalMoney? ItemTotal { get; set; }
}

public sealed class PayPalMoney
{
    [JsonPropertyName("currency_code")]
    public string CurrencyCode { get; set; } = "USD";

    [JsonPropertyName("value")]
    public string Value { get; set; } = "0.00";
}

public sealed class PayPalItem
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("sku")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Sku { get; set; }

    [JsonPropertyName("quantity")]
    public string Quantity { get; set; } = "1";

    [JsonPropertyName("category")]
    public string Category { get; set; } = "PHYSICAL_GOODS";

    [JsonPropertyName("unit_amount")]
    public PayPalMoney UnitAmount { get; set; } = new();
}

public sealed class PayPalShipping
{
    [JsonPropertyName("type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Type { get; set; }

    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PayPalShippingName? Name { get; set; }

    [JsonPropertyName("address")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PayPalShippingAddress? Address { get; set; }
}

public sealed class PayPalShippingName
{
    [JsonPropertyName("full_name")]
    public string FullName { get; set; } = string.Empty;
}

public sealed class PayPalShippingAddress
{
    [JsonPropertyName("address_line_1")]
    public string AddressLine1 { get; set; } = string.Empty;

    [JsonPropertyName("address_line_2")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AddressLine2 { get; set; }

    [JsonPropertyName("admin_area_2")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AdminArea2 { get; set; }

    [JsonPropertyName("country_code")]
    public string CountryCode { get; set; } = "VN";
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
