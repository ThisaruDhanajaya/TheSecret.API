using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Classifications;
using TheSecret.Models.DTOs.Products;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;

var name = "TheSecret_Classification_" + Guid.NewGuid().ToString("N");
var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer($@"Server=(localdb)\MSSQLLocalDB;Database={name};Trusted_Connection=True;TrustServerCertificate=True").Options;
var checks = 0;
try {
    await using var db = new ApplicationDbContext(options);
    await db.Database.MigrateAsync();
    var cakes = new Category { Name = "Cakes", Slug = "cakes" };
    var flowers = new Category { Name = "Flowers", Slug = "flowers" };
    db.Categories.AddRange(cakes, flowers); await db.SaveChangesAsync();
    Check(db.Model.FindEntityType(typeof(Category))!.FindProperty("ParentCategoryId") is null, "Category model has no new hierarchy field");
    var service = new ClassificationService(db);
    var sub = (await service.SaveSubcategory(null, Sub(cakes.Id, "Chocolate cakes", "chocolate-cakes")))!;
    var other = (await service.SaveSubcategory(null, Sub(flowers.Id, "Rose bouquets", "rose-bouquets")))!;
    var type = (await service.SaveType(null, Type(sub.Id, "Birthday chocolate cake", "birthday-chocolate-cake")))!;
    var otherType = (await service.SaveType(null, Type(other.Id, "Anniversary roses", "anniversary-roses")))!;
    Check((await service.Subcategories(categoryId: cakes.Id)).Single().Id == sub.Id, "subcategories filter by API parent ID");
    Check((await service.Types(subCategoryId: sub.Id)).Single().Id == type.Id, "product types filter by selected subcategory");
    await Reject(() => service.SaveSubcategory(null, Sub(cakes.Id, "Duplicate", sub.Slug)), 409, "duplicate subcategory slug rejected");
    await Reject(() => service.SaveType(null, Type(sub.Id, "Duplicate", type.Slug)), 409, "duplicate type slug rejected");

    var products = new ProductService(db, TimeProvider.System);
    var product = products.Create(Product(cakes.Id, sub.Id, type.Id, "CLASSIFIED"));
    Check(product.SubCategoryId == sub.Id && product.ProductTypeId == type.Id, "product creation saves both classification IDs");
    await using (var fresh = new ApplicationDbContext(options)) {
        var saved = new ProductService(fresh, TimeProvider.System).GetById(product.Id)!;
        Check(saved.SubCategoryId == sub.Id && saved.ProductTypeId == type.Id, "classification survives a fresh database read");
    }
    var legacy = products.Create(Product(cakes.Id, null, null, "MAIN-ONLY"));
    Check(legacy.SubCategoryId is null && legacy.ProductTypeId is null, "main-category-only products remain supported");
    await Reject(() => Task.FromResult(products.Create(Product(cakes.Id, other.Id, null, "BAD-SUB"))), 400, "subcategory from another category rejected");
    await Reject(() => Task.FromResult(products.Create(Product(cakes.Id, sub.Id, otherType.Id, "BAD-TYPE"))), 400, "type from another subcategory rejected");
    await Reject(() => Task.FromResult(products.Create(Product(cakes.Id, null, type.Id, "NO-SUB"))), 400, "type without a subcategory rejected");
    await Reject(() => service.SaveSubcategory(sub.Id, Sub(flowers.Id, sub.Name, sub.Slug)), 409, "used subcategory cannot be moved to a different parent");
    await Reject(() => service.SaveType(type.Id, Type(other.Id, type.Name, type.Slug)), 409, "used type cannot be moved to a different parent");
    await service.SaveType(type.Id, Type(sub.Id, "Edited birthday cake", type.Slug));
    Check((await service.Types()).Any(t => t.Name == "Edited birthday cake"), "type edits persist");
    await service.DeactivateType(type.Id);
    Check(!(await service.Types()).Any(t => t.Id == type.Id), "inactive types hidden from new selections");
    Check((await service.Types(all: true)).Any(t => t.Id == type.Id && !t.IsActive), "admin can still manage inactive types");
    await Reject(() => Task.FromResult(products.Create(Product(cakes.Id, sub.Id, type.Id, "INACTIVE-TYPE"))), 400, "inactive type cannot be assigned");
    await service.DeactivateSubcategory(other.Id);
    Check(!(await service.Types()).Any(t => t.Id == otherType.Id), "types under an inactive subcategory hidden");
    Check(products.GetById(product.Id)!.ProductTypeId == type.Id, "deactivation preserves existing product history");
    Check(await db.Categories.CountAsync() == 2, "classification creation does not create replacement main categories");
    Console.WriteLine($"Passed {checks} classification checks against an isolated disposable database.");
}
catch (Exception error) { Console.Error.WriteLine(error); Environment.ExitCode = 1; }
finally {
    if (!name.StartsWith("TheSecret_Classification_")) throw new InvalidOperationException("Unexpected database name.");
    await using var cleanup = new ApplicationDbContext(options); await cleanup.Database.EnsureDeletedAsync();
}
void Check(bool condition, string label) { if (!condition) throw new Exception("FAIL " + label); checks++; Console.WriteLine("PASS " + label); }
async Task Reject<T>(Func<Task<T>> action, int status, string label) {
    try { await action(); throw new Exception("Expected rejection: " + label); }
    catch (ApiException error) { Check(error.StatusCode == status, label); }
}
SubCategoryRequest Sub(int categoryId, string label, string slug) => new() { CategoryId = categoryId, Name = label, Slug = slug, IsActive = true };
ProductTypeRequest Type(int subId, string label, string slug) => new() { SubCategoryId = subId, Name = label, Slug = slug, IsActive = true };
ProductRequest Product(int categoryId, int? subId, int? typeId, string sku) => new() {
    CategoryId = categoryId, SubCategoryId = subId, ProductTypeId = typeId,
    Name = "Fixture product", SKU = sku, Price = 100, StockQuantity = 10, IsActive = true
};
