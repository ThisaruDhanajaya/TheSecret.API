namespace TheSecret.Models.Configuration;

public sealed class PayHereSettings
{
    public bool Enabled { get; set; }
    public bool Sandbox { get; set; } = true;
    public string MerchantId { get; set; } = "";
    public string MerchantSecret { get; set; } = "";
    public string NotifyUrl { get; set; } = "";
    public string CustomerAppUrl { get; set; } = "";
    // Set only networks enabled on your merchant account; empty means no brand badges.
    public string[] SupportedNetworks { get; set; } = [];

    public bool IsConfigured() => Enabled && !string.IsNullOrWhiteSpace(MerchantId)
        && !string.IsNullOrWhiteSpace(MerchantSecret)
        && Uri.TryCreate(NotifyUrl, UriKind.Absolute, out var notify) && notify.Scheme == "https" && !notify.IsLoopback
        && Uri.TryCreate(CustomerAppUrl, UriKind.Absolute, out var app)
        && (app.Scheme == "https" || Sandbox && app.Scheme == "http" && app.IsLoopback);
}
