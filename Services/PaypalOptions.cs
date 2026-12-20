namespace MVC_nhaSach.Services;

public sealed class PaypalOptions
{
    public const string SectionName = "PaypalOptions";

    public string Mode { get; set; } = "Sandbox";
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string Currency { get; set; } = "USD";
    public decimal VndPerUsdRate { get; set; } = 25000m;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);

    public string BaseUrl => string.Equals(Mode, "Live", StringComparison.OrdinalIgnoreCase)
        ? "https://api-m.paypal.com"
        : "https://api-m.sandbox.paypal.com";
}
