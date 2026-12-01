
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using TheSecret.Models.DTOs;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;
using TheSecret.Data.Context; // Adjust to actual DbContext namespace

namespace TheSecret.Services.Implementations;

public class ProductEnhancedService : IProductEnhancedService
{
    private readonly ApplicationDbContext _db;

    public ProductEnhancedService(ApplicationDbContext db)
    {
        _db = db;
    }

    // PRODUCT MEDIA

    public async Task<List<ProductMedia>> GetMediaAsync(
        int productId, bool publicOnly, CancellationToken ct)
    {
        var query = _db.ProductMedia.AsNoTracking()
            .Where(x => x.ProductId == productId);

        if (publicOnly)
            query = query.Where(x => x.IsActive);

        return await query.OrderByDescending(x => x.IsPrimary)
            .ThenBy(x => x.SortOrder)
            .ToListAsync(ct);
    }

    public async Task<ProductMedia> AddMediaAsync(
        int productId, MediaRequest r, CancellationToken ct)
    {
        if (r.MediaType != "Image")
            throw new ArgumentException("Invalid media type.");

        if (r.IsPrimary)
        {
            var previous = await _db.ProductMedia
                .Where(x => x.ProductId == productId && x.IsPrimary)
                .ToListAsync(ct);

            foreach (var item in previous)
                item.IsPrimary = false;
        }

        await EnsureProductAsync(productId, ct);
        var entity = new ProductMedia
        {
            ProductId = productId,
            MediaType = r.MediaType,
            Url = r.Url,
            ThumbnailUrl = r.ThumbnailUrl,
            AltText = r.AltText,
            Title = r.Title,
            IsPrimary = r.IsPrimary,
            IsActive = r.IsActive,
            SortOrder = r.SortOrder
        };

        _db.ProductMedia.Add(entity);
        await _db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<bool> UpdateMediaAsync(
        int id, MediaRequest r, CancellationToken ct)
    {
        var entity = await _db.ProductMedia.FindAsync(
            new object[] { id }, ct);
        if (entity == null) return false;
        if (r.MediaType != "Image")
            throw new ArgumentException("Invalid media type.");

        if (r.IsPrimary)
        {
            var others = await _db.ProductMedia
                .Where(x => x.ProductId == entity.ProductId
                    && x.Id != id && x.IsPrimary)
                .ToListAsync(ct);

            foreach (var item in others)
                item.IsPrimary = false;
        }

        entity.MediaType = r.MediaType;
        entity.Url = r.Url;
        entity.ThumbnailUrl = r.ThumbnailUrl;
        entity.AltText = r.AltText;
        entity.Title = r.Title;
        entity.IsPrimary = r.IsPrimary;
        entity.IsActive = r.IsActive;
        entity.SortOrder = r.SortOrder;

        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteMediaAsync(
        int id, CancellationToken ct)
    {
        var entity = await _db.ProductMedia.FindAsync(
            new object[] { id }, ct);
        if (entity == null) return false;

        _db.ProductMedia.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    // PRODUCT VIDEOS

    public async Task<List<ProductVideo>> GetVideosAsync(
        int productId, bool publicOnly, CancellationToken ct)
    {
        var query = _db.ProductVideos.AsNoTracking()
            .Where(x => x.ProductId == productId);

        if (publicOnly)
            query = query.Where(x => x.IsActive);

        return await query.OrderBy(x => x.SortOrder)
            .ToListAsync(ct);
    }

    public async Task<ProductVideo> AddVideoAsync(
        int productId, VideoRequest r, CancellationToken ct)
    {
        await EnsureProductAsync(productId, ct);
        ValidateVideo(r);
        var entity = new ProductVideo
        {
            ProductId = productId,
            Title = r.Title,
            Description = r.Description,
            VideoUrl = r.VideoUrl,
            ThumbnailUrl = r.ThumbnailUrl,
            VideoType = r.VideoType,
            DurationSeconds = r.DurationSeconds,
            SortOrder = r.SortOrder,
            IsActive = r.IsActive
        };

        _db.ProductVideos.Add(entity);
        await _db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<bool> UpdateVideoAsync(
        int id, VideoRequest r, CancellationToken ct)
    {
        var entity = await _db.ProductVideos.FindAsync(
            new object[] { id }, ct);
        if (entity == null) return false;

        entity.Title = r.Title;
        entity.Description = r.Description;
        ValidateVideo(r);
        entity.VideoUrl = r.VideoUrl;
        entity.ThumbnailUrl = r.ThumbnailUrl;
        entity.VideoType = r.VideoType;
        entity.DurationSeconds = r.DurationSeconds;
        entity.SortOrder = r.SortOrder;
        entity.IsActive = r.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteVideoAsync(
        int id, CancellationToken ct)
    {
        var entity = await _db.ProductVideos.FindAsync(
            new object[] { id }, ct);
        if (entity == null) return false;

        _db.ProductVideos.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    // A+ CONTENT SECTIONS

    public async Task<List<ProductContentSection>> GetSectionsAsync(
        int productId, bool publicOnly, CancellationToken ct)
    {
        var query = _db.ProductContentSections.AsNoTracking()
            .Where(x => x.ProductId == productId);

        if (publicOnly)
            query = query.Where(x => x.IsActive);

        return await query.OrderBy(x => x.SortOrder)
            .ToListAsync(ct);
    }

    private static void ValidateJson(string json)
    {
        using var doc = JsonDocument.Parse(json);

        if (doc.RootElement.ValueKind != JsonValueKind.Object)
            throw new ArgumentException(
                "ContentJson must be a JSON object.");
    }

    public async Task<ProductContentSection> AddSectionAsync(
        int productId, ContentSectionRequest r, CancellationToken ct)
    {
        ValidateJson(r.ContentJson);

        var entity = new ProductContentSection
        {
            ProductId = productId,
            SectionType = r.SectionType,
            Title = r.Title,
            Description = r.Description,
            ContentJson = r.ContentJson,
            ImageUrl = r.ImageUrl,
            SortOrder = r.SortOrder,
            IsActive = r.IsActive
        };

        _db.ProductContentSections.Add(entity);
        await _db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<bool> UpdateSectionAsync(
        int id, ContentSectionRequest r, CancellationToken ct)
    {
        ValidateJson(r.ContentJson);

        var entity = await _db.ProductContentSections.FindAsync(
            new object[] { id }, ct);
        if (entity == null) return false;

        entity.SectionType = r.SectionType;
        entity.Title = r.Title;
        entity.Description = r.Description;
        entity.ContentJson = r.ContentJson;
        entity.ImageUrl = r.ImageUrl;
        entity.SortOrder = r.SortOrder;
        entity.IsActive = r.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteSectionAsync(
        int id, CancellationToken ct)
    {
        var entity = await _db.ProductContentSections.FindAsync(
            new object[] { id }, ct);
        if (entity == null) return false;

        _db.ProductContentSections.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    // PRODUCT SPECIFICATIONS

    public Task<List<ProductSpecification>> GetSpecificationsAsync(
        int productId, CancellationToken ct)
    {
        return _db.ProductSpecifications.AsNoTracking()
            .Where(x => x.ProductId == productId)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(ct);
    }

    public async Task<ProductSpecification> AddSpecificationAsync(
        int productId, SpecificationRequest r, CancellationToken ct)
    {
        var entity = new ProductSpecification
        {
            ProductId = productId,
            Name = r.Name,
            Value = r.Value,
            SortOrder = r.SortOrder
        };

        _db.ProductSpecifications.Add(entity);
        await _db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<bool> UpdateSpecificationAsync(
        int id, SpecificationRequest r, CancellationToken ct)
    {
        var entity = await _db.ProductSpecifications.FindAsync(
            new object[] { id }, ct);
        if (entity == null) return false;

        entity.Name = r.Name;
        entity.Value = r.Value;
        entity.SortOrder = r.SortOrder;

        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteSpecificationAsync(
        int id, CancellationToken ct)
    {
        var entity = await _db.ProductSpecifications.FindAsync(
            new object[] { id }, ct);
        if (entity == null) return false;

        _db.ProductSpecifications.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return true;
    }
    private async Task EnsureProductAsync(int id, CancellationToken ct)
    {
        if (!await _db.Products.AnyAsync(x => x.Id == id, ct)) throw new KeyNotFoundException("Product not found.");
    }
    private static void ValidateVideo(VideoRequest r)
    {
        var uploaded = r.VideoType == "Uploaded" && System.Text.RegularExpressions.Regex.IsMatch(r.VideoUrl, @"^/uploads/product-videos/[a-f0-9]{32}\.(mp4|webm)$");
        if (!uploaded && (!Uri.TryCreate(r.VideoUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https"))
            throw new ArgumentException("Use an HTTPS video URL.");
        if (r.VideoType is not ("External" or "YouTube" or "Vimeo" or "Uploaded")) throw new ArgumentException("Invalid video type.");
    }}


