namespace TheSecret.Models.DTOs.Marketing;

internal static class BannerUrlPolicy
{
    internal static bool IsAllowed(string value, bool image, IConfiguration? configuration)
    {
        value = value.Trim();
        // Reject browser-normalized separators, encoded separators, and control characters.
        var decoded = Uri.UnescapeDataString(value);
        if (value.Any(char.IsControl) || decoded.Any(char.IsControl) || decoded.Contains('\\')
            || decoded.StartsWith("//") || decoded.Contains('%')) return false;
        if (value.StartsWith('/') && !value.StartsWith("//"))
        {
            if (!image) return true;
            if (!Uri.TryCreate(new Uri("https://banner.local"), decoded, out var local)) return false;
            var path = local.AbsolutePath;
            return path.StartsWith("/assets/images/", StringComparison.Ordinal)
                || path.StartsWith("/api/media/images/", StringComparison.Ordinal)
                || System.Text.RegularExpressions.Regex.IsMatch(path, @"^/api/products/\d+/images/\d+/content$");
        }
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo) || !uri.IsDefaultPort) return false;
        var hosts = configuration?.GetSection(image ? "Marketing:AllowedImageHosts" : "Marketing:AllowedLinkHosts").Get<string[]>() ?? [];
        return hosts.Contains(uri.IdnHost, StringComparer.OrdinalIgnoreCase);
    }
}
