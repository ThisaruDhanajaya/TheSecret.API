namespace TheSecret.API.Storage;

public sealed class DeliveryStaffPhotoStorage(IWebHostEnvironment environment)
{
    private string DirectoryPath => Path.Combine(environment.ContentRootPath, "App_Data", "uploads", "delivery-staff");
    public async Task<string> SaveAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length is <= 0 or > 3 * 1024 * 1024) throw ApiException.Invalid("Choose an image up to 3 MB.");
        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        var extension = bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ? ".png"
            : bytes.Length >= 3 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255 ? ".jpg"
            : bytes.Length >= 12 && System.Text.Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF"
                && System.Text.Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP" ? ".webp" : null;
        if (extension is null) throw ApiException.Invalid("Upload a PNG, JPEG or WebP image.");
        Directory.CreateDirectory(DirectoryPath);
        var name = Guid.NewGuid().ToString("N") + extension;
        await File.WriteAllBytesAsync(Path.Combine(DirectoryPath, name), bytes, ct);
        return name;
    }
    public string PathFor(string name) => Path.Combine(DirectoryPath, Path.GetFileName(name));
    public void Delete(string? name)
    {
        if (name is not null) File.Delete(PathFor(name));
    }
}
