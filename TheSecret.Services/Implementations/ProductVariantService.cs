
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.ProductVariants;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public class ProductVariantService : IProductVariantService
{
    private readonly ApplicationDbContext _db;

    public ProductVariantService(ApplicationDbContext db)
    {
        _db = db;
    }

    private static string Normalize(string value)
    {
        var result = value.Trim();

        if (string.IsNullOrWhiteSpace(result))
            throw new ArgumentException(
                "Value cannot be empty.");

        return result;
    }

    private static ProductOptionResponseDto MapOption(
        ProductOption option)
    {
        return new ProductOptionResponseDto
        {
            Id = option.Id,
            ProductId = option.ProductId,
            Name = option.Name,
            IsRequired = option.IsRequired,
            DisplayOrder = option.DisplayOrder,
            Values = option.Values
                .OrderBy(x => x.DisplayOrder)
                .Select(x => new ProductOptionValueResponseDto
                {
                    Id = x.Id,
                    Value = x.Value,
                    ColorHex = x.ColorHex,
                    ImageUrl = x.ImageUrl,
                    DisplayOrder = x.DisplayOrder
                }).ToList()
        };
    }

    private static ProductOptionValueResponseDto MapValue(
        ProductOptionValue value)
    {
        return new ProductOptionValueResponseDto
        {
            Id = value.Id,
            Value = value.Value,
            ColorHex = value.ColorHex,
            ImageUrl = value.ImageUrl,
            DisplayOrder = value.DisplayOrder
        };
    }

    private static ProductVariantResponseDto MapVariant(
        ProductVariant variant)
    {
        return new ProductVariantResponseDto
        {
            Id = variant.Id,
            ProductId = variant.ProductId,
            SKU = variant.SKU,
            Price = variant.Price,
            CompareAtPrice = variant.CompareAtPrice,
            StockQuantity = variant.StockQuantity,
            IsActive = variant.IsActive,

            Options = variant.Values.Select(x =>
                new ProductVariantOptionResponseDto
                {
                    OptionId = x.OptionValue.ProductOptionId,
                    OptionName = x.OptionValue.ProductOption.Name,
                    ValueId = x.ProductOptionValueId,
                    Value = x.OptionValue.Value,
                    ColorHex = x.OptionValue.ColorHex
                }).OrderBy(x => x.OptionId).ToList(),

            Images = variant.Images
                .OrderByDescending(x => x.IsPrimary)
                .ThenBy(x => x.DisplayOrder)
                .Select(x => new ProductVariantImageResponseDto
                {
                    Id = x.Id,
                    ImageUrl = x.ImageUrl,
                    IsPrimary = x.IsPrimary,
                    DisplayOrder = x.DisplayOrder
                }).ToList()
        };
    }

    private async Task EnsureProductAsync(int productId)
    {
        bool exists = await _db.Set<Product>()
            .AnyAsync(x => x.Id == productId);

        if (!exists)
            throw new KeyNotFoundException(
                "Product not found.");
    }

    private async Task<ProductOption> FindOptionAsync(int id)
    {
        return await _db.ProductOptions
            .Include(x => x.Values)
            .FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new KeyNotFoundException(
                "Product option not found.");
    }

    private async Task<ProductVariant> FindVariantAsync(int id)
    {
        return await _db.ProductVariants
            .Include(x => x.Values)
                .ThenInclude(x => x.OptionValue)
                    .ThenInclude(x => x.ProductOption)
            .Include(x => x.Images)
            .FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new KeyNotFoundException(
                "Product variant not found.");
    }

    // ---------- OPTIONS ----------

    public async Task<List<ProductOptionResponseDto>>
        GetOptionsAsync(int productId)
    {
        return await _db.ProductOptions
            .AsNoTracking()
            .Include(x => x.Values)
            .Where(x => x.ProductId == productId)
            .OrderBy(x => x.DisplayOrder)
            .Select(x => new ProductOptionResponseDto
            {
                Id = x.Id,
                ProductId = x.ProductId,
                Name = x.Name,
                IsRequired = x.IsRequired,
                DisplayOrder = x.DisplayOrder,
                Values = x.Values
                    .OrderBy(v => v.DisplayOrder)
                    .Select(v => new ProductOptionValueResponseDto
                    {
                        Id = v.Id,
                        Value = v.Value,
                        ColorHex = v.ColorHex,
                        ImageUrl = v.ImageUrl,
                        DisplayOrder = v.DisplayOrder
                    }).ToList()
            }).ToListAsync();
    }

    public async Task<ProductOptionResponseDto>
        CreateOptionAsync(
            int productId,
            CreateProductOptionDto dto)
    {
        await EnsureProductAsync(productId);

        string name = Normalize(dto.Name);

        bool exists = await _db.ProductOptions
            .AnyAsync(x => x.ProductId == productId &&
                           x.Name == name);

        if (exists)
            throw new InvalidOperationException(
                "This option already exists.");

        var option = new ProductOption
        {
            ProductId = productId,
            Name = name,
            IsRequired = dto.IsRequired,
            DisplayOrder = dto.DisplayOrder
        };

        _db.ProductOptions.Add(option);
        await _db.SaveChangesAsync();

        return MapOption(option);
    }

    public async Task<ProductOptionResponseDto>
        UpdateOptionAsync(
            int optionId,
            UpdateProductOptionDto dto)
    {
        var option = await FindOptionAsync(optionId);

        string name = Normalize(dto.Name);

        bool duplicate = await _db.ProductOptions
            .AnyAsync(x =>
                x.ProductId == option.ProductId &&
                x.Name == name &&
                x.Id != optionId);

        if (duplicate)
            throw new InvalidOperationException(
                "Option name already exists.");

        option.Name = name;
        option.IsRequired = dto.IsRequired;
        option.DisplayOrder = dto.DisplayOrder;

        await _db.SaveChangesAsync();

        return MapOption(option);
    }

    public async Task DeleteOptionAsync(int optionId)
    {
        var option = await FindOptionAsync(optionId);

        var valueIds = option.Values
            .Select(x => x.Id)
            .ToList();

        bool used = await _db.ProductVariantValues
            .AnyAsync(x =>
                valueIds.Contains(x.ProductOptionValueId));

        if (used)
            throw new InvalidOperationException(
                "Option is used by existing variants.");

        _db.ProductOptions.Remove(option);
        await _db.SaveChangesAsync();
    }

    // ---------- OPTION VALUES ----------

    public async Task<ProductOptionValueResponseDto>
        AddOptionValueAsync(
            int optionId,
            CreateProductOptionValueDto dto)
    {
        await FindOptionAsync(optionId);

        string value = Normalize(dto.Value);

        bool exists = await _db.ProductOptionValues
            .AnyAsync(x =>
                x.ProductOptionId == optionId &&
                x.Value == value);

        if (exists)
            throw new InvalidOperationException(
                "Option value already exists.");

        var entity = new ProductOptionValue
        {
            ProductOptionId = optionId,
            Value = value,
            ColorHex = dto.ColorHex,
            ImageUrl = dto.ImageUrl,
            DisplayOrder = dto.DisplayOrder
        };

        _db.ProductOptionValues.Add(entity);
        await _db.SaveChangesAsync();

        return MapValue(entity);
    }

    public async Task<ProductOptionValueResponseDto>
        UpdateOptionValueAsync(
            int valueId,
            UpdateProductOptionValueDto dto)
    {
        var entity = await _db.ProductOptionValues
            .FindAsync(valueId)
            ?? throw new KeyNotFoundException(
                "Option value not found.");

        string value = Normalize(dto.Value);

        bool exists = await _db.ProductOptionValues
            .AnyAsync(x =>
                x.ProductOptionId == entity.ProductOptionId &&
                x.Value == value &&
                x.Id != valueId);

        if (exists)
            throw new InvalidOperationException(
                "Option value already exists.");

        entity.Value = value;
        entity.ColorHex = dto.ColorHex;
        entity.ImageUrl = dto.ImageUrl;
        entity.DisplayOrder = dto.DisplayOrder;

        await _db.SaveChangesAsync();

        return MapValue(entity);
    }

    public async Task DeleteOptionValueAsync(int valueId)
    {
        var entity = await _db.ProductOptionValues
            .FindAsync(valueId)
            ?? throw new KeyNotFoundException(
                "Option value not found.");

        bool used = await _db.ProductVariantValues
            .AnyAsync(x => x.ProductOptionValueId == valueId);

        if (used)
            throw new InvalidOperationException(
                "Value is used by existing variants.");

        _db.ProductOptionValues.Remove(entity);
        await _db.SaveChangesAsync();
    }

    // ---------- VARIANT VALIDATION ----------

    private async Task<string> BuildCombinationKeyAsync(
        int productId,
        List<int> selectedIds)
    {
        if (selectedIds.Count == 0 ||
            selectedIds.Count != selectedIds.Distinct().Count())
            throw new ArgumentException(
                "Select valid unique option values.");

        var options = await _db.ProductOptions.AsNoTracking().Where(x => x.ProductId == productId).ToListAsync();

        var productOptions = options
            .Where(x => x.ProductId == productId)
            .ToList();

        var values = await _db.ProductOptionValues
            .AsNoTracking()
            .Where(x => selectedIds.Contains(x.Id))
            .ToListAsync();

        if (values.Count != selectedIds.Count)
            throw new ArgumentException(
                "Some option values do not exist.");

        var groups = values
            .GroupBy(x => x.ProductOptionId)
            .ToList();

        if (groups.Any(g => g.Count() != 1))
            throw new ArgumentException(
                "Only one value per option is allowed.");

        if (values.Any(v => !productOptions.Any(
                o => o.Id == v.ProductOptionId)))
            throw new ArgumentException(
                "Option value belongs to another product.");

        var requiredIds = productOptions
            .Where(x => x.IsRequired)
            .Select(x => x.Id)
            .ToList();

        var selectedOptionIds = groups
            .Select(x => x.Key)
            .ToList();

        if (requiredIds.Except(selectedOptionIds).Any())
            throw new ArgumentException(
                "Required options are missing.");

        return string.Join(
            "-",
            selectedIds.OrderBy(x => x));
    }

    // ---------- VARIANT CRUD ----------

    public async Task<List<ProductVariantResponseDto>>
        GetVariantsAsync(
            int productId,
            bool activeOnly = false)
    {
        var query = _db.ProductVariants
            .AsNoTracking()
            .Include(x => x.Values)
                .ThenInclude(x => x.OptionValue)
                    .ThenInclude(x => x.ProductOption)
            .Include(x => x.Images)
            .Where(x => x.ProductId == productId);

        if (activeOnly)
            query = query.Where(x => x.IsActive);

        var variants = await query
            .OrderBy(x => x.Id)
            .ToListAsync();

        return variants.Select(MapVariant).ToList();
    }

    public async Task<ProductVariantResponseDto>
        CreateVariantAsync(
            int productId,
            CreateProductVariantDto dto)
    {
        await EnsureProductAsync(productId);

        string key = await BuildCombinationKeyAsync(
            productId,
            dto.OptionValueIds);

        string sku = Normalize(dto.SKU);

        if (dto.Price < 0 || dto.StockQuantity < 0 ||
            dto.CompareAtPrice < 0)
            throw new ArgumentException(
                "Price and stock cannot be negative.");

        bool exists = await _db.ProductVariants
            .AnyAsync(x =>
                x.SKU == sku ||
                (x.ProductId == productId &&
                 x.CombinationKey == key));

        if (exists)
            throw new InvalidOperationException(
                "SKU or variant combination already exists.");

        var variant = new ProductVariant
        {
            ProductId = productId,
            SKU = sku,
            CombinationKey = key,
            Price = dto.Price,
            CompareAtPrice = dto.CompareAtPrice,
            StockQuantity = dto.StockQuantity,
            IsActive = dto.IsActive,

            Values = dto.OptionValueIds
                .Select(id => new ProductVariantValue
                {
                    ProductOptionValueId = id
                }).ToList()
        };

        _db.ProductVariants.Add(variant);
        await _db.SaveChangesAsync();

        var product = await _db.Set<Product>()
            .FindAsync(productId);

        if (product != null && !product.HasVariants)
        {
            product.HasVariants = true;
            await _db.SaveChangesAsync();
        }

        await VariantCommerce.SyncStockAsync(_db, productId);
        return MapVariant(
            await FindVariantAsync(variant.Id));
    }

    public async Task<ProductVariantResponseDto>
        UpdateVariantAsync(
            int variantId,
            UpdateProductVariantDto dto)
    {
        var variant = await FindVariantAsync(variantId);

        string key = await BuildCombinationKeyAsync(
            variant.ProductId,
            dto.OptionValueIds);

        string sku = Normalize(dto.SKU);

        if (dto.Price < 0 || dto.StockQuantity < 0 ||
            dto.CompareAtPrice < 0)
            throw new ArgumentException(
                "Price and stock cannot be negative.");

        bool duplicate = await _db.ProductVariants
            .AnyAsync(x =>
                x.Id != variantId &&
                (x.SKU == sku ||
                (x.ProductId == variant.ProductId &&
                 x.CombinationKey == key)));

        if (duplicate)
            throw new InvalidOperationException(
                "Duplicate SKU or variant combination.");

        variant.SKU = sku;
        variant.CombinationKey = key;
        variant.Price = dto.Price;
        variant.CompareAtPrice = dto.CompareAtPrice;
        variant.StockQuantity = dto.StockQuantity;
        variant.IsActive = dto.IsActive;
        variant.UpdatedAt = DateTime.UtcNow;

        _db.ProductVariantValues.RemoveRange(
            variant.Values);

        variant.Values.Clear();

        foreach (int valueId in dto.OptionValueIds)
        {
            variant.Values.Add(new ProductVariantValue
            {
                ProductVariantId = variant.Id,
                ProductOptionValueId = valueId
            });
        }

        await _db.SaveChangesAsync();

        await VariantCommerce.SyncStockAsync(_db, variant.ProductId);
        return MapVariant(
            await FindVariantAsync(variantId));
    }

    public async Task DeleteVariantAsync(int variantId)
    {
        var variant = await FindVariantAsync(variantId);

        // Keep historical orders safe:
        // Deactivate instead of physically deleting.
        variant.IsActive = false;
        variant.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        await VariantCommerce.SyncStockAsync(_db, variant.ProductId);
    }

    // ---------- VARIANT IMAGES ----------

    public async Task<ProductVariantImageResponseDto>
        AddImageAsync(
            int variantId,
            AddProductVariantImageDto dto)
    {
        var variant = await FindVariantAsync(variantId);

        string url = Normalize(dto.ImageUrl);

        // Only allow local application image URLs here.
        if (!url.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase) || url.Contains("..") || url.Contains((char)92) || !new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" }.Contains(Path.GetExtension(url).ToLowerInvariant()))
            throw new ArgumentException(
                "Use an uploaded application image URL.");

        if (dto.IsPrimary)
        {
            foreach (var image in variant.Images)
                image.IsPrimary = false;
        }

        var entity = new ProductVariantImage
        {
            ProductVariantId = variantId,
            ImageUrl = url,
            IsPrimary = dto.IsPrimary ||
                        !variant.Images.Any(),
            DisplayOrder = dto.DisplayOrder
        };

        _db.ProductVariantImages.Add(entity);
        await _db.SaveChangesAsync();

        return new ProductVariantImageResponseDto
        {
            Id = entity.Id,
            ImageUrl = entity.ImageUrl,
            IsPrimary = entity.IsPrimary,
            DisplayOrder = entity.DisplayOrder
        };
    }

    public async Task DeleteImageAsync(int imageId)
    {
        var image = await _db.ProductVariantImages
            .FindAsync(imageId)
            ?? throw new KeyNotFoundException(
                "Variant image not found.");

        int variantId = image.ProductVariantId;
        bool wasPrimary = image.IsPrimary;

        _db.ProductVariantImages.Remove(image);
        await _db.SaveChangesAsync();

        if (wasPrimary)
        {
            var next = await _db.ProductVariantImages
                .Where(x => x.ProductVariantId == variantId)
                .OrderBy(x => x.DisplayOrder)
                .FirstOrDefaultAsync();

            if (next != null)
            {
                next.IsPrimary = true;
                await _db.SaveChangesAsync();
            }
        }
    }

    // ---------- ENABLE / DISABLE ----------

    public async Task SetVariantsEnabledAsync(
        int productId,
        bool enabled)
    {
        var product = await _db.Set<Product>()
            .FindAsync(productId)
            ?? throw new KeyNotFoundException(
                "Product not found.");

        if (enabled)
        {
            bool hasActiveVariants =
                await _db.ProductVariants.AnyAsync(x =>
                    x.ProductId == productId &&
                    x.IsActive);

            if (!hasActiveVariants)
                throw new InvalidOperationException(
                    "Create at least one active variant first.");
        }

        product.HasVariants = enabled;
        await _db.SaveChangesAsync();
        if (enabled) await VariantCommerce.SyncStockAsync(_db, productId);
    }
}




