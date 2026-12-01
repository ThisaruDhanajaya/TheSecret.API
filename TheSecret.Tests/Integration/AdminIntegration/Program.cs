using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Models.DTOs.Users;
using TheSecret.Models.DTOs.Payments;
using TheSecret.Models.DTOs.Dashboard;
using TheSecret.Models.DTOs.Analytics;
using TheSecret.Models.DTOs.Products;

// All mutations and cleanup target this disposable database, never the configured store database.
var database = "TheSecret_AdminIntegration_" + Guid.NewGuid().ToString("N");
var connection = $@"Server=(localdb)\MSSQLLocalDB;Database={database};Trusted_Connection=True;TrustServerCertificate=True";
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
var password = "Fixture-only-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
var root = TestPaths.RepositoryRoot;
var mediaDirectory = Path.Combine(TestPaths.IntegrationRoot, "AdminIntegration", "bin", "MediaFixture_" + Guid.NewGuid().ToString("N"));
var tcp = new TcpListener(IPAddress.Loopback, 0); tcp.Start(); var port = ((IPEndPoint)tcp.LocalEndpoint).Port; tcp.Stop();
var baseAddress = new Uri($"http://127.0.0.1:{port}/");
using var anonymous = Client(); using var admin = Client(); using var customer = Client();
Process? server = null; Task<string>? output = null; Task<string>? errors = null; var checks = 0;
try
{
    await db.Database.MigrateAsync();
    var hasher = new PasswordHasher<User>();
    var owner = new User { FullName = "Admin fixture", Email = "admin@fixture.test", Role = "Admin" };
    var buyer = new User { FullName = "Customer fixture", Email = "customer@fixture.test", Role = "Customer" };
    owner.PasswordHash = hasher.HashPassword(owner, password); buyer.PasswordHash = hasher.HashPassword(buyer, password);
    db.Users.AddRange(owner, buyer); db.StoreSettings.Add(new StoreSetting { Id=1, StoreName="Fixture Store", Currency="LKR" });
    await db.SaveChangesAsync();
    var category = new Category { Name="Fixture gifts", Slug="fixture-gifts" };
    var address = new Address { UserId=buyer.Id, RecipientName="Fixture", PhoneNumber="0112345678", AddressLine1="Fixture address", City="Colombo" };
    db.AddRange(category, address); await db.SaveChangesAsync();
    var product = new Product(0,"Fixture product",null,100m,10) { CategoryId=category.Id, SKU="FIXTURE-1" };
    db.Products.Add(product); await db.SaveChangesAsync();
    var paid = Order(100m,"Delivered","Paid"); var pending = Order(50m,"Pending","Pending"); var foreign = Order(900m,"Delivered","Paid");
    db.Orders.AddRange(paid,pending,foreign); await db.SaveChangesAsync();
    db.Payments.AddRange(new Payment { OrderId=paid.Id, Method="COD", Status="Paid", Amount=100, Currency="LKR", PaidAt=null },new Payment { OrderId=pending.Id, Method="COD", Status="Pending", Amount=50, Currency="LKR" },new Payment { OrderId=foreign.Id, Method="Card", Status="Paid", Amount=900, Currency="USD", PaidAt=DateTime.UtcNow });
    await db.SaveChangesAsync();

    var start = new ProcessStartInfo("dotnet") { WorkingDirectory = TestPaths.ApiRoot, UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, RedirectStandardError=true };
    start.ArgumentList.Add(TestPaths.ApiAssembly);
    start.ArgumentList.Add("--urls"); start.ArgumentList.Add(baseAddress.ToString());
    start.Environment["ASPNETCORE_ENVIRONMENT"]="Development";
    start.Environment["ConnectionStrings__DefaultConnection"]=connection;
    start.Environment["Media__ImageDirectory"]=mediaDirectory;
    start.Environment["Jwt__SigningKey"]=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    start.Environment["Auth__Admin__Email"]=""; start.Environment["Auth__Admin__Password"]="";
    start.Environment["Logging__LogLevel__Default"]="Warning";
    server=Process.Start(start) ?? throw new Exception("Fixture API did not start.");
    output=server.StandardOutput.ReadToEndAsync(); errors=server.StandardError.ReadToEndAsync();
    var ready=false;
    for(var attempt=0;attempt<150;attempt++) {
        if(server.HasExited) throw new Exception("Fixture API exited during startup.");
        try { using var probe=await anonymous.GetAsync("openapi/v1.json"); if(probe.IsSuccessStatusCode){ready=true;break;} } catch(HttpRequestException) { }
        await Task.Delay(100);
    }
    Check(ready,"fixture API starts against isolated database");
    using(var response=await anonymous.GetAsync("api/admin/customers")) Check(response.StatusCode==HttpStatusCode.Unauthorized,"customers require authentication");
    using(var response=await anonymous.GetAsync("api/admin/payments")) Check(response.StatusCode==HttpStatusCode.Unauthorized,"payments require authentication");
    await Login(customer,buyer.Email);
    using(var response=await customer.GetAsync("api/admin/customers")) Check(response.StatusCode==HttpStatusCode.Forbidden,"customers cannot read admin directory");
    using(var response=await customer.GetAsync("api/admin/payments")) Check(response.StatusCode==HttpStatusCode.Forbidden,"customers cannot read admin payments");
    await Login(admin,owner.Email);
    var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aTdEAAAAASUVORK5CYII=");
    using(var response=await Upload(anonymous,png,"file.png","image/png"))Check(response.StatusCode==HttpStatusCode.Unauthorized,"image upload requires authentication");
    using(var response=await Upload(customer,png,"file.png","image/png"))Check(response.StatusCode==HttpStatusCode.Forbidden,"customers cannot upload store media");
    string imageUrl;
    using(var response=await Upload(admin,png,"../../unsafe-name.html","text/html")){
        Check(response.StatusCode==HttpStatusCode.Created,"image upload uses detected bytes instead of trusting filename or MIME header");
        imageUrl=(await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("imageUrl").GetString()!;
        Check(imageUrl.StartsWith("/api/media/images/")&&imageUrl.EndsWith(".png")&&!imageUrl.Contains("unsafe"),"uploaded files receive safe generated image names");
    }
    using(var response=await anonymous.GetAsync(imageUrl))Check(response.IsSuccessStatusCode&&response.Content.Headers.ContentType?.MediaType=="image/png"&&(await response.Content.ReadAsByteArrayAsync()).SequenceEqual(png),"stored images can be retrieved byte-for-byte without a session");
    using(var response=await Upload(admin,"<svg onload='alert(1)'/>"u8.ToArray(),"image.png","image/png"))Check(response.StatusCode==HttpStatusCode.BadRequest,"renamed SVG and non-image bytes are rejected");
    using(var response=await Upload(admin,new byte[5*1024*1024+1],"large.png","image/png"))Check(response.StatusCode==HttpStatusCode.BadRequest,"images larger than 5 MB are rejected");
    using(var response=await anonymous.GetAsync("api/media/images/not-a-guid.png"))Check(response.StatusCode==HttpStatusCode.NotFound,"arbitrary content paths are rejected");
    var customers=await admin.GetFromJsonAsync<List<AdminCustomerResponse>>("api/admin/customers");
    Check(customers is {Count:1} && customers[0].Id==buyer.Id && customers[0].OrderCount==3,"directory returns real customer records and order counts");
    Check(customers![0].TotalSpent==100m && customers[0].Currency=="LKR","customer spend excludes foreign currency payments");
    var json=await admin.GetStringAsync("api/admin/customers");
    Check(!json.Contains("password",StringComparison.OrdinalIgnoreCase) && !json.Contains(owner.Email),"directory never exposes password hashes or admin accounts");
    var payments=await admin.GetFromJsonAsync<List<AdminPaymentResponse>>("api/admin/payments");
    Check(payments is {Count:3} && payments.Any(p=>p.Currency=="USD") && payments.All(p=>p.CustomerName==buyer.FullName),"payment list preserves transaction currencies and customer identity");
    var summary=await admin.GetFromJsonAsync<DashboardSummaryResponse>("api/admin/dashboard/summary");
    Check(summary is {TotalOrders:3,TotalCustomers:1,TotalRevenue:100m,Currency:"LKR"},"dashboard totals come from database and respect store currency");
    var from=Uri.EscapeDataString(DateTime.UtcNow.Date.ToString("O")); var to=Uri.EscapeDataString(DateTime.UtcNow.Date.AddDays(1).ToString("O"));
    var revenue=await admin.GetFromJsonAsync<List<RevenuePointResponse>>($"api/admin/analytics/revenue?start={from}&end={to}");
    Check(revenue?.Sum(p=>p.Revenue)==100m,"revenue uses payment fallback dates and excludes foreign currencies");

    var created=await Post<Product>("api/products",new {name="Created fixture",sku="CREATED-1",description="From admin",price=250,stockQuantity=4,categoryId=category.Id,isCustomizable=true,isActive=true,imageUrl},HttpStatusCode.Created);
    var savedProduct=await admin.GetFromJsonAsync<Product>($"api/products/{created.Id}");
    Check(savedProduct?.Images.SingleOrDefault(image=>image.IsPrimary)?.ImageUrl==imageUrl,"product URL is saved as its primary image and returned on reload");
    using(var response=await admin.PutAsJsonAsync($"api/products/{created.Id}",new{name=created.Name,sku=created.SKU,description=created.Description,price=created.Price,stockQuantity=created.StockQuantity,categoryId=category.Id,isCustomizable=true,isActive=false}))Check(response.IsSuccessStatusCode,"products can be archived without hard deletion");
    savedProduct=await admin.GetFromJsonAsync<Product>($"api/products/{created.Id}");
    Check(savedProduct?.Images.SingleOrDefault(image=>image.IsPrimary)?.ImageUrl==imageUrl,"older product clients preserve images when no URL is supplied");
    using(var response=await admin.PutAsJsonAsync($"api/products/{created.Id}",new{name=created.Name,sku=created.SKU,price=created.Price,stockQuantity=created.StockQuantity,categoryId=category.Id,imageUrl="https://example.invalid/replacement.jpg"}))Check(response.IsSuccessStatusCode,"primary product image can be replaced by URL");
    savedProduct=await admin.GetFromJsonAsync<Product>($"api/products/{created.Id}");
    Check(savedProduct?.Images.Count(image=>image.IsPrimary)==1&&savedProduct.Images.Single(image=>image.IsPrimary).ImageUrl.EndsWith("replacement.jpg"),"image replacement retains exactly one primary image");
    using(var response=await admin.PutAsJsonAsync($"api/products/{created.Id}",new{name=created.Name,sku=created.SKU,price=created.Price,stockQuantity=created.StockQuantity,categoryId=category.Id,imageUrl="javascript:alert(1)"}))Check(response.StatusCode==HttpStatusCode.BadRequest,"unsafe product image URL schemes are rejected");
    using(var response=await admin.PutAsJsonAsync($"api/products/{created.Id}",new{name=created.Name,sku=created.SKU,price=created.Price,stockQuantity=created.StockQuantity,categoryId=category.Id,imageUrl=""}))Check(response.IsSuccessStatusCode,"primary product image can be cleared");
    savedProduct=await admin.GetFromJsonAsync<Product>($"api/products/{created.Id}");
    Check(savedProduct?.Images.All(image=>!image.IsPrimary)==true,"cleared product images remain cleared after reload");
    var expiryNow = DateTime.UtcNow;
    var expiryBody = new { name="Chocolate expiry fixture", sku="EXPIRY-HTTP", price=3500, stockQuantity=25, categoryId=category.Id,
        isPerishable=true, manufacturedAt=expiryNow.AddDays(-1), expiresAt=expiryNow.AddDays(8), imageUrl,
        createdAt=DateTime.MinValue, updatedAt=DateTime.MinValue, isExpired=true };
    using(var response=await customer.PostAsJsonAsync("api/products",expiryBody))Check(response.StatusCode==HttpStatusCode.Forbidden,"customers cannot create expiry-tracked products");
    var tracked = await Post<ProductResponse>("api/products",expiryBody,HttpStatusCode.Created);
    Check(tracked.IsPerishable && tracked.ManufacturedAt==expiryBody.manufacturedAt && tracked.ExpiresAt==expiryBody.expiresAt && !tracked.IsExpired,
        "product create HTTP response returns dates and computes expiry");
    Check(tracked.CreatedAt>=expiryNow && tracked.CreatedAt.Kind==DateTimeKind.Utc && tracked.UpdatedAt is null,
        "clients cannot supply system creation/update timestamps");
    using(var response=await admin.PutAsJsonAsync($"api/products/{tracked.Id}",new { name=tracked.Name, sku=tracked.SKU, price=tracked.Price, stockQuantity=tracked.StockQuantity,
        categoryId=category.Id, isPerishable=true, manufacturedAt=expiryNow.AddDays(-2), expiresAt=expiryNow.AddMinutes(-1) }))
        Check(response.StatusCode==HttpStatusCode.OK,"product expiry dates can be edited through HTTP");
    var reloaded = (await anonymous.GetFromJsonAsync<ProductResponse>($"api/products/{tracked.Id}"))!;
    Check(reloaded.IsExpired && reloaded.CreatedAt==tracked.CreatedAt && reloaded.UpdatedAt>=tracked.CreatedAt,
        "HTTP reload preserves creation timestamp, exposes update timestamp, and computes expired status");
    Check((await anonymous.GetFromJsonAsync<List<ProductResponse>>("api/products"))!.Single(p=>p.Id==tracked.Id).IsExpired,
        "product list HTTP response includes computed expiry status");
    using(var response=await admin.PutAsJsonAsync($"api/products/{tracked.Id}",new { name=tracked.Name, sku=tracked.SKU, price=tracked.Price, stockQuantity=tracked.StockQuantity,
        categoryId=category.Id, isPerishable=true, manufacturedAt=expiryNow }))
        Check(response.StatusCode==HttpStatusCode.BadRequest,"HTTP validation rejects missing expiry date");
    using(var response=await admin.PutAsJsonAsync($"api/products/{tracked.Id}",new { name=tracked.Name, sku=tracked.SKU, price=tracked.Price, stockQuantity=tracked.StockQuantity,
        categoryId=category.Id, isPerishable=false }))
        Check(response.StatusCode==HttpStatusCode.OK,"HTTP update can disable expiry tracking");
    reloaded=(await anonymous.GetFromJsonAsync<ProductResponse>($"api/products/{tracked.Id}"))!;
    Check(!reloaded.IsPerishable && reloaded.ManufacturedAt is null && reloaded.ExpiresAt is null && !reloaded.IsExpired,
        "disabling tracking clears dates after API reload");
    var imageCategory=await Post<Category>("api/categories",new{name="Image fixture",slug="image-fixture",displayOrder=2,imageUrl},HttpStatusCode.Created);
    Check(imageCategory.ImageUrl==imageUrl,"category accepts a browsed image URL");
    using(var response=await admin.PatchAsJsonAsync($"api/admin/orders/{pending.Id}/status",new{status="Delivered"}))Check(response.StatusCode==HttpStatusCode.Conflict,"invalid order status jumps are rejected");
    foreach(var status in new[]{"Confirmed","Preparing","Ready"})await Patch($"api/admin/orders/{pending.Id}/status",new{status});
    var delivery=await Post<Delivery>("api/admin/deliveries",new{orderId=pending.Id,deliveryMethod="Own"},HttpStatusCode.Created);
    await Patch($"api/admin/deliveries/{delivery.Id}/assign",new{riderName="Fixture rider",riderPhone="0112345678"});
    foreach(var status in new[]{"PickedUp","OutForDelivery","Delivered"})await Patch($"api/admin/deliveries/{delivery.Id}/status",new{status});
    summary=await admin.GetFromJsonAsync<DashboardSummaryResponse>("api/admin/dashboard/summary");
    Check(summary?.TotalRevenue==150m,"COD completion updates paid revenue through delivery workflow");
    var coupon=await Post<Coupon>("api/admin/coupons",new{code="FIXTURE10",discountType="Percentage",discountValue=10,minimumOrderAmount=0,startsAt=DateTime.UtcNow.AddMinutes(-1),expiresAt=DateTime.UtcNow.AddDays(1)},HttpStatusCode.Created);
    await Patch($"api/admin/coupons/{coupon.Id}/status",new{isActive=false});
    var banner=await Post<JsonElement>("api/admin/marketing/banners",new{title="Fixture banner",imageUrl,displayOrder=0,startsAt=DateTime.UtcNow.AddMinutes(-1),expiresAt=DateTime.UtcNow.AddDays(1)},HttpStatusCode.Created);
    Check(banner.GetProperty("imageUrl").GetString()==imageUrl,"banner accepts a browsed image URL");
    using(var response=await admin.DeleteAsync($"api/admin/marketing/banners/{banner.GetProperty("id").GetInt32()}"))Check(response.StatusCode==HttpStatusCode.NoContent,"banners can be deactivated");
    var galleryProduct = await Post<ProductResponse>("api/products", new {name="Gallery fixture",sku="GALLERY-1",price=100,stockQuantity=20,categoryId=category.Id}, HttpStatusCode.Created);
    Check(!galleryProduct.IsFeatured && galleryProduct.FeaturedOrder==0,"new products default to non-featured with zero display order");
    Check((await anonymous.GetFromJsonAsync<List<ProductResponse>>("api/products/featured"))!.Count==0,"featured API returns an empty list when nothing is selected");
    using(var response=await anonymous.PutAsJsonAsync($"api/products/{galleryProduct.Id}/featured",new{isFeatured=true,featuredOrder=2}))Check(response.StatusCode==HttpStatusCode.Unauthorized,"featured updates require authentication");
    using(var response=await customer.PutAsJsonAsync($"api/products/{galleryProduct.Id}/featured",new{isFeatured=true,featuredOrder=2}))Check(response.StatusCode==HttpStatusCode.Forbidden,"customers cannot update featured products");
    using(var response=await admin.PutAsJsonAsync($"api/products/{galleryProduct.Id}/featured",new{isFeatured=true,featuredOrder=-1}))Check(response.StatusCode==HttpStatusCode.BadRequest,"negative featured order is rejected");
    using(var response=await admin.PutAsJsonAsync("api/products/2147483647/featured",new{isFeatured=true,featuredOrder=2}))Check(response.StatusCode==HttpStatusCode.NotFound,"missing featured update target returns 404");
    using(var response=await admin.PutAsJsonAsync($"api/products/{galleryProduct.Id}/featured",new{isFeatured=true,featuredOrder=2}))Check(response.StatusCode==HttpStatusCode.OK,"admin can feature a product");
    using(var response=await admin.PutAsJsonAsync($"api/products/{created.Id}/featured",new{isFeatured=true,featuredOrder=2}))Check(response.StatusCode==HttpStatusCode.OK,"admin can set a tied featured order");
    var featured=(await anonymous.GetFromJsonAsync<List<ProductResponse>>("api/products/featured"))!;
    Check(featured.Select(p=>p.Id).SequenceEqual(new[]{created.Id,galleryProduct.Id}),"featured products sort tied display orders by product ID");
    using(var response=await admin.PutAsJsonAsync($"api/products/{galleryProduct.Id}/featured",new{isFeatured=true,featuredOrder=0})) {
        var updatedFeatured=await response.Content.ReadFromJsonAsync<ProductResponse>();
        Check(updatedFeatured is { IsFeatured:true,FeaturedOrder:0 } && updatedFeatured.CreatedAt==galleryProduct.CreatedAt && updatedFeatured.UpdatedAt.HasValue,
            "featured update returns saved fields and preserves creation timestamp");
    }
    featured=(await anonymous.GetFromJsonAsync<List<ProductResponse>>("api/products/featured?limit=1"))!;
    Check(featured.Count==1 && featured[0].Id==galleryProduct.Id,"featured order is persisted and public result limit is honored");
    using(var invalid=await anonymous.GetAsync("api/products/featured?limit=0"))Check(invalid.StatusCode==HttpStatusCode.BadRequest,"featured limit is validated");
    using(var response=await admin.PutAsJsonAsync($"api/products/{created.Id}/featured",new{isFeatured=false,featuredOrder=2}))Check(response.StatusCode==HttpStatusCode.OK,"admin can remove a featured product");
    featured=(await anonymous.GetFromJsonAsync<List<ProductResponse>>("api/products/featured"))!;
    Check(featured.Count==1 && featured[0].Id==galleryProduct.Id,"unfeatured products disappear from public results");
    using(var response=await ProductPhoto(anonymous,galleryProduct.Id))Check(response.StatusCode==HttpStatusCode.Unauthorized,"product photo uploads require authentication");
    using(var response=await ProductPhoto(customer,galleryProduct.Id))Check(response.StatusCode==HttpStatusCode.Forbidden,"customers cannot upload product photos");
    var concurrent = await Task.WhenAll(Enumerable.Range(0,8).Select(_=>ProductPhoto(admin,galleryProduct.Id)));
    Check(concurrent.Count(response=>response.StatusCode==HttpStatusCode.Created)==6 && concurrent.Count(response=>response.StatusCode==HttpStatusCode.Conflict)==2,
        "concurrent uploads enforce exactly six photos and return 409 for excess files");
    foreach(var response in concurrent)response.Dispose();
    var photos=(await anonymous.GetFromJsonAsync<List<ProductImageResponse>>($"api/products/{galleryProduct.Id}/images"))!;
    Check(photos.Count==6 && photos.Count(photo=>photo.IsPrimary)==1 && photos.Select(photo=>photo.SortOrder).Distinct().Count()==6,"gallery contains six ordered photos and one main photo");
    using(var content=await anonymous.GetAsync(photos[0].ImageUrl))Check(content.IsSuccessStatusCode && (await content.Content.ReadAsByteArrayAsync()).SequenceEqual(png),"product image content is retrievable byte-for-byte");
    await Patch($"api/products/{galleryProduct.Id}/images/{photos[^1].Id}/primary",new{});
    await Patch($"api/products/{galleryProduct.Id}/images/order",new{imageIds=photos.AsEnumerable().Reverse().Select(photo=>photo.Id).ToArray()});
    var ordered=(await anonymous.GetFromJsonAsync<List<ProductImageResponse>>($"api/products/{galleryProduct.Id}/images"))!;
    Check(ordered.Select(photo=>photo.Id).SequenceEqual(photos.AsEnumerable().Reverse().Select(photo=>photo.Id)) && ordered[0].IsPrimary,"main photo and custom order are persisted");
    using(var invalid=await admin.PatchAsJsonAsync($"api/products/{galleryProduct.Id}/images/order",new{imageIds=new[]{photos[0].Id,photos[0].Id}}))Check(invalid.StatusCode==HttpStatusCode.BadRequest,"reorder rejects duplicate or incomplete image IDs");
    using(var deleted=await admin.DeleteAsync($"api/products/{galleryProduct.Id}/images/{ordered[0].Id}"))Check(deleted.StatusCode==HttpStatusCode.NoContent,"gallery photo can be deleted");
    photos=(await anonymous.GetFromJsonAsync<List<ProductImageResponse>>($"api/products/{galleryProduct.Id}/images"))!;
    Check(photos.Count==5 && photos.Count(photo=>photo.IsPrimary)==1,"deleting the main photo selects a remaining main photo");
    using(var replacement=await ProductPhoto(admin,galleryProduct.Id))Check(replacement.StatusCode==HttpStatusCode.Created,"deleting a photo releases one upload slot");

    using(var invalid=await anonymous.GetAsync("api/products/top-selling?limit=0"))Check(invalid.StatusCode==HttpStatusCode.BadRequest,"top selling limit is validated");
    using(var invalid=await anonymous.GetAsync("api/products/top-selling?days=366"))Check(invalid.StatusCode==HttpStatusCode.BadRequest,"top selling lookback is validated");
    var top=(await anonymous.GetFromJsonAsync<List<ProductResponse>>("api/products/top-selling"))!;
    Check(top.Count==1 && top[0].Id==product.Id && top[0].QuantitySold==2,"public top selling uses paid store-currency sales and excludes foreign payments");
    var dealStart=DateTime.UtcNow.AddDays(-1); var dealEnd=DateTime.UtcNow.AddDays(2);
    using(var saved=await admin.PutAsJsonAsync($"api/products/{galleryProduct.Id}",new{name=galleryProduct.Name,sku=galleryProduct.SKU,price=100,stockQuantity=20,categoryId=category.Id,
        isDealOfWeek=true,dealPrice=80,dealStartDate=dealStart,dealEndDate=dealEnd}))Check(saved.IsSuccessStatusCode,"weekly deal fields can be saved from admin");
    var deals=(await anonymous.GetFromJsonAsync<List<ProductResponse>>("api/products/deals-of-week"))!;
    var live=deals.Single(p=>p.Id==galleryProduct.Id);
    Check(live.IsCurrentlyDeal && live.EffectivePrice==80 && live.Price==100 && live.DiscountPercentage==20 && live.Images.Count==6,"weekly deals expose current prices and real gallery metadata");
    Check(live.IsFeatured && live.FeaturedOrder==0,"ordinary product edits preserve featured settings");
    var featuredWithPhotos=(await anonymous.GetFromJsonAsync<List<ProductResponse>>("api/products/featured"))!.Single(p=>p.Id==galleryProduct.Id);
    Check(featuredWithPhotos.Images.Count==6 && featuredWithPhotos.EffectivePrice==80,"featured results include current deal prices and saved gallery metadata");
    using(var invalid=await admin.PutAsJsonAsync($"api/products/{galleryProduct.Id}",new{name=galleryProduct.Name,sku=galleryProduct.SKU,price=100,stockQuantity=20,categoryId=category.Id,isDealOfWeek=true,dealPrice=110}))
        Check(invalid.StatusCode==HttpStatusCode.BadRequest,"weekly deal cannot exceed regular price");
    using(var added=await customer.PostAsJsonAsync("api/cart/items",new{productId=galleryProduct.Id,quantity=2}))Check(added.StatusCode==HttpStatusCode.Created,"weekly deal can be added to a customer cart");
    await Post<Coupon>("api/admin/coupons",new{code="DEAL10",discountType="Percentage",discountValue=10,minimumOrderAmount=0,startsAt=DateTime.UtcNow.AddMinutes(-1),expiresAt=DateTime.UtcNow.AddDays(1)},HttpStatusCode.Created);
    using(var preview=await customer.PostAsJsonAsync("api/coupons/validate",new{code="DEAL10"})) {
        var validation=await preview.Content.ReadFromJsonAsync<TheSecret.Models.DTOs.Coupons.CouponValidationResponse>();
        Check(preview.IsSuccessStatusCode && validation is { Subtotal:160, DiscountAmount:16 },"coupon preview uses the effective weekly deal price");
    }
    using(var checkout=await customer.PostAsJsonAsync("api/orders",new{addressId=address.Id,couponCode="DEAL10"})) {
        var order=await checkout.Content.ReadFromJsonAsync<Order>();
        Check(checkout.StatusCode==HttpStatusCode.Created && order is { Subtotal:160,DiscountAmount:16 } && order.Items.Single().UnitPrice==80,
            "checkout snapshots weekly deal price and agrees with coupon preview");
    }
    using(var response=await admin.PostAsJsonAsync("api/auth/logout",new{}))Check(response.StatusCode==HttpStatusCode.NoContent,"logout invalidates the browser session");
    using(var response=await admin.GetAsync("api/admin/dashboard/summary"))Check(response.StatusCode==HttpStatusCode.Unauthorized,"signed out sessions cannot access dashboard");
    Console.WriteLine($"Passed {checks} admin integration checks against an isolated database.");

    Order Order(decimal total,string status,string paymentStatus) => new() {UserId=buyer.Id,AddressId=address.Id,SessionVersion="fixture",Status=status,PaymentStatus=paymentStatus,Subtotal=total,TotalAmount=total,Items=[new OrderItem{ProductId=product.Id,ProductName=product.Name,Quantity=1,UnitPrice=total,LineTotal=total}]};
    async Task<HttpResponseMessage> ProductPhoto(HttpClient client,int productId) {
        using var form=new MultipartFormDataContent(); var content=new ByteArrayContent(png);content.Headers.ContentType=new("image/png");form.Add(content,"file","photo.png");
        return await client.PostAsync($"api/products/{productId}/images",form);
    }
}
finally
{
    if(server is not null){if(!server.HasExited)server.Kill(entireProcessTree:true);await server.WaitForExitAsync();if(output is not null)await output;if(errors is not null)await errors;server.Dispose();}
    if(!database.StartsWith("TheSecret_AdminIntegration_",StringComparison.Ordinal))throw new Exception("Refusing to clean up an unexpected database.");
    await db.Database.EnsureDeletedAsync();
    var mediaParent=Path.GetFullPath(Path.Combine(TestPaths.IntegrationRoot,"AdminIntegration","bin"));
    var mediaTarget=Path.GetFullPath(mediaDirectory);
    if(Path.GetDirectoryName(mediaTarget)!=mediaParent||!Path.GetFileName(mediaTarget).StartsWith("MediaFixture_",StringComparison.Ordinal))throw new Exception("Refusing unexpected media cleanup target.");
    if(Directory.Exists(mediaTarget))Directory.Delete(mediaTarget,recursive:true);
}
async Task<HttpResponseMessage> Upload(HttpClient client,byte[] bytes,string filename,string contentType){using var form=new MultipartFormDataContent();var content=new ByteArrayContent(bytes);content.Headers.ContentType=new(contentType);form.Add(content,"file",filename);return await client.PostAsync("api/admin/media/images",form);}
HttpClient Client()=>new(new HttpClientHandler{CookieContainer=new CookieContainer()}){BaseAddress=baseAddress};
void Check(bool condition,string name){if(!condition)throw new Exception("Failed: "+name);checks++;}
async Task Login(HttpClient client,string email){using var response=await client.PostAsJsonAsync("api/auth/login",new{email,password});Check(response.StatusCode==HttpStatusCode.OK,"cookie sign-in succeeds for fixture account");}
async Task<T> Post<T>(string path,object body,HttpStatusCode expected){using var response=await admin.PostAsJsonAsync(path,body);Check(response.StatusCode==expected,"POST "+path+" returns "+(int)expected);return (await response.Content.ReadFromJsonAsync<T>())!;}
async Task Patch(string path,object body){using var response=await admin.PatchAsJsonAsync(path,body);Check(response.StatusCode==HttpStatusCode.NoContent,"PATCH "+path+" succeeds");}
