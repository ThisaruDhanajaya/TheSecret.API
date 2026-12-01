using System.Reflection;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Cakes;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;
using TheSecret.Services.Interfaces;
using TheSecret.API.DTOs.GiftBoxes;
using Xunit;
namespace TheSecret.Tests;

public class CustomOrderWorkflowTests
{
    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static CustomOrderCheckoutService Checkout(ApplicationDbContext db) => new(db,DispatchProxy.Create<IDeliveryOptionsService,DeliveryProxy>(),DispatchProxy.Create<IBranchDeliveryPricingService,DeliveryProxy>());
    private static async Task SeedCustomer(ApplicationDbContext db)
    {
        db.Users.Add(new User {Id=1,FullName="Cake buyer",Email="buyer@example.test",Role="Customer"});
        db.Addresses.Add(new Address {Id=1,UserId=1,RecipientName="Recipient",PhoneNumber="0771234567",AddressLine1="Gift Road",City="Colombo"});
        await db.SaveChangesAsync();
    }
    [Fact]
    public async Task CatalogCakeCanBeQuotedAcceptedAndConvertedToOneUnpaidOrder()
    {
        using var db=Database();await SeedCustomer(db);var cakes=new CakeRequestService(db);
        var design=await cakes.SaveDesignAsync(null,new SaveCakeDesignDto {Name="Birthday roses",CakeType="Birthday",Size="1 kg",Flavor="Chocolate",StartingPrice=1500});
        var cake=await cakes.CreateAsync(1,new CreateCakeRequestDto {CakeDesignId=design.Id,CakeType="Birthday",Size="2 kg",Flavor="Vanilla",ContactNumber="0771234567",DeliveryDate=DateTime.UtcNow.AddDays(5)});
        Assert.Equal(1500,cake.StartingPrice);Assert.Equal("Birthday roses",cake.DesignName);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>Checkout(db).CheckoutAsync(1,cake.Id,true,new(1,null,null)));
        await cakes.ReviewAsync(cake.Id,9,new(true,2500,"Larger cake with roses"));
        await cakes.DecideAsync(cake.Id,1,true);
        var order=await Checkout(db).CheckoutAsync(1,cake.Id,true,new(1,null,null));
        Assert.Equal(2625,order.TotalAmount);Assert.Equal("Pending",order.PaymentStatus);Assert.Equal(1,order.Items.Count);
        Assert.False(db.Products.Single().IsActive);Assert.Equal(order.Id,cake.OrderId);
        Assert.Equal(order.Id,(await Checkout(db).CheckoutAsync(1,cake.Id,true,new(1,null,null))).Id);Assert.Single(db.Orders);
        await Assert.ThrowsAsync<KeyNotFoundException>(()=>Checkout(db).CheckoutAsync(2,cake.Id,true,new(1,null,null)));
    }
    [Fact]
    public async Task GiftApprovalAndCheckoutReserveStockAndKeepFixedPackagePrice()
    {
        using var db=Database();await SeedCustomer(db);db.Products.Add(new Product {Id=4,Name="Chocolate",Price=3500,StockQuantity=10});await db.SaveChangesAsync();
        var service=new GiftBoxService(db);var template=await service.SaveTemplateAsync(null,new(){Name="Ten thousand",Budget=10000,SellingPrice=10000,MaxItems=5,BoxType="Chocolate",AllowedProductIds=[4]});
        var box=await service.SaveAsync("1",null,new(){GiftBoxTemplateId=template.Id,Items=[new(){ProductId=4,Quantity=2}],GiftMessage="Happy birthday"});
        await Assert.ThrowsAsync<InvalidOperationException>(()=>Checkout(db).CheckoutAsync(1,box.Id,false,new(1,null,null)));
        await service.SubmitAsync("1",box.Id);await service.ReviewAsync(box.Id,new(true,"Approved"));
        var order=await Checkout(db).CheckoutAsync(1,box.Id,false,new(1,null,null));
        Assert.Equal(10125,order.TotalAmount);Assert.Equal(10000,order.Subtotal);Assert.Equal(8,db.Products.Single(p=>p.Id==4).StockQuantity);
        Assert.Equal(order.Id,(await Checkout(db).CheckoutAsync(1,box.Id,false,new(1,null,null))).Id);Assert.Equal(8,db.Products.Single(p=>p.Id==4).StockQuantity);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.SaveAsync("1",box.Id,new(){GiftBoxTemplateId=template.Id,Items=[new(){ProductId=4,Quantity=1}]}));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.DeleteAsync("1",box.Id));
    }
    [Fact]
    public async Task CurrentPricesAreRecheckedBeforeGiftCheckout()
    {
        using var db=Database();await SeedCustomer(db);db.Products.Add(new Product{Id=4,Name="Gift",Price=2000,StockQuantity=10});await db.SaveChangesAsync();
        var service=new GiftBoxService(db);var t=await service.SaveTemplateAsync(null,new(){Name="Budget box",Budget=10000,SellingPrice=10000,MaxItems=5});
        var box=await service.SaveAsync("1",null,new(){GiftBoxTemplateId=t.Id,Items=[new(){ProductId=4,Quantity=3}]});await service.SubmitAsync("1",box.Id);await service.ReviewAsync(box.Id,new(true,"Approved"));
        db.Products.Single().Price=4000;await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>Checkout(db).CheckoutAsync(1,box.Id,false,new(1,null,null)));Assert.Empty(db.Orders);
    }
    [Fact]
    public async Task CustomInspirationRequiresPhotosAndInactiveDesignsCannotBeSelected()
    {
        using var db=Database();var service=new CakeRequestService(db);
        var draft=new CreateCakeRequestDto {Size="1 kg",Flavor="Chocolate",ContactNumber="0771234567",DeliveryDate=DateTime.UtcNow.AddDays(5)};
        await Assert.ThrowsAsync<ArgumentException>(()=>service.CreateAsync(1,draft));
        var design=await service.SaveDesignAsync(null,new(){Name="Old design",StartingPrice=1000,IsActive=false});draft.CakeDesignId=design.Id;
        await Assert.ThrowsAsync<ArgumentException>(()=>service.CreateAsync(1,draft));
    }
    public class DeliveryProxy:DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            "ValidateAsync" => Task.FromResult((DateTime?)args![2]),
            "ResolveCheckoutTimeAsync" => Task.FromResult((DateTime?)args![3]),
            "CalculateCheckoutDeliveryFeeAsync" => Task.FromResult((125m,(decimal?)null,(int?)null)),
            _ => throw new NotSupportedException(targetMethod?.Name)
        };
    }
}
