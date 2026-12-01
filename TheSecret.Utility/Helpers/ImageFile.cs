namespace TheSecret.Utility.Helpers;

internal static class ImageFile
{
    internal const int MaxBytes = 5 * 1024 * 1024;

    internal static async Task<(byte[] Data, string ContentType, string Extension)> ReadAsync(IFormFile file)
    {
        if (file.Length is <= 0 or > MaxBytes) throw ApiException.Invalid("Upload an image up to 5 MB.");
        await using var input = file.OpenReadStream();
        using var bytes = new MemoryStream();
        var buffer = new byte[81920];
        int count;
        while ((count = await input.ReadAsync(buffer)) > 0)
        {
            if (bytes.Length + count > MaxBytes) throw ApiException.Invalid("Upload an image up to 5 MB.");
            await bytes.WriteAsync(buffer.AsMemory(0, count));
        }
        var data = bytes.ToArray();
        var type = DetectType(data) ?? throw ApiException.Invalid("Use a PNG, JPEG, GIF or WebP image.");
        var extension = type switch { "image/png" => ".png", "image/jpeg" => ".jpg", "image/gif" => ".gif", _ => ".webp" };
        return (data, type, extension);
    }

    internal static string? DetectType(byte[] data)
    {
        if (data.Length >= 8 && data.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return "image/png";
        if (data.Length >= 3 && data[0] == 255 && data[1] == 216 && data[2] == 255) return "image/jpeg";
        if (data.Length >= 6 && (data.AsSpan(0, 6).SequenceEqual("GIF87a"u8) || data.AsSpan(0, 6).SequenceEqual("GIF89a"u8))) return "image/gif";
        if (data.Length >= 12 && data.AsSpan(0, 4).SequenceEqual("RIFF"u8) && data.AsSpan(8, 4).SequenceEqual("WEBP"u8)) return "image/webp";
        return null;
    }
}
