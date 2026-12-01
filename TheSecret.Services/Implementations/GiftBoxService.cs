using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using TheSecret.API.DTOs.GiftBoxes;
using TheSecret.Utility.Helpers;
namespace TheSecret.Services.Implementations;
public class GiftBoxService(ApplicationDbContext db)
{
    public static readonly decimal[] Budgets = [10000, 20000, 30000, 50000, 70000];
    public Task<List<GiftBoxTemplate>> TemplatesAsync(bool admin = false) => db.GiftBoxTemplates.AsNoTracking()
        .Include(x => x.AllowedProducts).Include(x => x.DefaultItems).Where(x => admin || x.IsActive).OrderBy(x => x.Budget).ToListAsync();
    public async Task<GiftBoxTemplate> SaveTemplateAsync(int? id, CreateGiftBoxTemplateDto dto)
    {
        if (dto.BoxType is not ("Gift" or "Chocolate")) throw new ArgumentException("Choose Gift or Chocolate.");
        if (!Budgets.Contains(dto.Budget)) throw new ArgumentException("Choose a package budget of Rs. 10,000, 20,000, 30,000, 50,000 or 70,000.");
        if (dto.MinItems < 1 || dto.MaxItems < dto.MinItems || dto.MaxItems > 100 || dto.SellingPrice <= 0 || string.IsNullOrWhiteSpace(dto.Name))
            throw new ArgumentException("Invalid template name, price or item capacity.");
        var ids = dto.AllowedProductIds.Distinct().ToList();
        if (await db.Products.CountAsync(x => ids.Contains(x.Id) && x.IsActive) != ids.Count)
            throw new ArgumentException("Allowed products must exist and be active.");
        var defaults = dto.DefaultItems;
        if (defaults is null || defaults.Count > 100 || defaults.Any(x => x.Quantity < 1 || x.Quantity > 100) || defaults.Select(x => x.ProductId).Distinct().Count() != defaults.Count)
            throw new ArgumentException("Choose unique preset products with valid quantities.");
        if (!dto.AllowCustomization && defaults.Count == 0)
            throw new ArgumentException("Add preset products before turning customization off.");
        if (defaults.Count > 0)
        {
            var units = defaults.Sum(x => x.Quantity);
            if (units < dto.MinItems || units > dto.MaxItems)
                throw new ArgumentException("Preset products must fit the minimum and maximum item capacity.");
            if (ids.Count > 0 && defaults.Any(x => !ids.Contains(x.ProductId)))
                throw new ArgumentException("Preset products must be allowed in this package.");
            var defaultIds = defaults.Select(x => x.ProductId).ToList();
            var products = await db.Products.AsNoTracking().Where(x => defaultIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
            var now = DateTime.UtcNow;
            decimal total = 0;
            foreach (var item in defaults)
            {
                if (!products.TryGetValue(item.ProductId, out var product) || !product.IsActive || product.ExpiresAt <= now || product.HasVariants || product.StockQuantity < item.Quantity)
                    throw new ArgumentException("Preset products must be active, in stock and have no variant options.");
                var price = ProductPricing.UnitPrice(product, now);
                if (price < 0) throw new ArgumentException("Invalid preset product price.");
                total += price * item.Quantity;
            }
            if (total > dto.Budget) throw new ArgumentException("Preset products exceed the package budget.");
        }
        var template = id.HasValue ? await db.GiftBoxTemplates.Include(x => x.AllowedProducts).Include(x => x.DefaultItems).SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new KeyNotFoundException("Gift box template not found.") : new GiftBoxTemplate();
        template.Name = dto.Name.Trim(); template.BoxType=dto.BoxType; template.IsActive=dto.IsActive; template.Description = dto.Description; template.ImageUrl = dto.ImageUrl;
        template.Budget = dto.Budget; template.SellingPrice = dto.SellingPrice; template.MinItems = dto.MinItems; template.MaxItems = dto.MaxItems;
        template.AllowCustomization = dto.AllowCustomization;
        var defaultIdsToKeep = defaults.Select(x => x.ProductId).ToHashSet();
        var removedDefaults = template.DefaultItems.Where(x => !defaultIdsToKeep.Contains(x.ProductId)).ToList();
        db.Set<GiftBoxDefaultItem>().RemoveRange(removedDefaults);
        foreach (var item in removedDefaults) template.DefaultItems.Remove(item);
        foreach (var item in defaults)
        {
            var existing = template.DefaultItems.SingleOrDefault(x => x.ProductId == item.ProductId);
            if (existing is not null) existing.Quantity = item.Quantity;
            else template.DefaultItems.Add(new GiftBoxDefaultItem { ProductId = item.ProductId, Quantity = item.Quantity });
        }
        var removed = template.AllowedProducts.Where(x => !ids.Contains(x.ProductId)).ToList();
        db.Set<GiftBoxAllowedProduct>().RemoveRange(removed);
        foreach (var item in removed) template.AllowedProducts.Remove(item);
        foreach (var productId in ids.Except(template.AllowedProducts.Select(x => x.ProductId)).ToList())
            template.AllowedProducts.Add(new GiftBoxAllowedProduct { ProductId = productId });
        if (!id.HasValue) db.GiftBoxTemplates.Add(template);
        await db.SaveChangesAsync(); return template;
    }
    public async Task DeactivateTemplateAsync(int id)
    {
        var t = await db.GiftBoxTemplates.FindAsync(id) ?? throw new KeyNotFoundException("Template not found.");
        t.IsActive = false; await db.SaveChangesAsync();
    }
    public Task<List<CustomGiftBox>> MineAsync(string customerId) => db.CustomGiftBoxes.AsNoTracking().Include(x => x.Items)
        .Where(x => x.CustomerId == customerId).OrderByDescending(x => x.Id).Take(100).ToListAsync();
    public async Task<CustomGiftBox> SaveAsync(string customerId, int? id, SaveCustomGiftBoxDto dto)
    {
        var template = await db.GiftBoxTemplates.AsNoTracking().Include(x => x.AllowedProducts).Include(x => x.DefaultItems)
            .SingleOrDefaultAsync(x => x.Id == dto.GiftBoxTemplateId && x.IsActive) ?? throw new KeyNotFoundException("Active gift box template not found.");
        if (dto.Items is null || dto.Items.Count == 0 || dto.Items.Any(x => x.Quantity < 1 || x.Quantity > 100) || dto.Items.Select(x => x.ProductId).Distinct().Count() != dto.Items.Count)
            throw new ArgumentException("Select unique products with valid quantities.");
        if (!template.AllowCustomization && (template.DefaultItems.Count == 0 || dto.Items.Count != template.DefaultItems.Count ||
            dto.Items.Any(item => !template.DefaultItems.Any(preset => preset.ProductId == item.ProductId && preset.Quantity == item.Quantity))))
            throw new ArgumentException("This box has fixed contents. Use the products and quantities selected by the store.");
        var quantity = dto.Items.Sum(x => x.Quantity);
        if (quantity < template.MinItems || quantity > template.MaxItems) throw new ArgumentException("Selection exceeds the box item capacity.");
        var ids = dto.Items.Select(x => x.ProductId).ToList();
        if (template.AllowedProducts.Count > 0 && ids.Except(template.AllowedProducts.Select(x => x.ProductId)).Any())
            throw new ArgumentException("A selected product is not allowed in this package.");
        var products = await db.Products.AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        var items = new List<CustomGiftBoxItem>();
        var now = DateTime.UtcNow;
        foreach (var selection in dto.Items)
        {
            if (!products.TryGetValue(selection.ProductId, out var p) || !p.IsActive || p.ExpiresAt <= now || p.StockQuantity < selection.Quantity)
                throw new InvalidOperationException("A selected product is unavailable or has insufficient stock.");
            if (p.HasVariants) throw new ArgumentException("Select products without variant options for this gift box.");
            var price = ProductPricing.UnitPrice(p, now);
            if (price < 0) throw new InvalidOperationException("Invalid product price.");
            items.Add(new CustomGiftBoxItem { ProductId = p.Id, Quantity = selection.Quantity, UnitPrice = price });
        }
        var total = items.Sum(x => x.UnitPrice * x.Quantity);
        if (total > template.Budget) throw new ArgumentException("Selected products exceed the package budget.");
        var box = id.HasValue ? await db.CustomGiftBoxes.Include(x => x.Items).SingleOrDefaultAsync(x => x.Id == id && x.CustomerId == customerId)
            ?? throw new KeyNotFoundException("Gift box not found.") : new CustomGiftBox { CustomerId = customerId };
        if (box.OrderId.HasValue || box.Status is not ("Draft" or "Rejected")) throw new InvalidOperationException("Only draft or rejected gift boxes can be edited.");
        box.Status="Draft"; box.AdminNotes=null;
        db.Set<CustomGiftBoxItem>().RemoveRange(box.Items);
        box.Items = items; box.GiftBoxTemplateId = template.Id; box.Budget = template.Budget; box.SellingPrice = template.SellingPrice;
        box.SelectedTotal = total; box.GiftMessage = dto.GiftMessage; box.RecipientName = dto.RecipientName; box.RecipientPhone = dto.RecipientPhone;
        if (!id.HasValue) db.CustomGiftBoxes.Add(box);
        await db.SaveChangesAsync(); return box;
    }
    public async Task DeleteAsync(string customerId, int id)
    {
        var box = await db.CustomGiftBoxes.SingleOrDefaultAsync(x => x.Id == id && x.CustomerId == customerId) ?? throw new KeyNotFoundException("Gift box not found.");
        if (box.OrderId.HasValue || box.Status is not ("Draft" or "Rejected")) throw new InvalidOperationException("Only drafts and rejected boxes can be deleted.");
        db.CustomGiftBoxes.Remove(box); await db.SaveChangesAsync();
    }
    public async Task<CustomGiftBox> SubmitAsync(string customerId,int id)
    {
        var box=await db.CustomGiftBoxes.Include(x=>x.Items).SingleOrDefaultAsync(x=>x.Id==id && x.CustomerId==customerId) ?? throw new KeyNotFoundException("Gift box not found.");
        var dto=new SaveCustomGiftBoxDto { GiftBoxTemplateId=box.GiftBoxTemplateId,GiftMessage=box.GiftMessage,RecipientName=box.RecipientName,RecipientPhone=box.RecipientPhone,Items=box.Items.Select(x=>new GiftBoxSelectionItemDto {ProductId=x.ProductId,Quantity=x.Quantity}).ToList() };
        box=await SaveAsync(customerId,id,dto); box.Status="Submitted"; await db.SaveChangesAsync(); return box;
    }
    public Task<List<CustomGiftBox>> AllAsync() => db.CustomGiftBoxes.AsNoTracking().Include(x=>x.Items).OrderByDescending(x=>x.Id).Take(100).ToListAsync();
    public async Task<CustomGiftBox> ReviewAsync(int id,TheSecret.Models.DTOs.Cakes.ReviewGiftBoxDto dto)
    {
        var box=await db.CustomGiftBoxes.Include(x=>x.Items).SingleOrDefaultAsync(x=>x.Id==id) ?? throw new KeyNotFoundException("Gift box not found.");
        if(box.Status!="Submitted") throw new InvalidOperationException("Only submitted boxes can be reviewed.");
        if(string.IsNullOrWhiteSpace(dto.Notes)) throw new ArgumentException("Review notes are required.");
        box.Status=dto.Approve?"Approved":"Rejected";box.AdminNotes=dto.Notes.Trim();await db.SaveChangesAsync();return box;
    }
}
