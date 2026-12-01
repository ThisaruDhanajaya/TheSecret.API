using Microsoft.EntityFrameworkCore;
using TheSecret.Models.Entities;
using TheSecret.API.Models.Returns;

namespace TheSecret.Data.Context;

public sealed partial class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<CakeDesign> CakeDesigns => Set<CakeDesign>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<DeliveryPolicy> DeliveryPolicies => Set<DeliveryPolicy>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<SubCategory> SubCategories => Set<SubCategory>();
    public DbSet<ProductType> ProductTypes => Set<ProductType>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<BranchProduct> BranchProducts => Set<BranchProduct>();
    public DbSet<BranchDeliveryRule> BranchDeliveryRules => Set<BranchDeliveryRule>();
    public DbSet<BranchDeliveryZone> BranchDeliveryZones => Set<BranchDeliveryZone>();
    public DbSet<User> Users => Set<User>();
    public DbSet<CustomerReturnRequest> CustomerReturnRequests => Set<CustomerReturnRequest>();
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<CouponRedemption> CouponRedemptions => Set<CouponRedemption>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<MarketingBanner> MarketingBanners => Set<MarketingBanner>();
    public DbSet<StoreSetting> StoreSettings => Set<StoreSetting>();
    public DbSet<ProductReview> ProductReviews => Set<ProductReview>();

    public DbSet<EmailLog> EmailLogs => Set<EmailLog>();

    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<StoreFollow> StoreFollows => Set<StoreFollow>();
    public DbSet<VendorProduct> VendorProducts => Set<VendorProduct>();
    public DbSet<VendorBranch> VendorBranches => Set<VendorBranch>();




// Add these inside your EXISTING DbContext class:

public DbSet<ProductMedia> ProductMedia => Set<ProductMedia>();
public DbSet<ProductVideo> ProductVideos => Set<ProductVideo>();
public DbSet<ProductContentSection> ProductContentSections
    => Set<ProductContentSection>();
public DbSet<ProductSpecification> ProductSpecifications
    => Set<ProductSpecification>();
public DbSet<BrandStory> BrandStories => Set<BrandStory>();
public DbSet<BrandStorySlide> BrandStorySlides
    => Set<BrandStorySlide>();


    public DbSet<OrderQuestion> OrderQuestions
    => Set<OrderQuestion>();

    public DbSet<OrderQuestionReply> OrderQuestionReplies
    => Set<OrderQuestionReply>();

    public DbSet<SupportFaq> SupportFaqs
    => Set<SupportFaq>();

    public DbSet<VendorUserAccess> VendorUserAccesses
    => Set<VendorUserAccess>();

    public DbSet<CalendarEvent> CalendarEvents
    => Set<CalendarEvent>();

    public DbSet<TodoTask> TodoTasks => Set<TodoTask>();

    public DbSet<RolePermission> RolePermissions
    => Set<RolePermission>();

    public DbSet<PermissionAuditLog> PermissionAuditLogs
    => Set<PermissionAuditLog>();

    public DbSet<Wishlist> Wishlists => Set<Wishlist>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<StaffMessage> StaffMessages => Set<StaffMessage>();
    public DbSet<ProductQuestion> ProductQuestions => Set<ProductQuestion>();
    public DbSet<BankTransferClaim> BankTransferClaims => Set<BankTransferClaim>();
    public DbSet<CodCollection> CodCollections => Set<CodCollection>();

    public DbSet<DeliveryStaff> DeliveryStaff => Set<DeliveryStaff>();

    public DbSet<AiConversation> AiConversations=> Set<AiConversation>();

    public DbSet<AiChatMessage> AiChatMessages=> Set<AiChatMessage>();

// Add inside your existing DbContext class

public DbSet<ProductOption> ProductOptions
    => Set<ProductOption>();

public DbSet<ProductOptionValue> ProductOptionValues
    => Set<ProductOptionValue>();

public DbSet<ProductVariant> ProductVariants
    => Set<ProductVariant>();

public DbSet<ProductVariantValue> ProductVariantValues
    => Set<ProductVariantValue>();

public DbSet<ProductVariantImage> ProductVariantImages
    => Set<ProductVariantImage>();


public DbSet<GiftBoxTemplate> GiftBoxTemplates
    => Set<GiftBoxTemplate>();

public DbSet<GiftBoxAllowedProduct> GiftBoxAllowedProducts
    => Set<GiftBoxAllowedProduct>();

public DbSet<CustomGiftBox> CustomGiftBoxes
    => Set<CustomGiftBox>();

public DbSet<CustomGiftBoxItem> CustomGiftBoxItems
    => Set<CustomGiftBoxItem>();


    public DbSet<ProductReturn> ProductReturns => Set<ProductReturn>();
    public DbSet<ReturnPolicy> ReturnPolicies => Set<ReturnPolicy>();
    public DbSet<ReturnItem> ReturnItems => Set<ReturnItem>();
    public DbSet<ReturnStatusHistory> ReturnStatusHistories => Set<ReturnStatusHistory>();
    public DbSet<CakeRequest> CakeRequests => Set<CakeRequest>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<StoreFollow>().HasIndex(f => new { f.StoreId, f.UserId }).IsUnique();
        modelBuilder.Entity<OrderItem>().HasIndex(i => i.SellerVendorId);
        modelBuilder.Entity<StoreFollow>().HasOne<User>().WithMany().HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Product>().HasOne<Vendor>().WithMany().HasForeignKey(p => p.SellerVendorId).OnDelete(DeleteBehavior.Restrict);
        ConfigureNewFeatures(modelBuilder);
        modelBuilder.Entity<CustomerReturnRequest>(entity =>
        {
            entity.HasIndex(r => r.OrderId).IsUnique();
            entity.HasIndex(r => new { r.UserId, r.Id });
            entity.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Order>().WithMany().HasForeignKey(r => r.OrderId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Delivery>().HasOne<DeliveryStaff>().WithMany()
            .HasForeignKey(d => d.DeliveryStaffId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<AiConversation>(entity =>
        {
            entity.Property(c => c.CustomerId).HasMaxLength(100);
            entity.Property(c => c.Mode).HasMaxLength(30);
            entity.Property(c => c.Status).HasMaxLength(30).IsConcurrencyToken();
            entity.Property(c => c.AssignedAgentId).HasMaxLength(100);
            entity.HasIndex(c => new { c.CustomerId, c.Id });
        });
        modelBuilder.Entity<AiChatMessage>(entity =>
        {
            entity.Property(m => m.SenderType).HasMaxLength(20);
            entity.HasIndex(m => new { m.ConversationId, m.Id });
        });
        modelBuilder.Entity<ProductQuestion>(entity =>
        {
            entity.HasIndex(x => new { x.ProductId, x.Id });
            entity.HasIndex(x => new { x.CustomerId, x.Id });
            entity.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.AnsweredById).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<StaffMessage>(entity =>
        {
            entity.HasIndex(x => new { x.SenderId, x.RecipientId, x.Id });
            entity.HasIndex(x => new { x.RecipientId, x.SenderId, x.Id });
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.SenderId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.RecipientId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<BankTransferClaim>(entity =>
        {
            entity.ToTable("BankTransferClaims");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.PaymentId).IsUnique();
            entity.Property(x => x.CustomerReference).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(30).IsRequired();
            entity.Property(x => x.VerifiedTransactionId).HasMaxLength(150);
            entity.HasIndex(x => x.VerifiedTransactionId).IsUnique().HasFilter("[VerifiedTransactionId] IS NOT NULL");
            entity.HasOne(x => x.Payment).WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<CodCollection>(entity =>
        {
            entity.ToTable("CodCollections");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.PaymentId).IsUnique();
            entity.Property(x => x.CollectedAmount).HasPrecision(18, 2);
            entity.HasOne(x => x.Payment).WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.CollectedByUserId).OnDelete(DeleteBehavior.Restrict);
        });


        modelBuilder.Entity<ChatMessage>(entity =>
        {
            entity.HasIndex(x => new { x.CustomerId, x.Id });
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.SenderId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Branch>(entity =>
        {
            entity.HasIndex(b => b.Code).IsUnique();
            entity.Property(b => b.Latitude).HasPrecision(10, 7);
            entity.Property(b => b.Longitude).HasPrecision(10, 7);
        });
        modelBuilder.Entity<BranchDeliveryRule>(entity =>
        {
            entity.ToTable("BranchDeliveryRules", table =>
            {
                table.HasCheckConstraint("CK_BranchDeliveryRules_Fees", "[FlatFee] >= 0 AND [BaseFee] >= 0 AND [FeePerKm] >= 0");
                table.HasCheckConstraint("CK_BranchDeliveryRules_Preparation", "[MinimumPreparationHours] BETWEEN 0 AND 2160");
                table.HasCheckConstraint("CK_BranchDeliveryRules_Window", "[AvailableDays] BETWEEN 0 AND 127 AND [WindowStartMinute] >= 0 AND [WindowEndMinute] <= 1440 AND [WindowEndMinute] > [WindowStartMinute] AND [SlotMinutes] BETWEEN 1 AND ([WindowEndMinute] - [WindowStartMinute])");
            });
            entity.HasKey(r => r.Id);
            entity.Property(r => r.FlatFee).HasPrecision(18, 2);
            entity.Property(r => r.BaseFee).HasPrecision(18, 2);
            entity.Property(r => r.FeePerKm).HasPrecision(18, 2);
            entity.Property(r => r.MaximumDistanceKm).HasPrecision(18, 2);
            entity.HasIndex(r => new { r.BranchId, r.ServiceType }).IsUnique().HasFilter("[IsDeleted] = 0");
            entity.HasOne(r => r.Branch).WithMany().HasForeignKey(r => r.BranchId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<BranchDeliveryZone>(entity =>
        {
            entity.ToTable("BranchDeliveryZones", table =>
            {
                table.HasCheckConstraint("CK_BranchDeliveryZones_Fee", "[Fee] >= 0");
            });
            entity.HasKey(z => z.Id);
            entity.Property(z => z.Fee).HasPrecision(18, 2);
            entity.Property(z => z.MaximumDistanceKm).HasPrecision(18, 2);
            entity.HasOne(z => z.BranchDeliveryRule).WithMany(r => r.Zones).HasForeignKey(z => z.BranchDeliveryRuleId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<BranchProduct>(entity =>
        {
            entity.ToTable("BranchProducts", table =>
            {
                table.HasCheckConstraint("CK_BranchProducts_Stock", "[StockQuantity] >= 0 AND [ReservedQuantity] >= 0 AND [ReservedQuantity] <= [StockQuantity]");
                table.HasCheckConstraint("CK_BranchProducts_Preparation", "[PreparationHours] BETWEEN 0 AND 2160");
            });
            entity.HasIndex(b => new { b.BranchId, b.ProductId }).IsUnique();
            entity.HasOne(b => b.Branch).WithMany().HasForeignKey(b => b.BranchId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(b => b.Product).WithMany(p => p.BranchProducts).HasForeignKey(b => b.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<DeliveryPolicy>(entity =>
        {
            entity.ToTable("DeliveryPolicies", table =>
            {
                table.HasCheckConstraint("CK_DeliveryPolicies_Target", "(CASE WHEN [CategoryId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [SubCategoryId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [ProductTypeId] IS NULL THEN 0 ELSE 1 END) = 1");
                table.HasCheckConstraint("CK_DeliveryPolicies_Window", "[MinimumPreparationHours] BETWEEN 0 AND 2160 AND [AvailableDays] BETWEEN 0 AND 127 AND [WindowStartMinute] >= 0 AND [WindowEndMinute] <= 1440 AND [WindowEndMinute] > [WindowStartMinute] AND [SlotMinutes] BETWEEN 1 AND ([WindowEndMinute] - [WindowStartMinute])");
            });
            entity.HasIndex(p => p.CategoryId).IsUnique();
            entity.HasIndex(p => p.SubCategoryId).IsUnique();
            entity.HasIndex(p => p.ProductTypeId).IsUnique();
            entity.HasOne<Category>().WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SubCategory>().WithMany().HasForeignKey(p => p.SubCategoryId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ProductType>().WithMany().HasForeignKey(p => p.ProductTypeId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SubCategory>(entity => {
            entity.HasIndex(s => new { s.CategoryId, s.Slug }).IsUnique();
            entity.HasOne<Category>().WithMany().HasForeignKey(s => s.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<ProductType>(entity => {
            entity.HasIndex(t => new { t.SubCategoryId, t.Slug }).IsUnique();
            entity.HasOne<SubCategory>().WithMany().HasForeignKey(t => t.SubCategoryId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Product>().HasOne<SubCategory>().WithMany().HasForeignKey(p => p.SubCategoryId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Product>().HasOne<ProductType>().WithMany().HasForeignKey(p => p.ProductTypeId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("Orders");
            entity.HasKey(order => order.Id);
            entity.Property(order => order.Status).HasMaxLength(30).IsRequired();
            entity.Property(order => order.DeliveryOption).HasDefaultValue("Standard");
            entity.Property(order => order.Fulfillment).HasDefaultValue("Delivery");
            entity.HasOne<Branch>().WithMany().HasForeignKey(o => o.BranchId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(order => order.Subtotal).HasPrecision(18, 2);
            entity.Property(order => order.DeliveryFee).HasPrecision(18, 2);
            entity.Property(order => order.DeliveryDistanceKm).HasPrecision(18, 2);
            entity.HasOne<BranchDeliveryRule>().WithMany().HasForeignKey(o => o.DeliveryRuleId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(order => order.DiscountAmount).HasPrecision(18, 2);
            entity.Property(order => order.TotalAmount).HasPrecision(18, 2);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(order => order.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Address>()
                .WithMany()
                .HasForeignKey(order => order.AddressId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(order => order.Items)
                .WithOne(item => item.Order)
                .HasForeignKey(item => item.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.ToTable("OrderItems");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.UnitPrice).HasPrecision(18, 2);
            entity.Property(item => item.LineTotal).HasPrecision(18, 2);
            entity.HasOne(i => i.BranchProduct).WithMany().HasForeignKey(i => i.BranchProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>()
                .WithMany()
                .HasForeignKey(item => item.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.ToTable("Payments");
            entity.HasKey(payment => payment.Id);
            entity.Property(payment => payment.Amount).HasPrecision(18, 2);
            entity.Property(payment => payment.Status).HasMaxLength(30).IsRequired();
            entity.HasIndex(payment => new { payment.Provider, payment.TransactionReference }).IsUnique()
                .HasFilter("[Provider] = N'PayHere' AND [TransactionReference] IS NOT NULL");

            entity.HasOne(payment => payment.Order)
                .WithMany()
                .HasForeignKey(payment => payment.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Delivery>(entity =>
        {
            entity.ToTable("Deliveries");
            entity.HasKey(delivery => delivery.Id);

            entity.HasOne(delivery => delivery.Order)
                .WithOne()
                .HasForeignKey<Delivery>(delivery => delivery.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("Categories");
            entity.HasKey(category => category.Id);

            entity.HasMany(category => category.Products)
                .WithOne()
                .HasForeignKey(product => product.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProductImage>(entity =>
        {
            entity.ToTable("ProductImages");
            entity.HasKey(image => image.Id);

            entity.HasOne(image => image.Product)
                .WithMany(product => product.Images)
                .HasForeignKey(image => image.ProductId);
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.ToTable("Notifications");
            entity.HasKey(notification => notification.Id);
            // Preserve existing storage lengths while accepting the updated model.
            entity.Property(notification => notification.Title).HasMaxLength(200);
            entity.Property(notification => notification.Message).HasMaxLength(2000);
            entity.HasIndex(notification => new
            {
                notification.UserId,
                notification.IsRead,
                notification.CreatedAt,
                notification.Id
            });
        });

        modelBuilder.Entity<Coupon>(entity =>
        {
            entity.ToTable("Coupons");
            entity.HasIndex(coupon => coupon.Code).IsUnique();
            entity.Property(coupon => coupon.DiscountValue).HasPrecision(18, 2);
            entity.Property(coupon => coupon.MinimumOrderAmount).HasPrecision(18, 2);
            entity.Property(coupon => coupon.MaximumDiscountAmount).HasPrecision(18, 2);
        });

        modelBuilder.Entity<CouponRedemption>(entity =>
        {
            entity.ToTable("CouponRedemptions");
            entity.HasIndex(redemption => redemption.OrderId).IsUnique();
            entity.HasIndex(redemption => new { redemption.CouponId, redemption.UserId });
            entity.Property(redemption => redemption.DiscountAmount).HasPrecision(18, 2);
            entity.HasOne(redemption => redemption.Coupon).WithMany().HasForeignKey(redemption => redemption.CouponId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Order>().WithMany().HasForeignKey(redemption => redemption.OrderId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Cart>(entity =>
        {
            entity.ToTable("Carts");
            entity.HasIndex(cart => cart.UserId).IsUnique();
            entity.HasOne<User>().WithMany().HasForeignKey(cart => cart.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(cart => cart.Items).WithOne(item => item.Cart)
                .HasForeignKey(item => item.CartId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CartItem>(entity =>
        {
            entity.ToTable("CartItems");
            entity.HasIndex(item => new { item.CartId, item.ProductId, item.ProductVariantId }).IsUnique().HasFilter(null);
            entity.HasOne<Product>().WithMany().HasForeignKey(item => item.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MarketingBanner>(entity =>
        {
            entity.Property(banner => banner.Position).HasDefaultValue("Hero");
            entity.Property(banner => banner.BackgroundColor).HasDefaultValue("#FCEEF2");
            entity.Property(banner => banner.TextColor).HasDefaultValue("#171A3B");
            entity.HasIndex(banner => new { banner.Position, banner.IsActive, banner.DisplayOrder, banner.Id });
        });

        modelBuilder.Entity<StoreSetting>(entity =>
        {
            entity.ToTable("StoreSettings", table =>
                table.HasCheckConstraint("CK_StoreSettings_Singleton", "[Id] = 1"));
            entity.HasKey(setting => setting.Id);
            entity.Property(setting => setting.Id).ValueGeneratedNever();
            entity.Property(setting => setting.DeliveryRadiusKm).HasPrecision(18, 2);
            entity.Property(setting => setting.BaseDeliveryFee).HasPrecision(18, 2);
            entity.Property(setting => setting.FeePerKm).HasPrecision(18, 2);
        });

        modelBuilder.Entity<ProductReview>(entity =>
        {
            entity.ToTable("ProductReviews", table =>
                table.HasCheckConstraint("CK_ProductReviews_Rating", "[Rating] BETWEEN 1 AND 5"));
            entity.Property(review => review.Comment).HasMaxLength(2000);
            entity.Property(review => review.Status).HasMaxLength(20).IsRequired();
            entity.HasIndex(review => new { review.UserId, review.OrderId, review.ProductId }).IsUnique();
            entity.HasOne<Order>().WithMany().HasForeignKey(review => review.OrderId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(review => review.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        // These existing entities are included through the order foreign keys.
        modelBuilder.Entity<Product>().ToTable("Products", table =>
            table.HasCheckConstraint("CK_Products_Stock", "[StockQuantity] >= 0"));
        modelBuilder.Entity<Product>().Property(product => product.Price).HasPrecision(18, 2);
        modelBuilder.Entity<Product>().Property(product => product.DealPrice).HasPrecision(18, 2);
        modelBuilder.Entity<Product>().Property(product => product.Name).HasMaxLength(200);
        modelBuilder.Entity<Product>().Property(product => product.Description).HasMaxLength(2000);
        modelBuilder.Entity<Product>().Property(product => product.SKU).HasMaxLength(50);
        modelBuilder.Entity<Product>().HasIndex(product => product.SKU).IsUnique();
        modelBuilder.Entity<Product>().Property(product => product.IsActive).HasDefaultValue(true);
        modelBuilder.Entity<Product>().Property(product => product.IsPerishable).HasDefaultValue(false);
        modelBuilder.Entity<Product>().Property(product => product.IsFeatured).HasDefaultValue(false);
        modelBuilder.Entity<Product>().Property(product => product.FeaturedOrder).HasDefaultValue(0);
        modelBuilder.Entity<Product>().HasIndex(product => new { product.IsFeatured, product.FeaturedOrder, product.Id });
        modelBuilder.Entity<Product>().Property(product => product.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        modelBuilder.Entity<ProductImage>().HasIndex(image => image.ProductId)
            .IsUnique().HasFilter("[IsPrimary] = 1").HasDatabaseName("IX_ProductImages_OnePrimary");
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.Property<string>("NormalizedEmail")
                .HasMaxLength(255)
                .HasComputedColumnSql("UPPER(LTRIM(RTRIM([Email])))", stored: true);
            // SQL Server does not allow a computed column in a filtered predicate.
            entity.HasIndex("NormalizedEmail").IsUnique().HasFilter(null);
        });
                // Address configuration
        modelBuilder.Entity<Address>().ToTable("Addresses");
        modelBuilder.Entity<Address>().Property(a => a.Latitude).HasPrecision(10, 7);
        modelBuilder.Entity<Address>().Property(a => a.Longitude).HasPrecision(10, 7);

        modelBuilder.Entity<Address>()
            .HasIndex(address => address.UserId)
            .IsUnique()
            .HasFilter("[IsDefault] = 1")
            .HasDatabaseName("IX_Addresses_OneDefault");

        modelBuilder.Entity<Address>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(address => address.UserId)
            .OnDelete(DeleteBehavior.Restrict);


        // Wishlist configuration
        modelBuilder.Entity<Wishlist>(entity =>
        {
            entity.ToTable("Wishlists");

            entity.HasKey(w => w.Id);

            entity.HasIndex(w => new
            {
                w.UserId,
                w.ProductId
            }).IsUnique();

            entity.HasOne(w => w.Product)
                .WithMany()
                .HasForeignKey(w => w.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(w => w.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

          // Vendor configuration
        modelBuilder.Entity<Vendor>().ToTable("Vendors");

        modelBuilder.Entity<VendorProduct>(entity =>
        {
            entity.ToTable("VendorProducts");
            entity.HasIndex(vp => new { vp.VendorId, vp.ProductId }).IsUnique();
            entity.Property(vp => vp.PurchasePrice).HasPrecision(18, 2);
        });

        modelBuilder.Entity<VendorBranch>(entity =>
        {
            entity.ToTable("VendorBranches");
            entity.HasIndex(vb => new { vb.VendorId, vb.BranchId }).IsUnique();
        });


modelBuilder.Entity<OrderQuestion>(entity =>
{
    entity.ToTable("OrderQuestions");
    entity.HasKey(x => x.Id);

    entity.Property(x => x.Question)
        .HasMaxLength(2000).IsRequired();

    entity.Property(x => x.Status)
        .HasMaxLength(30).IsRequired();

    entity.HasIndex(x => new
    {
        x.OrderId,
        x.CreatedAt
    });

    entity.HasOne(x => x.Order)
        .WithMany()
        .HasForeignKey(x => x.OrderId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasOne(x => x.OrderItem)
        .WithMany()
        .HasForeignKey(x => x.OrderItemId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasOne<User>()
        .WithMany()
        .HasForeignKey(x => x.CustomerId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasOne(x => x.AssignedVendor)
        .WithMany()
        .HasForeignKey(x => x.AssignedVendorId)
        .OnDelete(DeleteBehavior.Restrict);
});

modelBuilder.Entity<OrderQuestionReply>(entity =>
{
    entity.ToTable("OrderQuestionReplies");
    entity.HasKey(x => x.Id);

    entity.Property(x => x.Message)
        .HasMaxLength(4000).IsRequired();

    entity.HasIndex(x => new
    {
        x.OrderQuestionId,
        x.CreatedAt
    });

    entity.HasOne(x => x.OrderQuestion)
        .WithMany(q => q.Replies)
        .HasForeignKey(x => x.OrderQuestionId)
        .OnDelete(DeleteBehavior.Cascade);

    entity.HasOne<User>()
        .WithMany()
        .HasForeignKey(x => x.SenderId)
        .OnDelete(DeleteBehavior.Restrict);
});

modelBuilder.Entity<SupportFaq>(entity =>
{
    entity.ToTable("SupportFaqs");
    entity.HasKey(x => x.Id);

    entity.HasIndex(x => new
    {
        x.IsPublished,
        x.DisplayOrder
    });
});

modelBuilder.Entity<VendorUserAccess>(entity =>
{
    entity.ToTable("VendorUserAccesses");
    entity.HasKey(x => x.Id);

    entity.HasIndex(x => new
    {
        x.VendorId,
        x.UserId
    }).IsUnique();

    entity.HasOne(x => x.Vendor)
        .WithMany()
        .HasForeignKey(x => x.VendorId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasOne(x => x.User)
        .WithMany()
        .HasForeignKey(x => x.UserId)
        .OnDelete(DeleteBehavior.Restrict);
});


modelBuilder.Entity<CalendarEvent>(entity =>
{
    entity.ToTable("CalendarEvents");

    entity.HasKey(e => e.Id);

    entity.Property(e => e.Title)
        .HasMaxLength(200)
        .IsRequired();

    entity.Property(e => e.Description)
        .HasMaxLength(2000);

    entity.Property(e => e.Category)
        .HasMaxLength(30)
        .IsRequired();

    entity.Property(e => e.Status)
        .HasMaxLength(30)
        .IsRequired();

    entity.Property(e => e.Color)
        .HasMaxLength(7)
        .IsRequired();

    entity.HasIndex(e => e.StartAt);
    entity.HasIndex(e => e.EndAt);
    entity.HasIndex(e => e.BranchId);
    entity.HasIndex(e => e.VendorId);
    entity.HasIndex(e => e.OrderId);

    entity.HasOne<Order>()
        .WithMany()
        .HasForeignKey(e => e.OrderId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasOne<Branch>()
        .WithMany()
        .HasForeignKey(e => e.BranchId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasOne<Vendor>()
        .WithMany()
        .HasForeignKey(e => e.VendorId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasOne<User>()
        .WithMany()
        .HasForeignKey(e => e.CreatedByUserId)
        .OnDelete(DeleteBehavior.Restrict);
});


modelBuilder.Entity<TodoTask>(entity =>
{
    entity.ToTable("TodoTasks");

    entity.HasKey(t => t.Id);

    entity.Property(t => t.Title)
        .HasMaxLength(200)
        .IsRequired();

    entity.Property(t => t.Description)
        .HasMaxLength(3000);

    entity.Property(t => t.Status)
        .HasMaxLength(20)
        .IsRequired();

    entity.Property(t => t.Priority)
        .HasMaxLength(20)
        .IsRequired();

    entity.HasIndex(t => new
    {
        t.IsDeleted,
        t.Status,
        t.DueAt
    });

    entity.HasIndex(t => t.AssignedToUserId);

    entity.HasOne<User>()
        .WithMany()
        .HasForeignKey(t => t.CreatedByUserId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasOne<User>()
        .WithMany()
        .HasForeignKey(t => t.AssignedToUserId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasOne<Order>()
        .WithMany()
        .HasForeignKey(t => t.OrderId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasOne<Delivery>()
        .WithMany()
        .HasForeignKey(t => t.DeliveryId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasOne<Vendor>()
        .WithMany()
        .HasForeignKey(t => t.VendorId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasOne<Branch>()
        .WithMany()
        .HasForeignKey(t => t.BranchId)
        .OnDelete(DeleteBehavior.Restrict);
});


modelBuilder.Entity<RolePermission>(entity =>
{
    entity.ToTable("RolePermissions");

    entity.HasKey(x => x.Id);

    entity.Property(x => x.RoleName)
        .HasMaxLength(50)
        .IsRequired();

    entity.Property(x => x.PermissionKey)
        .HasMaxLength(100)
        .IsRequired();

    entity.HasIndex(x => new
    {
        x.RoleName,
        x.PermissionKey
    }).IsUnique();
});

modelBuilder.Entity<PermissionAuditLog>(entity =>
{
    entity.ToTable("PermissionAuditLogs");

    entity.HasKey(x => x.Id);

    entity.Property(x => x.RoleName)
        .HasMaxLength(50)
        .IsRequired();

    entity.Property(x => x.Action)
        .HasMaxLength(30)
        .IsRequired();

    entity.Property(x => x.Details)
        .HasMaxLength(2000)
        .IsRequired();

    entity.HasIndex(x => x.ChangedAt);

    entity.HasOne<User>()
        .WithMany()
        .HasForeignKey(x => x.ChangedByUserId)
        .OnDelete(DeleteBehavior.Restrict);
});


modelBuilder.Entity<ProductMedia>(e =>
{
    e.HasKey(x => x.Id);
    e.HasIndex(x => new { x.ProductId, x.SortOrder });
    e.Property(x => x.MediaType).HasMaxLength(20).IsRequired();
    e.Property(x => x.Url).HasMaxLength(2048).IsRequired();
    e.Property(x => x.ThumbnailUrl).HasMaxLength(2048);
    e.Property(x => x.AltText).HasMaxLength(300);
    e.Property(x => x.Title).HasMaxLength(200);
});

modelBuilder.Entity<ProductVideo>(e =>
{
    e.HasKey(x => x.Id);
    e.HasIndex(x => new { x.ProductId, x.SortOrder });
    e.Property(x => x.Title).HasMaxLength(200).IsRequired();
    e.Property(x => x.VideoUrl).HasMaxLength(2048).IsRequired();
    e.Property(x => x.ThumbnailUrl).HasMaxLength(2048);
    e.Property(x => x.VideoType).HasMaxLength(30).IsRequired();
});

modelBuilder.Entity<ProductContentSection>(e =>
{
    e.HasKey(x => x.Id);
    e.HasIndex(x => new { x.ProductId, x.SortOrder });
    e.Property(x => x.SectionType).HasMaxLength(60).IsRequired();
    e.Property(x => x.Title).HasMaxLength(250);
    e.Property(x => x.ImageUrl).HasMaxLength(2048);
    e.Property(x => x.ContentJson).HasColumnType("nvarchar(max)");
});

modelBuilder.Entity<ProductSpecification>(e =>
{
    e.HasKey(x => x.Id);
    e.HasIndex(x => new { x.ProductId, x.SortOrder });
    e.Property(x => x.Name).HasMaxLength(150).IsRequired();
    e.Property(x => x.Value).HasMaxLength(1000).IsRequired();
});

modelBuilder.Entity<BrandStory>(e =>
{
    e.HasKey(x => x.Id);
    e.Property(x => x.Title).HasMaxLength(250).IsRequired();
});

modelBuilder.Entity<BrandStorySlide>(e =>
{
    e.HasKey(x => x.Id);
    e.Property(x => x.ImageUrl).HasMaxLength(2048).IsRequired();

    e.HasOne(x => x.BrandStory)
        .WithMany(x => x.Slides)
        .HasForeignKey(x => x.BrandStoryId)
        .OnDelete(DeleteBehavior.Cascade);
});


modelBuilder.Entity<ProductOption>(entity =>
{
    entity.HasKey(x => x.Id);

    entity.Property(x => x.Name)
        .HasMaxLength(60)
        .IsRequired();

    entity.HasIndex(x => new { x.ProductId, x.Name })
        .IsUnique();

    entity.HasOne<Product>()
        .WithMany()
        .HasForeignKey(x => x.ProductId)
        .OnDelete(DeleteBehavior.Cascade);
});

modelBuilder.Entity<ProductOptionValue>(entity =>
{
    entity.HasKey(x => x.Id);

    entity.Property(x => x.Value)
        .HasMaxLength(100)
        .IsRequired();

    entity.Property(x => x.ColorHex)
        .HasMaxLength(20);

    entity.HasIndex(x =>
        new { x.ProductOptionId, x.Value })
        .IsUnique();

    entity.HasOne(x => x.ProductOption)
        .WithMany(x => x.Values)
        .HasForeignKey(x => x.ProductOptionId)
        .OnDelete(DeleteBehavior.Cascade);
});

modelBuilder.Entity<ProductVariant>(entity =>
{
    entity.HasKey(x => x.Id);

    entity.Property(x => x.SKU)
        .HasMaxLength(100)
        .IsRequired();

    entity.HasIndex(x => x.SKU).IsUnique();

    entity.Property(x => x.CombinationKey)
        .HasMaxLength(500)
        .IsRequired();

    entity.HasIndex(x =>
        new { x.ProductId, x.CombinationKey })
        .IsUnique();

    entity.Property(x => x.Price)
        .HasPrecision(18, 2);

    entity.Property(x => x.CompareAtPrice)
        .HasPrecision(18, 2);

    entity.HasOne(x => x.Product)
        .WithMany()
        .HasForeignKey(x => x.ProductId)
        .OnDelete(DeleteBehavior.Cascade);
});

modelBuilder.Entity<ProductVariantValue>(entity =>
{
    entity.HasKey(x => new
    {
        x.ProductVariantId,
        x.ProductOptionValueId
    });

    entity.HasOne(x => x.Variant)
        .WithMany(x => x.Values)
        .HasForeignKey(x => x.ProductVariantId)
        .OnDelete(DeleteBehavior.Cascade);

    entity.HasOne(x => x.OptionValue)
        .WithMany()
        .HasForeignKey(x => x.ProductOptionValueId)
        .OnDelete(DeleteBehavior.Restrict);
});

modelBuilder.Entity<ProductVariantImage>(entity =>
{
    entity.HasKey(x => x.Id);

    entity.Property(x => x.ImageUrl)
        .HasMaxLength(2048)
        .IsRequired();

    entity.HasOne(x => x.Variant)
        .WithMany(x => x.Images)
        .HasForeignKey(x => x.ProductVariantId)
        .OnDelete(DeleteBehavior.Cascade);
});


modelBuilder.Entity<GiftBoxTemplate>(e =>
{
    e.Property(x => x.Budget).HasPrecision(18, 2);
    e.Property(x => x.SellingPrice).HasPrecision(18, 2);
    e.Property(x => x.AllowCustomization).HasDefaultValue(true);
});

modelBuilder.Entity<CatalogAttribute>(e =>
{
    e.Property(x => x.Name).HasMaxLength(60);
    e.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
    e.HasOne<SubCategory>().WithMany().HasForeignKey(x => x.SubCategoryId).OnDelete(DeleteBehavior.Restrict);
    e.HasOne<ProductType>().WithMany().HasForeignKey(x => x.ProductTypeId).OnDelete(DeleteBehavior.Restrict);
});
modelBuilder.Entity<ProductAttributeValue>(e =>
{
    e.Property(x => x.Value).HasMaxLength(100);
    e.HasIndex(x => new { x.ProductId, x.AttributeId }).IsUnique();
    e.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
    e.HasOne<CatalogAttribute>().WithMany().HasForeignKey(x => x.AttributeId).OnDelete(DeleteBehavior.Restrict);
});

modelBuilder.Entity<GiftBoxDefaultItem>(e =>
{
    e.HasIndex(x => new { x.GiftBoxTemplateId, x.ProductId }).IsUnique();
    e.HasOne(x => x.GiftBoxTemplate).WithMany(x => x.DefaultItems)
        .HasForeignKey(x => x.GiftBoxTemplateId).OnDelete(DeleteBehavior.Cascade);
    e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId)
        .OnDelete(DeleteBehavior.Restrict);
});

modelBuilder.Entity<CustomGiftBox>(e =>
{
    e.Property(x => x.Budget).HasPrecision(18, 2);
    e.Property(x => x.SellingPrice).HasPrecision(18, 2);
    e.Property(x => x.SelectedTotal).HasPrecision(18, 2);

    e.HasIndex(x => x.CustomerId);
});

modelBuilder.Entity<CustomGiftBoxItem>(e =>
{
    e.Property(x => x.UnitPrice).HasPrecision(18, 2);
});





modelBuilder.Entity<GiftBoxAllowedProduct>()
    .HasIndex(x => new { x.GiftBoxTemplateId, x.ProductId })
    .IsUnique();

modelBuilder.Entity<CustomGiftBoxItem>()
    .HasIndex(x => new { x.CustomGiftBoxId, x.ProductId })
    .IsUnique();




    modelBuilder.Entity<AiConversation>()
    .HasMany(c => c.Messages)
    .WithOne(m => m.Conversation)
    .HasForeignKey(m => m.ConversationId)
    .OnDelete(DeleteBehavior.Cascade);

    modelBuilder.Entity<AiConversation>()
    .HasIndex(c => c.CustomerId);

    } // End OnModelCreating

}
