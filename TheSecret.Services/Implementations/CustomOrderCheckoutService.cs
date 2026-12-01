using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Cakes;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;
using TheSecret.Utility.Helpers;
namespace TheSecret.Services.Implementations;

public class CustomOrderCheckoutService(ApplicationDbContext db, IDeliveryOptionsService deliveryOptions, IBranchDeliveryPricingService pricing)
{
    public async Task<Order> CheckoutAsync(int customerId, int id, bool cake, CustomOrderCheckoutDto dto)
    {
        await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable) : null;
        if(db.Database.IsSqlServer()) await CommerceLocks.UserAsync(db,customerId);
        var request=cake ? await db.CakeRequests.SingleOrDefaultAsync(x=>x.Id==id && x.CustomerId==customerId) : null;
        var box=!cake ? await db.CustomGiftBoxes.Include(x=>x.Items).SingleOrDefaultAsync(x=>x.Id==id && x.CustomerId==customerId.ToString()) : null;
        if(request is null && box is null) throw new KeyNotFoundException("Custom request not found.");
        var existingId=request?.OrderId ?? box?.OrderId;
        if(existingId.HasValue) return await db.Orders.Include(x=>x.Items).SingleAsync(x=>x.Id==existingId && x.UserId==customerId);
        if(cake && request!.Status!="Accepted" || !cake && box!.Status!="Approved") throw new InvalidOperationException("Accept the cake quote or obtain gift box approval before checkout.");
        var address=await db.Addresses.SingleOrDefaultAsync(x=>x.Id==dto.AddressId && x.UserId==customerId) ?? throw new ArgumentException("Choose your delivery address.");
        var settings=await db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==1);
        if(settings is {IsStoreOpen:false} or {IsDeliveryEnabled:false}) throw new InvalidOperationException("The store is not accepting deliveries.");
        var order=new Order {UserId=customerId,AddressId=address.Id};
        var branch=await BranchInventory.SelectBranchAsync(db,dto.BranchId,false);
        BranchInventory.Snapshot(order,branch,false);
        var products=new List<Product>(); var preparation=0; decimal sellingPrice;
        var requestedAt=cake ? request!.DeliveryDate : dto.RequestedDeliveryAt;
        if(requestedAt.HasValue && requestedAt.Value.Kind==DateTimeKind.Unspecified) requestedAt=DateTime.SpecifyKind(requestedAt.Value,DateTimeKind.Utc);
        if(requestedAt.HasValue && requestedAt.Value<=DateTime.UtcNow) throw new ArgumentException("Choose a future delivery time.");
        if(cake)
        {
            sellingPrice=request!.QuotedPrice ?? throw new InvalidOperationException("The quote has no price.");
            if(sellingPrice<=0) throw new InvalidOperationException("Invalid quote price.");
            var product=new Product {Name=$"Custom cake #{request.Id}: {request.CakeType}",SKU=$"CUSTOM-CAKE-{request.Id}",Price=sellingPrice,IsActive=false,IsCustomizable=true};
            db.Products.Add(product);await db.SaveChangesAsync();
            order.Items.Add(new OrderItem {SellerVendorId=product.SellerVendorId,ProductId=product.Id,ProductName=product.Name,Quantity=1,UnitPrice=sellingPrice,LineTotal=sellingPrice,CustomizationDetails=System.Text.Json.JsonSerializer.Serialize(new {request.CakeType,request.DesignName,request.Size,request.Flavor,request.Message,request.ContactNumber,request.ReferenceImagesJson})});
            // The made-to-order line is archived from public catalog browsing.
            // Validate its fulfillment as an available custom item, without publishing it.
            products.Add(product with {IsActive=true});order.CustomerNote=$"Custom cake request #{request.Id}. {request.Size}, {request.Flavor}. Message: {request.Message}. Contact: {request.ContactNumber}";
        }
        else
        {
            var template=await db.GiftBoxTemplates.AsNoTracking().Include(x=>x.AllowedProducts).SingleOrDefaultAsync(x=>x.Id==box!.GiftBoxTemplateId && x.IsActive) ?? throw new InvalidOperationException("This package is no longer available.");
            if(template.SellingPrice!=box!.SellingPrice) throw new InvalidOperationException("Package price changed. Build a new box for review.");
            sellingPrice=box.SellingPrice;
            var count=box.Items.Sum(x=>x.Quantity);
            if(count<template.MinItems || count>template.MaxItems) throw new InvalidOperationException("Box capacity changed. Please rebuild this package.");
            foreach(var item in box.Items.OrderBy(x=>x.ProductId))
            {
                var product=db.Database.IsSqlServer()?await CommerceLocks.ProductAsync(db,item.ProductId):await db.Products.SingleAsync(x=>x.Id==item.ProductId);
                if(product.SellerVendorId.HasValue && !await db.Vendors.AnyAsync(v=>v.Id==product.SellerVendorId && v.IsActive)) throw new InvalidOperationException("The seller for a selected product is unavailable.");
                if(!product.IsActive || product.HasVariants || product.ExpiresAt<=DateTime.UtcNow || template.AllowedProducts.Count>0 && !template.AllowedProducts.Any(x=>x.ProductId==product.Id)) throw new InvalidOperationException("A selected product is no longer available for this box.");
                var assignment=await BranchInventory.ReserveAsync(db,product,branch,false,item.Quantity);
                preparation=Math.Max(preparation,assignment?.PreparationHours??0);
                var price=ProductPricing.UnitPrice(product,DateTime.UtcNow);
                order.Items.Add(new OrderItem {SellerVendorId=product.SellerVendorId,ProductId=product.Id,BranchProductId=assignment?.Id,ProductName=product.Name,Quantity=item.Quantity,UnitPrice=price,LineTotal=price*item.Quantity,CustomizationDetails=$"Gift box #{box.Id}: {box.GiftMessage}"});
                products.Add(product);
            }
            var total=order.Items.Sum(x=>x.LineTotal);
            if(total>template.Budget) throw new InvalidOperationException("Current product prices exceed this package budget. Please rebuild the box.");
            if(sellingPrice>total)
            {
                var packaging=new Product {Name=$"Gift packaging #{box.Id}",SKU=$"GIFT-PACK-{box.Id}",Price=sellingPrice-total,IsActive=false};
                db.Products.Add(packaging);await db.SaveChangesAsync();order.Items.Add(new OrderItem {ProductId=packaging.Id,ProductName=packaging.Name,Quantity=1,UnitPrice=packaging.Price,LineTotal=packaging.Price});
            }
            else order.DiscountAmount=total-sellingPrice;
            order.CustomerNote=$"{template.BoxType} box #{box.Id}. Recipient: {box.RecipientName}, {box.RecipientPhone}. Gift message: {box.GiftMessage}";
        }
        order.DeliveryOption=requestedAt.HasValue?"Scheduled":"Standard";
        order.RequestedDeliveryAt=await deliveryOptions.ValidateAsync(products,order.DeliveryOption,requestedAt,preparation);
        order.RequestedDeliveryAt=await pricing.ResolveCheckoutTimeAsync(branch,products,order.DeliveryOption,order.RequestedDeliveryAt,requestedAt.HasValue);
        var (fee,distance,rule)=await pricing.CalculateCheckoutDeliveryFeeAsync(branch,order.DeliveryOption,order.RequestedDeliveryAt,address,products);
        order.DeliveryFee=fee;order.DeliveryDistanceKm=distance;order.DeliveryRuleId=rule;
        order.Subtotal=order.Items.Sum(x=>x.LineTotal);order.TotalAmount=sellingPrice+fee;
        db.Orders.Add(order);await db.SaveChangesAsync();
        if(cake) {request!.OrderId=order.Id;request.Status="Ordered";request.UpdatedAt=DateTime.UtcNow;} else {box!.OrderId=order.Id;box.Status="Ordered";}
        await db.SaveChangesAsync();if(transaction is not null) await transaction.CommitAsync();return order;
    }
}
