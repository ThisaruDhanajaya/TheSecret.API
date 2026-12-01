using Microsoft.EntityFrameworkCore;
using TheSecret.Models.Entities;
using TheSecret.API.Models.Returns;
namespace TheSecret.Data.Context;
public sealed partial class ApplicationDbContext
{
    private static void ConfigureNewFeatures(ModelBuilder b)
    {
        b.Entity<CakeDesign>().Property(x => x.StartingPrice).HasPrecision(18,2);
        b.Entity<CakeRequest>().Property(x => x.StartingPrice).HasPrecision(18,2);
        b.Entity<CakeRequest>().HasOne<CakeDesign>().WithMany().HasForeignKey(x => x.CakeDesignId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CakeRequest>().HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CustomGiftBox>().HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CustomGiftBox>().Property(x => x.Status).HasMaxLength(30).IsConcurrencyToken();
        b.Entity<CustomGiftBox>().Property(x => x.AdminNotes).HasMaxLength(2000);
        b.Entity<GiftBoxTemplate>().Property(x => x.BoxType).HasMaxLength(20);
        b.Entity<ProductMedia>().HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ProductVideo>().HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ReturnPolicy>().HasIndex(x => new { x.Scope, x.TargetId }).IsUnique();
        b.Entity<ProductReturn>(e => {
            e.Property(x => x.RefundAmount).HasPrecision(18,2);
            e.Property(x => x.Status).IsConcurrencyToken();
            e.Property(x => x.ReturnNumber).HasMaxLength(30);
            e.HasIndex(x => x.ReturnNumber).IsUnique();
            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<ReturnItem>(e => {
            e.Property(x => x.UnitPrice).HasPrecision(18,2);
            e.HasOne(x => x.ProductReturn).WithMany(x => x.Items).HasForeignKey(x => x.ProductReturnId);
            e.HasOne<OrderItem>().WithMany().HasForeignKey(x => x.OrderItemId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<ReturnStatusHistory>().HasOne(x => x.ProductReturn).WithMany(x => x.History).HasForeignKey(x => x.ProductReturnId);
        b.Entity<GiftBoxTemplate>(e => {
            e.Property(x => x.Budget).HasPrecision(18,2);
            e.Property(x => x.SellingPrice).HasPrecision(18,2);
            e.Property(x => x.Name).HasMaxLength(150);
        });
        b.Entity<GiftBoxAllowedProduct>(e => {
            e.HasIndex(x => new { x.GiftBoxTemplateId, x.ProductId }).IsUnique();
            e.HasOne(x => x.GiftBoxTemplate).WithMany(x => x.AllowedProducts).HasForeignKey(x => x.GiftBoxTemplateId);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<CustomGiftBox>(e => {
            e.Property(x => x.Budget).HasPrecision(18,2);
            e.Property(x => x.SellingPrice).HasPrecision(18,2);
            e.Property(x => x.SelectedTotal).HasPrecision(18,2);
            e.Property(x => x.CustomerId).HasMaxLength(30);
            e.HasIndex(x => new { x.CustomerId, x.Id });
            e.HasOne<GiftBoxTemplate>().WithMany().HasForeignKey(x => x.GiftBoxTemplateId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<CustomGiftBoxItem>(e => {
            e.Property(x => x.UnitPrice).HasPrecision(18,2);
            e.HasOne(x => x.CustomGiftBox).WithMany(x => x.Items).HasForeignKey(x => x.CustomGiftBoxId);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<CakeRequest>(e => {
            e.Property(x => x.QuotedPrice).HasPrecision(18,2);
            e.Property(x => x.Status).IsConcurrencyToken();
            e.HasIndex(x => new { x.CustomerId, x.Id });
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedById).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

