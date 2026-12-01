using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public class CatalogAttributeService(ApplicationDbContext db)
{
    public static bool Applies(CatalogAttribute a, Product p) => a.CategoryId == p.CategoryId
        && (!a.SubCategoryId.HasValue || a.SubCategoryId == p.SubCategoryId)
        && (!a.ProductTypeId.HasValue || a.ProductTypeId == p.ProductTypeId);

    public Task<List<CatalogAttribute>> DefinitionsAsync() => db.Set<CatalogAttribute>().AsNoTracking()
        .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Name).ToListAsync();

    public async Task<CatalogAttribute> SaveAsync(int? id, CatalogAttribute input)
    {
        input.Name = input.Name.Trim();
        var values = input.Values.Select(x => x.Trim()).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (input.Name.Length is < 1 or > 60 || values.Count is < 1 or > 100 || values.Any(x => x.Length > 100))
            throw new ArgumentException("Enter an attribute name and up to 100 choices, each up to 100 characters.");
        if (!await db.Categories.AnyAsync(x => x.Id == input.CategoryId && x.IsActive))
            throw new ArgumentException("Choose an active category.");
        if (input.SubCategoryId.HasValue && !await db.SubCategories.AnyAsync(x => x.Id == input.SubCategoryId && x.CategoryId == input.CategoryId && x.IsActive))
            throw new ArgumentException("Choose a subcategory belonging to this category.");
        if (input.ProductTypeId.HasValue && (!input.SubCategoryId.HasValue || !await db.ProductTypes.AnyAsync(x => x.Id == input.ProductTypeId && x.SubCategoryId == input.SubCategoryId && x.IsActive)))
            throw new ArgumentException("Choose a product type belonging to this subcategory.");
        if (await db.Set<CatalogAttribute>().AnyAsync(x => x.Id != id && x.CategoryId == input.CategoryId && x.SubCategoryId == input.SubCategoryId && x.ProductTypeId == input.ProductTypeId && x.Name == input.Name))
            throw new ArgumentException("This attribute already exists for this category selection.");
        var entity = id.HasValue ? await db.Set<CatalogAttribute>().FindAsync(id.Value) ?? throw new KeyNotFoundException("Attribute not found.") : new CatalogAttribute();
        entity.CategoryId = input.CategoryId; entity.SubCategoryId = input.SubCategoryId; entity.ProductTypeId = input.ProductTypeId;
        entity.Name = input.Name; entity.Values = values; entity.UseForVariants = input.UseForVariants;
        entity.IsFilterable = input.IsFilterable; entity.IsActive = input.IsActive; entity.DisplayOrder = Math.Max(0, input.DisplayOrder);
        if (!id.HasValue) db.Add(entity);
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<List<ProductAttributeValue>> ProductValuesAsync(int productId) =>
        await db.Set<ProductAttributeValue>().AsNoTracking().Where(x => x.ProductId == productId).ToListAsync();

    public async Task<List<ProductSpecification>> PublicSpecificationsAsync(int productId)
    {
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == productId && p.IsActive);
        if (product is null) return [];
        var definitions = (await DefinitionsAsync()).Where(a => a.IsActive && !a.UseForVariants && Applies(a, product)).ToDictionary(a => a.Id);
        return (await ProductValuesAsync(productId)).Where(v => definitions.TryGetValue(v.AttributeId, out var a) && a.Values.Contains(v.Value))
            .Select(v => new ProductSpecification { Id = -v.Id, ProductId = productId, Name = definitions[v.AttributeId].Name, Value = v.Value }).ToList();
    }

    public async Task SaveProductValuesAsync(int productId, List<ProductAttributeValue> input)
    {
        var product = await db.Products.FindAsync(productId) ?? throw new KeyNotFoundException("Product not found.");
        if (input.Count > 100 || input.Select(x => x.AttributeId).Distinct().Count() != input.Count)
            throw new ArgumentException("Select each attribute once.");
        var definitions = (await DefinitionsAsync()).Where(x => x.IsActive && !x.UseForVariants && Applies(x, product)).ToDictionary(x => x.Id);
        foreach (var item in input)
            if (!definitions.TryGetValue(item.AttributeId, out var attribute) || !attribute.Values.Contains(item.Value))
                throw new ArgumentException("Choose valid attribute values for this product’s category.");
        var existing = await db.Set<ProductAttributeValue>().Where(x => x.ProductId == productId).ToListAsync();
        foreach (var old in existing.Where(x => !input.Any(v => v.AttributeId == x.AttributeId)).ToList()) db.Remove(old);
        foreach (var item in input)
        {
            var row = existing.SingleOrDefault(x => x.AttributeId == item.AttributeId);
            if (row is null) db.Add(new ProductAttributeValue { ProductId = productId, AttributeId = item.AttributeId, Value = item.Value });
            else row.Value = item.Value;
        }
        await db.SaveChangesAsync();
    }

    public async Task<object> FacetsAsync()
    {
        var now = DateTime.UtcNow;
        var products = await db.Products.AsNoTracking().Where(p => p.IsActive && (!p.ExpiresAt.HasValue || p.ExpiresAt > now)).ToDictionaryAsync(p => p.Id);
        var definitions = (await DefinitionsAsync()).Where(a => a.IsActive && a.IsFilterable && !a.UseForVariants).ToList();
        var assignments = await db.Set<ProductAttributeValue>().AsNoTracking().ToListAsync();
        var facets = new List<object>();
        var subcategories = await db.SubCategories.AsNoTracking().Where(s => s.IsActive).ToListAsync();
        var subcategoryValues = subcategories.Select(s => new { value = s.Name, productIds = products.Values.Where(p => p.SubCategoryId == s.Id).Select(p => p.Id).ToArray() }).Where(v => v.productIds.Length > 0).ToArray();
        if (subcategoryValues.Length > 0) facets.Add(new { key = "classification:subcategory", name = "Subcategory", values = subcategoryValues });
        var types = await db.ProductTypes.AsNoTracking().Where(t => t.IsActive).ToListAsync();
        var typeValues = types.Select(t => new { value = t.Name, productIds = products.Values.Where(p => p.ProductTypeId == t.Id).Select(p => p.Id).ToArray() }).Where(v => v.productIds.Length > 0).ToArray();
        if (typeValues.Length > 0) facets.Add(new { key = "classification:type", name = "Product type", values = typeValues });
        foreach (var a in definitions)
        {
            var values = a.Values.Select(value => new { value, productIds = assignments.Where(v => v.AttributeId == a.Id && v.Value == value && products.TryGetValue(v.ProductId, out var p) && Applies(a, p)).Select(v => v.ProductId).Distinct().ToArray() }).Where(x => x.productIds.Length > 0).ToList();
            if (values.Count > 0) facets.Add(new { key = "attribute:" + a.Id, name = a.Name, values });
        }
        var variantValues = await db.ProductVariants.AsNoTracking().Where(v => v.IsActive)
            .SelectMany(v => v.Values.Select(value => new { v.ProductId, Name = value.OptionValue.ProductOption.Name, value.OptionValue.Value, value.OptionValue.ColorHex })).ToListAsync();
        var enabledProducts = products.Values.Where(p => p.HasVariants).Select(p => p.Id).ToHashSet();
        foreach (var group in variantValues.Where(v => enabledProducts.Contains(v.ProductId)).GroupBy(v => v.Name.Trim().ToLowerInvariant()))
            facets.Add(new { key = "option:" + group.Key, name = group.First().Name, values = group.GroupBy(v => v.Value).Select(g => new { value = g.Key, colorHex = g.First().ColorHex, productIds = g.Select(v => v.ProductId).Distinct().ToArray() }).ToArray() });
        return facets;
    }
}
