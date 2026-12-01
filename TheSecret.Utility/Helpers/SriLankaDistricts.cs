namespace TheSecret.Utility.Helpers;

public static class SriLankaDistricts
{
    // Application branch prefixes, not official administrative codes.
    public static readonly IReadOnlyDictionary<string, string> Codes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Ampara"] = "AM",
        ["Anuradhapura"] = "AN",
        ["Badulla"] = "BA",
        ["Batticaloa"] = "BT",
        ["Colombo"] = "CO",
        ["Galle"] = "GA",
        ["Gampaha"] = "GM",
        ["Hambantota"] = "HA",
        ["Jaffna"] = "JA",
        ["Kalutara"] = "KL",
        ["Kandy"] = "KA",
        ["Kegalle"] = "KE",
        ["Kilinochchi"] = "KI",
        ["Kurunegala"] = "KU",
        ["Mannar"] = "MN",
        ["Matale"] = "MT",
        ["Matara"] = "MR",
        ["Monaragala"] = "MO",
        ["Mullaitivu"] = "MU",
        ["Nuwara Eliya"] = "NE",
        ["Polonnaruwa"] = "PO",
        ["Puttalam"] = "PU",
        ["Ratnapura"] = "RA",
        ["Trincomalee"] = "TR",
        ["Vavuniya"] = "VA",
    };
    public static string? Normalize(string? district) => Codes.Keys.FirstOrDefault(d =>
        d.Equals(district?.Trim(), StringComparison.OrdinalIgnoreCase));
}
