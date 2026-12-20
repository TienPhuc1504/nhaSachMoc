namespace MVC_nhaSach.Services;

public sealed class SiteIntegrationsOptions
{
    public const string SectionName = "SiteIntegrations";

    public TawkToOptions TawkTo { get; set; } = new();
    public FacebookChatOptions FacebookChat { get; set; } = new();
    public MailChimpOptions MailChimp { get; set; } = new();
    public GoogleAnalyticsOptions GoogleAnalytics { get; set; } = new();
}

public sealed class TawkToOptions
{
    public string PropertyId { get; set; } = string.Empty;
    public string WidgetId { get; set; } = string.Empty;

    public bool IsEnabled =>
        !string.IsNullOrWhiteSpace(PropertyId) && !string.IsNullOrWhiteSpace(WidgetId);

    public string ScriptUrl => $"https://embed.tawk.to/{PropertyId.Trim()}/{WidgetId.Trim()}";
}

public sealed class FacebookChatOptions
{
    public string PageUrl { get; set; } = string.Empty;
    public string MessengerUrl { get; set; } = string.Empty;
    public string Label { get; set; } = "Chat Facebook Messenger";

    public bool IsEnabled => !string.IsNullOrWhiteSpace(ResolvedUrl);

    public string ResolvedUrl
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(MessengerUrl))
            {
                return MessengerUrl.Trim();
            }

            return PageUrl.Trim();
        }
    }
}

public sealed class MailChimpOptions
{
    public string FormActionUrl { get; set; } = string.Empty;
    public string HoneypotFieldName { get; set; } = string.Empty;

    public bool IsEnabled => !string.IsNullOrWhiteSpace(FormActionUrl);
}

public sealed class GoogleAnalyticsOptions
{
    public string TagId { get; set; } = string.Empty;
    public string MeasurementId { get; set; } = string.Empty;

    public bool IsEnabled =>
        !string.IsNullOrWhiteSpace(TagId) || !string.IsNullOrWhiteSpace(MeasurementId);

    public string ScriptId =>
        !string.IsNullOrWhiteSpace(TagId) ? TagId.Trim() : MeasurementId.Trim();

    public string ScriptUrl => ScriptId.StartsWith("GTM-", StringComparison.OrdinalIgnoreCase)
        ? $"https://www.googletagmanager.com/gtm.js?id={Uri.EscapeDataString(ScriptId)}"
        : $"https://www.googletagmanager.com/gtag/js?id={Uri.EscapeDataString(ScriptId)}";
}
