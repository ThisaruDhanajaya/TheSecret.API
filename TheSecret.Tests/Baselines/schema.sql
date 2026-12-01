CREATE TABLE [Branches] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(100) NOT NULL,
    [Code] nvarchar(30) NOT NULL,
    [District] nvarchar(100) NULL,
    [City] nvarchar(100) NOT NULL,
    [Address] nvarchar(200) NOT NULL,
    [Phone] nvarchar(20) NULL,
    [IsActive] bit NOT NULL,
    [AllowPickup] bit NOT NULL,
    [AllowDelivery] bit NOT NULL,
    [Latitude] decimal(10,7) NULL,
    [Longitude] decimal(10,7) NULL,
    [OpeningTime] time NULL,
    [ClosingTime] time NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Branches] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Categories] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(100) NOT NULL,
    [Description] nvarchar(500) NOT NULL,
    [IsActive] bit NOT NULL,
    [Slug] nvarchar(100) NOT NULL,
    [ImageUrl] nvarchar(max) NULL,
    [DisplayOrder] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Categories] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Coupons] (
    [Id] int NOT NULL IDENTITY,
    [Code] nvarchar(50) NOT NULL,
    [DiscountType] nvarchar(20) NOT NULL,
    [DiscountValue] decimal(18,2) NOT NULL,
    [MinimumOrderAmount] decimal(18,2) NOT NULL,
    [MaximumDiscountAmount] decimal(18,2) NULL,
    [UsageLimit] int NULL,
    [UsedCount] int NOT NULL,
    [PerCustomerLimit] int NULL,
    [StartsAt] datetime2 NOT NULL,
    [ExpiresAt] datetime2 NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Coupons] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [MarketingBanners] (
    [Id] int NOT NULL IDENTITY,
    [Title] nvarchar(150) NOT NULL,
    [Subtitle] nvarchar(500) NULL,
    [ImageUrl] nvarchar(1000) NOT NULL,
    [MobileImageUrl] nvarchar(1000) NULL,
    [SecondaryImageUrl] nvarchar(1000) NULL,
    [Position] nvarchar(30) NOT NULL DEFAULT N'Hero',
    [EyebrowText] nvarchar(100) NULL,
    [PriceText] nvarchar(100) NULL,
    [BackgroundColor] nvarchar(7) NOT NULL DEFAULT N'#FCEEF2',
    [TextColor] nvarchar(7) NOT NULL DEFAULT N'#171A3B',
    [LinkUrl] nvarchar(500) NULL,
    [ButtonText] nvarchar(50) NULL,
    [DisplayOrder] int NOT NULL,
    [IsActive] bit NOT NULL,
    [StartsAt] datetime2 NOT NULL,
    [ExpiresAt] datetime2 NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_MarketingBanners] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Notifications] (
    [Id] int NOT NULL IDENTITY,
    [UserId] int NOT NULL,
    [SessionVersion] nvarchar(32) NOT NULL,
    [Title] nvarchar(200) NOT NULL,
    [Message] nvarchar(2000) NOT NULL,
    [Type] nvarchar(50) NOT NULL,
    [OrderId] int NULL,
    [IsRead] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [ReadAt] datetime2 NULL,
    CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [StoreSettings] (
    [Id] int NOT NULL,
    [StoreName] nvarchar(150) NOT NULL,
    [Description] nvarchar(200) NULL,
    [City] nvarchar(150) NOT NULL,
    [Address] nvarchar(200) NULL,
    [ContactPhone] nvarchar(20) NULL,
    [ContactEmail] nvarchar(255) NULL,
    [DeliveryRadiusKm] decimal(18,2) NOT NULL,
    [BaseDeliveryFee] decimal(18,2) NOT NULL,
    [FeePerKm] decimal(18,2) NOT NULL,
    [Currency] nvarchar(3) NOT NULL,
    [OpeningTime] time NOT NULL,
    [ClosingTime] time NOT NULL,
    [IsStoreOpen] bit NOT NULL,
    [IsDeliveryEnabled] bit NOT NULL,
    [IsPickupEnabled] bit NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_StoreSettings] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_StoreSettings_Singleton] CHECK ([Id] = 1)
);
GO


CREATE TABLE [Users] (
    [Id] int NOT NULL IDENTITY,
    [FullName] nvarchar(100) NOT NULL,
    [Email] nvarchar(255) NOT NULL,
    [PhoneNumber] nvarchar(20) NULL,
    [PasswordHash] nvarchar(max) NOT NULL,
    [Role] nvarchar(20) NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [NormalizedEmail] AS UPPER(LTRIM(RTRIM([Email]))) PERSISTED,
    CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [BranchDeliveryRules] (
    [Id] int NOT NULL IDENTITY,
    [BranchId] int NOT NULL,
    [ServiceType] nvarchar(30) NOT NULL,
    [IsEnabled] bit NOT NULL,
    [PricingMethod] nvarchar(20) NOT NULL,
    [FlatFee] decimal(18,2) NOT NULL,
    [BaseFee] decimal(18,2) NOT NULL,
    [FeePerKm] decimal(18,2) NOT NULL,
    [MaximumDistanceKm] decimal(18,2) NULL,
    [MinimumPreparationHours] int NOT NULL,
    [AvailableDays] int NOT NULL,
    [WindowStartMinute] int NOT NULL,
    [WindowEndMinute] int NOT NULL,
    [SlotMinutes] int NOT NULL,
    [SameDayCutoffTime] time NULL,
    [MaxDailyOrders] int NULL,
    [IsDeleted] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_BranchDeliveryRules] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_BranchDeliveryRules_Fees] CHECK ([FlatFee] >= 0 AND [BaseFee] >= 0 AND [FeePerKm] >= 0),
    CONSTRAINT [CK_BranchDeliveryRules_Preparation] CHECK ([MinimumPreparationHours] BETWEEN 0 AND 2160),
    CONSTRAINT [CK_BranchDeliveryRules_Window] CHECK ([AvailableDays] BETWEEN 0 AND 127 AND [WindowStartMinute] >= 0 AND [WindowEndMinute] <= 1440 AND [WindowEndMinute] > [WindowStartMinute] AND [SlotMinutes] BETWEEN 1 AND ([WindowEndMinute] - [WindowStartMinute])),
    CONSTRAINT [FK_BranchDeliveryRules_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [SubCategories] (
    [Id] int NOT NULL IDENTITY,
    [CategoryId] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Slug] nvarchar(100) NOT NULL,
    [Description] nvarchar(500) NULL,
    [DisplayOrder] int NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_SubCategories] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SubCategories_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Addresses] (
    [Id] int NOT NULL IDENTITY,
    [UserId] int NOT NULL,
    [RecipientName] nvarchar(100) NOT NULL,
    [PhoneNumber] nvarchar(20) NOT NULL,
    [AddressLine1] nvarchar(200) NOT NULL,
    [AddressLine2] nvarchar(200) NULL,
    [City] nvarchar(100) NOT NULL,
    [District] nvarchar(100) NULL,
    [PostalCode] nvarchar(20) NULL,
    [Latitude] decimal(10,7) NULL,
    [Longitude] decimal(10,7) NULL,
    [IsDefault] bit NOT NULL,
    CONSTRAINT [PK_Addresses] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Addresses_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Carts] (
    [Id] int NOT NULL IDENTITY,
    [UserId] int NOT NULL,
    [SessionVersion] nvarchar(32) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Carts] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Carts_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [BranchDeliveryZones] (
    [Id] int NOT NULL IDENTITY,
    [BranchDeliveryRuleId] int NOT NULL,
    [District] nvarchar(100) NOT NULL,
    [Town] nvarchar(100) NULL,
    [Fee] decimal(18,2) NOT NULL,
    [MaximumDistanceKm] decimal(18,2) NULL,
    [IsActive] bit NOT NULL,
    CONSTRAINT [PK_BranchDeliveryZones] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_BranchDeliveryZones_Fee] CHECK ([Fee] >= 0),
    CONSTRAINT [FK_BranchDeliveryZones_BranchDeliveryRules_BranchDeliveryRuleId] FOREIGN KEY ([BranchDeliveryRuleId]) REFERENCES [BranchDeliveryRules] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [ProductTypes] (
    [Id] int NOT NULL IDENTITY,
    [SubCategoryId] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Slug] nvarchar(100) NOT NULL,
    [Description] nvarchar(500) NULL,
    [DisplayOrder] int NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ProductTypes] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ProductTypes_SubCategories_SubCategoryId] FOREIGN KEY ([SubCategoryId]) REFERENCES [SubCategories] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Orders] (
    [Id] int NOT NULL IDENTITY,
    [UserId] int NOT NULL,
    [SessionVersion] nvarchar(32) NOT NULL,
    [AddressId] int NOT NULL,
    [BranchId] int NULL,
    [BranchName] nvarchar(100) NULL,
    [BranchCode] nvarchar(30) NULL,
    [BranchAddress] nvarchar(200) NULL,
    [Fulfillment] nvarchar(20) NOT NULL DEFAULT N'Delivery',
    [CreatedAt] datetime2 NOT NULL,
    [RequestedDeliveryAt] datetime2 NULL,
    [DeliveryOption] nvarchar(20) NOT NULL DEFAULT N'Standard',
    [Status] nvarchar(30) NOT NULL,
    [PaymentStatus] nvarchar(max) NOT NULL,
    [Subtotal] decimal(18,2) NOT NULL,
    [DeliveryFee] decimal(18,2) NOT NULL,
    [DeliveryDistanceKm] decimal(18,2) NULL,
    [DeliveryRuleId] int NULL,
    [DiscountAmount] decimal(18,2) NOT NULL,
    [CouponCode] nvarchar(50) NULL,
    [TotalAmount] decimal(18,2) NOT NULL,
    [CustomerNote] nvarchar(max) NULL,
    CONSTRAINT [PK_Orders] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Orders_Addresses_AddressId] FOREIGN KEY ([AddressId]) REFERENCES [Addresses] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Orders_BranchDeliveryRules_DeliveryRuleId] FOREIGN KEY ([DeliveryRuleId]) REFERENCES [BranchDeliveryRules] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Orders_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Orders_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [DeliveryPolicies] (
    [Id] int NOT NULL IDENTITY,
    [CategoryId] int NULL,
    [SubCategoryId] int NULL,
    [ProductTypeId] int NULL,
    [IsDeliveryAvailable] bit NOT NULL,
    [StandardEnabled] bit NOT NULL,
    [SameDayEnabled] bit NOT NULL,
    [ScheduledEnabled] bit NOT NULL,
    [SurpriseEnabled] bit NOT NULL,
    [MinimumPreparationHours] int NOT NULL,
    [AvailableDays] int NOT NULL,
    [WindowStartMinute] int NOT NULL,
    [WindowEndMinute] int NOT NULL,
    [SlotMinutes] int NOT NULL,
    CONSTRAINT [PK_DeliveryPolicies] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_DeliveryPolicies_Target] CHECK ((CASE WHEN [CategoryId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [SubCategoryId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [ProductTypeId] IS NULL THEN 0 ELSE 1 END) = 1),
    CONSTRAINT [CK_DeliveryPolicies_Window] CHECK ([MinimumPreparationHours] BETWEEN 0 AND 2160 AND [AvailableDays] BETWEEN 0 AND 127 AND [WindowStartMinute] >= 0 AND [WindowEndMinute] <= 1440 AND [WindowEndMinute] > [WindowStartMinute] AND [SlotMinutes] BETWEEN 1 AND ([WindowEndMinute] - [WindowStartMinute])),
    CONSTRAINT [FK_DeliveryPolicies_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DeliveryPolicies_ProductTypes_ProductTypeId] FOREIGN KEY ([ProductTypeId]) REFERENCES [ProductTypes] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DeliveryPolicies_SubCategories_SubCategoryId] FOREIGN KEY ([SubCategoryId]) REFERENCES [SubCategories] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Products] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(200) NOT NULL,
    [Description] nvarchar(2000) NULL,
    [Price] decimal(18,2) NOT NULL,
    [StockQuantity] int NOT NULL,
    [BranchInventoryEnabled] bit NOT NULL,
    [CategoryId] int NULL,
    [SubCategoryId] int NULL,
    [ProductTypeId] int NULL,
    [SKU] nvarchar(50) NULL,
    [IsCustomizable] bit NOT NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [IsPerishable] bit NOT NULL DEFAULT CAST(0 AS bit),
    [ManufacturedAt] datetime2 NULL,
    [ExpiresAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
    [UpdatedAt] datetime2 NULL,
    [IsDealOfWeek] bit NOT NULL,
    [DealPrice] decimal(18,2) NULL,
    [DealStartDate] datetime2 NULL,
    [DealEndDate] datetime2 NULL,
    [IsFeatured] bit NOT NULL DEFAULT CAST(0 AS bit),
    [FeaturedOrder] int NOT NULL DEFAULT 0,
    CONSTRAINT [PK_Products] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Products_Stock] CHECK ([StockQuantity] >= 0),
    CONSTRAINT [FK_Products_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Products_ProductTypes_ProductTypeId] FOREIGN KEY ([ProductTypeId]) REFERENCES [ProductTypes] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Products_SubCategories_SubCategoryId] FOREIGN KEY ([SubCategoryId]) REFERENCES [SubCategories] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [CouponRedemptions] (
    [Id] int NOT NULL IDENTITY,
    [CouponId] int NOT NULL,
    [UserId] int NOT NULL,
    [SessionVersion] nvarchar(32) NOT NULL,
    [DiscountAmount] decimal(18,2) NOT NULL,
    [OrderId] int NOT NULL,
    [RedeemedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_CouponRedemptions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CouponRedemptions_Coupons_CouponId] FOREIGN KEY ([CouponId]) REFERENCES [Coupons] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_CouponRedemptions_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Deliveries] (
    [Id] int NOT NULL IDENTITY,
    [OrderId] int NOT NULL,
    [DeliveryMethod] nvarchar(20) NOT NULL,
    [Status] nvarchar(30) NOT NULL,
    [RiderName] nvarchar(100) NULL,
    [RiderPhone] nvarchar(20) NULL,
    [ExternalProvider] nvarchar(100) NULL,
    [TrackingReference] nvarchar(100) NULL,
    [DeliveryFee] decimal(18,2) NOT NULL,
    [ScheduledAt] datetime2 NULL,
    [PickedUpAt] datetime2 NULL,
    [DeliveredAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Deliveries] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Deliveries_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Payments] (
    [Id] int NOT NULL IDENTITY,
    [OrderId] int NOT NULL,
    [Method] nvarchar(30) NOT NULL,
    [Status] nvarchar(30) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [Currency] nvarchar(3) NOT NULL,
    [TransactionReference] nvarchar(150) NULL,
    [Provider] nvarchar(50) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [PaidAt] datetime2 NULL,
    CONSTRAINT [PK_Payments] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Payments_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [BranchProducts] (
    [Id] int NOT NULL IDENTITY,
    [BranchId] int NOT NULL,
    [ProductId] int NOT NULL,
    [StockQuantity] int NOT NULL,
    [ReservedQuantity] int NOT NULL,
    [IsAvailable] bit NOT NULL,
    [AllowPickup] bit NOT NULL,
    [AllowHomeDelivery] bit NOT NULL,
    [PreparationHours] int NOT NULL,
    CONSTRAINT [PK_BranchProducts] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_BranchProducts_Preparation] CHECK ([PreparationHours] BETWEEN 0 AND 2160),
    CONSTRAINT [CK_BranchProducts_Stock] CHECK ([StockQuantity] >= 0 AND [ReservedQuantity] >= 0 AND [ReservedQuantity] <= [StockQuantity]),
    CONSTRAINT [FK_BranchProducts_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_BranchProducts_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [CartItems] (
    [Id] int NOT NULL IDENTITY,
    [CartId] int NOT NULL,
    [ProductId] int NOT NULL,
    [Quantity] int NOT NULL,
    [AddedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_CartItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CartItems_Carts_CartId] FOREIGN KEY ([CartId]) REFERENCES [Carts] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_CartItems_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [ProductImages] (
    [Id] int NOT NULL IDENTITY,
    [ProductId] int NOT NULL,
    [ImageUrl] nvarchar(500) NOT NULL,
    [IsPrimary] bit NOT NULL,
    [SortOrder] int NOT NULL,
    [Data] varbinary(max) NULL,
    [ContentType] nvarchar(100) NULL,
    CONSTRAINT [PK_ProductImages] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ProductImages_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [ProductReviews] (
    [Id] int NOT NULL IDENTITY,
    [ProductId] int NOT NULL,
    [UserId] int NOT NULL,
    [OrderId] int NOT NULL,
    [SessionVersion] nvarchar(32) NOT NULL,
    [ReviewerName] nvarchar(100) NOT NULL,
    [IsApproved] bit NOT NULL,
    [Rating] int NOT NULL,
    [Comment] nvarchar(2000) NOT NULL,
    [IsVerifiedPurchase] bit NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_ProductReviews] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_ProductReviews_Rating] CHECK ([Rating] BETWEEN 1 AND 5),
    CONSTRAINT [FK_ProductReviews_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ProductReviews_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Wishlists] (
    [Id] int NOT NULL IDENTITY,
    [UserId] int NOT NULL,
    [ProductId] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Wishlists] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Wishlists_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Wishlists_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [OrderItems] (
    [Id] int NOT NULL IDENTITY,
    [OrderId] int NOT NULL,
    [ProductId] int NOT NULL,
    [BranchProductId] int NULL,
    [ProductName] nvarchar(max) NOT NULL,
    [Quantity] int NOT NULL,
    [UnitPrice] decimal(18,2) NOT NULL,
    [LineTotal] decimal(18,2) NOT NULL,
    [CustomizationDetails] nvarchar(max) NULL,
    CONSTRAINT [PK_OrderItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_OrderItems_BranchProducts_BranchProductId] FOREIGN KEY ([BranchProductId]) REFERENCES [BranchProducts] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_OrderItems_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_OrderItems_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION
);
GO


CREATE UNIQUE INDEX [IX_Addresses_OneDefault] ON [Addresses] ([UserId]) WHERE [IsDefault] = 1;
GO


CREATE UNIQUE INDEX [IX_BranchDeliveryRules_BranchId_ServiceType] ON [BranchDeliveryRules] ([BranchId], [ServiceType]) WHERE [IsDeleted] = 0;
GO


CREATE INDEX [IX_BranchDeliveryZones_BranchDeliveryRuleId] ON [BranchDeliveryZones] ([BranchDeliveryRuleId]);
GO


CREATE UNIQUE INDEX [IX_Branches_Code] ON [Branches] ([Code]);
GO


CREATE UNIQUE INDEX [IX_BranchProducts_BranchId_ProductId] ON [BranchProducts] ([BranchId], [ProductId]);
GO


CREATE INDEX [IX_BranchProducts_ProductId] ON [BranchProducts] ([ProductId]);
GO


CREATE UNIQUE INDEX [IX_CartItems_CartId_ProductId] ON [CartItems] ([CartId], [ProductId]);
GO


CREATE INDEX [IX_CartItems_ProductId] ON [CartItems] ([ProductId]);
GO


CREATE UNIQUE INDEX [IX_Carts_UserId] ON [Carts] ([UserId]);
GO


CREATE INDEX [IX_CouponRedemptions_CouponId_UserId] ON [CouponRedemptions] ([CouponId], [UserId]);
GO


CREATE UNIQUE INDEX [IX_CouponRedemptions_OrderId] ON [CouponRedemptions] ([OrderId]);
GO


CREATE UNIQUE INDEX [IX_Coupons_Code] ON [Coupons] ([Code]);
GO


CREATE UNIQUE INDEX [IX_Deliveries_OrderId] ON [Deliveries] ([OrderId]);
GO


CREATE UNIQUE INDEX [IX_DeliveryPolicies_CategoryId] ON [DeliveryPolicies] ([CategoryId]) WHERE [CategoryId] IS NOT NULL;
GO


CREATE UNIQUE INDEX [IX_DeliveryPolicies_ProductTypeId] ON [DeliveryPolicies] ([ProductTypeId]) WHERE [ProductTypeId] IS NOT NULL;
GO


CREATE UNIQUE INDEX [IX_DeliveryPolicies_SubCategoryId] ON [DeliveryPolicies] ([SubCategoryId]) WHERE [SubCategoryId] IS NOT NULL;
GO


CREATE INDEX [IX_MarketingBanners_Position_IsActive_DisplayOrder_Id] ON [MarketingBanners] ([Position], [IsActive], [DisplayOrder], [Id]);
GO


CREATE INDEX [IX_Notifications_UserId_IsRead_CreatedAt_Id] ON [Notifications] ([UserId], [IsRead], [CreatedAt], [Id]);
GO


CREATE INDEX [IX_OrderItems_BranchProductId] ON [OrderItems] ([BranchProductId]);
GO


CREATE INDEX [IX_OrderItems_OrderId] ON [OrderItems] ([OrderId]);
GO


CREATE INDEX [IX_OrderItems_ProductId] ON [OrderItems] ([ProductId]);
GO


CREATE INDEX [IX_Orders_AddressId] ON [Orders] ([AddressId]);
GO


CREATE INDEX [IX_Orders_BranchId] ON [Orders] ([BranchId]);
GO


CREATE INDEX [IX_Orders_DeliveryRuleId] ON [Orders] ([DeliveryRuleId]);
GO


CREATE INDEX [IX_Orders_UserId] ON [Orders] ([UserId]);
GO


CREATE INDEX [IX_Payments_OrderId] ON [Payments] ([OrderId]);
GO


CREATE UNIQUE INDEX [IX_ProductImages_OnePrimary] ON [ProductImages] ([ProductId]) WHERE [IsPrimary] = 1;
GO


CREATE INDEX [IX_ProductReviews_OrderId] ON [ProductReviews] ([OrderId]);
GO


CREATE INDEX [IX_ProductReviews_ProductId] ON [ProductReviews] ([ProductId]);
GO


CREATE UNIQUE INDEX [IX_ProductReviews_UserId_OrderId_ProductId] ON [ProductReviews] ([UserId], [OrderId], [ProductId]);
GO


CREATE INDEX [IX_Products_CategoryId] ON [Products] ([CategoryId]);
GO


CREATE INDEX [IX_Products_IsFeatured_FeaturedOrder_Id] ON [Products] ([IsFeatured], [FeaturedOrder], [Id]);
GO


CREATE INDEX [IX_Products_ProductTypeId] ON [Products] ([ProductTypeId]);
GO


CREATE UNIQUE INDEX [IX_Products_SKU] ON [Products] ([SKU]) WHERE [SKU] IS NOT NULL;
GO


CREATE INDEX [IX_Products_SubCategoryId] ON [Products] ([SubCategoryId]);
GO


CREATE UNIQUE INDEX [IX_ProductTypes_SubCategoryId_Slug] ON [ProductTypes] ([SubCategoryId], [Slug]);
GO


CREATE UNIQUE INDEX [IX_SubCategories_CategoryId_Slug] ON [SubCategories] ([CategoryId], [Slug]);
GO


CREATE UNIQUE INDEX [IX_Users_NormalizedEmail] ON [Users] ([NormalizedEmail]);
GO


CREATE INDEX [IX_Wishlists_ProductId] ON [Wishlists] ([ProductId]);
GO


CREATE UNIQUE INDEX [IX_Wishlists_UserId_ProductId] ON [Wishlists] ([UserId], [ProductId]);
GO


