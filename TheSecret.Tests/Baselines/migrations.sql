IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109171247_InitialOrders'
)
BEGIN
    CREATE TABLE [Products] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NULL,
        [Price] decimal(18,2) NOT NULL,
        [StockQuantity] int NOT NULL,
        CONSTRAINT [PK_Products] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109171247_InitialOrders'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] int NOT NULL IDENTITY,
        [FullName] nvarchar(100) NOT NULL,
        [Email] nvarchar(255) NOT NULL,
        [PhoneNumber] nvarchar(20) NULL,
        [PasswordHash] nvarchar(max) NOT NULL,
        [Role] nvarchar(20) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109171247_InitialOrders'
)
BEGIN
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
        [IsDefault] bit NOT NULL,
        CONSTRAINT [PK_Addresses] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Addresses_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109171247_InitialOrders'
)
BEGIN
    CREATE TABLE [Orders] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [AddressId] int NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [TotalAmount] decimal(18,2) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Orders] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Orders_Addresses_AddressId] FOREIGN KEY ([AddressId]) REFERENCES [Addresses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Orders_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109171247_InitialOrders'
)
BEGIN
    CREATE TABLE [OrderItems] (
        [Id] int NOT NULL IDENTITY,
        [OrderId] int NOT NULL,
        [ProductId] int NOT NULL,
        [Quantity] int NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_OrderItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OrderItems_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_OrderItems_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109171247_InitialOrders'
)
BEGIN
    CREATE INDEX [IX_Addresses_UserId] ON [Addresses] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109171247_InitialOrders'
)
BEGIN
    CREATE INDEX [IX_OrderItems_OrderId] ON [OrderItems] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109171247_InitialOrders'
)
BEGIN
    CREATE INDEX [IX_OrderItems_ProductId] ON [OrderItems] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109171247_InitialOrders'
)
BEGIN
    CREATE INDEX [IX_Orders_AddressId] ON [Orders] ([AddressId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109171247_InitialOrders'
)
BEGIN
    CREATE INDEX [IX_Orders_UserId] ON [Orders] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261109171247_InitialOrders'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261109171247_InitialOrders', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040030_AddPayments'
)
BEGIN
    ALTER TABLE [Orders] ADD [CustomerNote] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040030_AddPayments'
)
BEGIN
    ALTER TABLE [Orders] ADD [DeliveryFee] decimal(18,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040030_AddPayments'
)
BEGIN
    ALTER TABLE [Orders] ADD [PaymentStatus] nvarchar(max) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040030_AddPayments'
)
BEGIN
    ALTER TABLE [Orders] ADD [RequestedDeliveryAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040030_AddPayments'
)
BEGIN
    ALTER TABLE [Orders] ADD [Subtotal] decimal(18,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040030_AddPayments'
)
BEGIN
    ALTER TABLE [OrderItems] ADD [CustomizationDetails] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040030_AddPayments'
)
BEGIN
    ALTER TABLE [OrderItems] ADD [LineTotal] decimal(18,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040030_AddPayments'
)
BEGIN
    ALTER TABLE [OrderItems] ADD [ProductName] nvarchar(max) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040030_AddPayments'
)
BEGIN
    CREATE TABLE [Payments] (
        [Id] int NOT NULL IDENTITY,
        [OrderId] int NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Payments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Payments_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040030_AddPayments'
)
BEGIN
    CREATE INDEX [IX_Payments_OrderId] ON [Payments] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040030_AddPayments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110040030_AddPayments', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040858_AddDeliveries'
)
BEGIN
    ALTER TABLE [Payments] ADD [Currency] nvarchar(3) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040858_AddDeliveries'
)
BEGIN
    ALTER TABLE [Payments] ADD [Method] nvarchar(30) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040858_AddDeliveries'
)
BEGIN
    ALTER TABLE [Payments] ADD [PaidAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040858_AddDeliveries'
)
BEGIN
    ALTER TABLE [Payments] ADD [Provider] nvarchar(50) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040858_AddDeliveries'
)
BEGIN
    ALTER TABLE [Payments] ADD [TransactionReference] nvarchar(150) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040858_AddDeliveries'
)
BEGIN
    CREATE TABLE [Deliveries] (
        [Id] int NOT NULL IDENTITY,
        [OrderId] int NOT NULL,
        CONSTRAINT [PK_Deliveries] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Deliveries_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040858_AddDeliveries'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Deliveries_OrderId] ON [Deliveries] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110040858_AddDeliveries'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110040858_AddDeliveries', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    ALTER TABLE [Products] ADD [CategoryId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [CreatedAt] datetime2 NOT NULL DEFAULT '0001-01-01T00:00:00.0000000';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [DeliveredAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [DeliveryFee] decimal(18,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [DeliveryMethod] nvarchar(20) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [ExternalProvider] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [PickedUpAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [RiderName] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [RiderPhone] nvarchar(20) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [ScheduledAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [Status] nvarchar(30) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [TrackingReference] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    CREATE TABLE [Categories] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(100) NOT NULL,
        [Description] nvarchar(500) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Categories] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    CREATE INDEX [IX_Products_CategoryId] ON [Products] ([CategoryId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    ALTER TABLE [Products] ADD CONSTRAINT [FK_Products_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110042726_AddCategories'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110042726_AddCategories', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110043401_AddProductImages'
)
BEGIN
    ALTER TABLE [Categories] ADD [CreatedAt] datetime2 NOT NULL DEFAULT '0001-01-01T00:00:00.0000000';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110043401_AddProductImages'
)
BEGIN
    ALTER TABLE [Categories] ADD [DisplayOrder] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110043401_AddProductImages'
)
BEGIN
    ALTER TABLE [Categories] ADD [ImageUrl] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110043401_AddProductImages'
)
BEGIN
    ALTER TABLE [Categories] ADD [Slug] nvarchar(100) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110043401_AddProductImages'
)
BEGIN
    CREATE TABLE [ProductImages] (
        [Id] int NOT NULL IDENTITY,
        [ProductId] int NOT NULL,
        [ImageUrl] nvarchar(500) NOT NULL,
        [IsPrimary] bit NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_ProductImages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProductImages_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110043401_AddProductImages'
)
BEGIN
    CREATE INDEX [IX_ProductImages_ProductId] ON [ProductImages] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110043401_AddProductImages'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110043401_AddProductImages', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110064357_AddNotifications'
)
BEGIN
    CREATE TABLE [Notifications] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [SessionVersion] nvarchar(32) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Message] nvarchar(2000) NOT NULL,
        [IsRead] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [ReadAt] datetime2 NULL,
        CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110064357_AddNotifications'
)
BEGIN
    CREATE INDEX [IX_Notifications_SessionVersion_UserId_IsRead_CreatedAt_Id] ON [Notifications] ([SessionVersion], [UserId], [IsRead], [CreatedAt], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110064357_AddNotifications'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110064357_AddNotifications', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110065918_AddCoupons'
)
BEGIN
    ALTER TABLE [Notifications] ADD [OrderId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110065918_AddCoupons'
)
BEGIN
    ALTER TABLE [Notifications] ADD [Type] nvarchar(50) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110065918_AddCoupons'
)
BEGIN
    CREATE TABLE [Carts] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [SessionVersion] nvarchar(32) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Carts] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110065918_AddCoupons'
)
BEGIN
    CREATE TABLE [Coupons] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(50) NOT NULL,
        [DiscountType] nvarchar(20) NOT NULL,
        [DiscountValue] decimal(18,2) NOT NULL,
        [MinimumOrderAmount] decimal(18,2) NOT NULL,
        [MaximumDiscountAmount] decimal(18,2) NULL,
        [UsageLimit] int NULL,
        [PerCustomerLimit] int NULL,
        [UsedCount] int NOT NULL,
        [IsActive] bit NOT NULL,
        [StartsAt] datetime2 NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Coupons] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110065918_AddCoupons'
)
BEGIN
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110065918_AddCoupons'
)
BEGIN
    CREATE TABLE [CouponRedemptions] (
        [Id] int NOT NULL IDENTITY,
        [CouponId] int NOT NULL,
        [OrderId] int NOT NULL,
        [UserId] int NOT NULL,
        [SessionVersion] nvarchar(32) NOT NULL,
        [DiscountAmount] decimal(18,2) NOT NULL,
        [RedeemedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CouponRedemptions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CouponRedemptions_Coupons_CouponId] FOREIGN KEY ([CouponId]) REFERENCES [Coupons] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CouponRedemptions_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110065918_AddCoupons'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CartItems_CartId_ProductId] ON [CartItems] ([CartId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110065918_AddCoupons'
)
BEGIN
    CREATE INDEX [IX_CartItems_ProductId] ON [CartItems] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110065918_AddCoupons'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Carts_SessionVersion_UserId] ON [Carts] ([SessionVersion], [UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110065918_AddCoupons'
)
BEGIN
    CREATE INDEX [IX_CouponRedemptions_CouponId_SessionVersion_UserId] ON [CouponRedemptions] ([CouponId], [SessionVersion], [UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110065918_AddCoupons'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CouponRedemptions_OrderId] ON [CouponRedemptions] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110065918_AddCoupons'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Coupons_Code] ON [Coupons] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110065918_AddCoupons'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110065918_AddCoupons', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110071354_AddMarketingBanners'
)
BEGIN
    CREATE TABLE [MarketingBanners] (
        [Id] int NOT NULL IDENTITY,
        [Title] nvarchar(150) NOT NULL,
        [Subtitle] nvarchar(500) NULL,
        [ImageUrl] nvarchar(1000) NOT NULL,
        [LinkUrl] nvarchar(500) NULL,
        [ButtonText] nvarchar(50) NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        [StartsAt] datetime2 NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_MarketingBanners] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110071354_AddMarketingBanners'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110071354_AddMarketingBanners', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110072415_AddStoreSettings'
)
BEGIN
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
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_StoreSettings] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_StoreSettings_Singleton] CHECK ([Id] = 1)
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110072415_AddStoreSettings'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110072415_AddStoreSettings', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110081814_AddProductReviews'
)
BEGIN
    ALTER TABLE [Orders] ADD [SessionVersion] nvarchar(32) NOT NULL DEFAULT N'';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110081814_AddProductReviews'
)
BEGIN
    CREATE TABLE [ProductReviews] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [OrderId] int NOT NULL,
        [ProductId] int NOT NULL,
        [SessionVersion] nvarchar(32) NOT NULL,
        [ReviewerName] nvarchar(100) NOT NULL,
        [Rating] int NOT NULL,
        [Comment] nvarchar(2000) NOT NULL,
        [IsApproved] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_ProductReviews] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProductReviews_Rating] CHECK ([Rating] BETWEEN 1 AND 5),
        CONSTRAINT [FK_ProductReviews_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProductReviews_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110081814_AddProductReviews'
)
BEGIN
    CREATE INDEX [IX_ProductReviews_OrderId] ON [ProductReviews] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110081814_AddProductReviews'
)
BEGIN
    CREATE INDEX [IX_ProductReviews_ProductId] ON [ProductReviews] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110081814_AddProductReviews'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductReviews_UserId_OrderId_ProductId] ON [ProductReviews] ([UserId], [OrderId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110081814_AddProductReviews'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110081814_AddProductReviews', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110091022_AlignProductReviewModeration'
)
BEGIN
    ALTER TABLE [ProductReviews] ADD [IsVerifiedPurchase] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110091022_AlignProductReviewModeration'
)
BEGIN
    ALTER TABLE [ProductReviews] ADD [Status] nvarchar(20) NOT NULL DEFAULT N'Pending';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110091022_AlignProductReviewModeration'
)
BEGIN
    UPDATE r
    SET [Status] = CASE WHEN r.[IsApproved] = 1 THEN N'Approved' ELSE N'Pending' END,
        [IsVerifiedPurchase] = CASE WHEN EXISTS (
            SELECT 1 FROM [Orders] o
            WHERE o.[Id] = r.[OrderId] AND o.[UserId] = r.[UserId]
                AND o.[SessionVersion] = r.[SessionVersion] AND o.[Status] = N'Delivered'
                AND EXISTS (SELECT 1 FROM [OrderItems] i
                    WHERE i.[OrderId] = o.[Id] AND i.[ProductId] = r.[ProductId])
        ) THEN 1 ELSE 0 END
    FROM [ProductReviews] r;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110091022_AlignProductReviewModeration'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110091022_AlignProductReviewModeration', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110113100_PersistUserAuthentication'
)
BEGIN
    EXEC(N'ALTER TABLE [Users] ADD [NormalizedEmail] AS UPPER(LTRIM(RTRIM([Email]))) PERSISTED');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110113100_PersistUserAuthentication'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_NormalizedEmail] ON [Users] ([NormalizedEmail]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110113100_PersistUserAuthentication'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110113100_PersistUserAuthentication', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    DROP INDEX [IX_ProductImages_ProductId] ON [ProductImages];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    DROP INDEX [IX_Notifications_SessionVersion_UserId_IsRead_CreatedAt_Id] ON [Notifications];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    DROP INDEX [IX_CouponRedemptions_CouponId_SessionVersion_UserId] ON [CouponRedemptions];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    DROP INDEX [IX_Carts_SessionVersion_UserId] ON [Carts];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    DROP INDEX [IX_Addresses_UserId] ON [Addresses];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    DECLARE @var0 sysname;
    SELECT @var0 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Products]') AND [c].[name] = N'Name');
    IF @var0 IS NOT NULL EXEC(N'ALTER TABLE [Products] DROP CONSTRAINT [' + @var0 + '];');
    ALTER TABLE [Products] ALTER COLUMN [Name] nvarchar(200) NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    DECLARE @var1 sysname;
    SELECT @var1 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Products]') AND [c].[name] = N'Description');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [Products] DROP CONSTRAINT [' + @var1 + '];');
    ALTER TABLE [Products] ALTER COLUMN [Description] nvarchar(2000) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    ALTER TABLE [Products] ADD [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    ALTER TABLE [Products] ADD [IsCustomizable] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    ALTER TABLE [Products] ADD [SKU] nvarchar(50) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    ALTER TABLE [ProductImages] ADD [ContentType] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    ALTER TABLE [ProductImages] ADD [Data] varbinary(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    ALTER TABLE [Orders] ADD [CouponCode] nvarchar(50) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    ALTER TABLE [Orders] ADD [DiscountAmount] decimal(18,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Products_SKU] ON [Products] ([SKU]) WHERE [SKU] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    EXEC(N'ALTER TABLE [Products] ADD CONSTRAINT [CK_Products_Stock] CHECK ([StockQuantity] >= 0)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ProductImages_OnePrimary] ON [ProductImages] ([ProductId]) WHERE [IsPrimary] = 1');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    CREATE INDEX [IX_Notifications_UserId_IsRead_CreatedAt_Id] ON [Notifications] ([UserId], [IsRead], [CreatedAt], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    CREATE INDEX [IX_CouponRedemptions_CouponId_UserId] ON [CouponRedemptions] ([CouponId], [UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Carts_UserId] ON [Carts] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Addresses_OneDefault] ON [Addresses] ([UserId]) WHERE [IsDefault] = 1');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    ALTER TABLE [Carts] ADD CONSTRAINT [FK_Carts_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110122648_PersistAllApiData'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110122648_PersistAllApiData', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112105318_AddBannerPlacements'
)
BEGIN
    ALTER TABLE [MarketingBanners] ADD [BackgroundColor] nvarchar(7) NOT NULL DEFAULT N'#FCEEF2';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112105318_AddBannerPlacements'
)
BEGIN
    ALTER TABLE [MarketingBanners] ADD [EyebrowText] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112105318_AddBannerPlacements'
)
BEGIN
    ALTER TABLE [MarketingBanners] ADD [MobileImageUrl] nvarchar(1000) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112105318_AddBannerPlacements'
)
BEGIN
    ALTER TABLE [MarketingBanners] ADD [Position] nvarchar(30) NOT NULL DEFAULT N'Hero';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112105318_AddBannerPlacements'
)
BEGIN
    ALTER TABLE [MarketingBanners] ADD [PriceText] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112105318_AddBannerPlacements'
)
BEGIN
    ALTER TABLE [MarketingBanners] ADD [SecondaryImageUrl] nvarchar(1000) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112105318_AddBannerPlacements'
)
BEGIN
    ALTER TABLE [MarketingBanners] ADD [TextColor] nvarchar(7) NOT NULL DEFAULT N'#171A3B';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112105318_AddBannerPlacements'
)
BEGIN
    CREATE INDEX [IX_MarketingBanners_Position_IsActive_DisplayOrder_Id] ON [MarketingBanners] ([Position], [IsActive], [DisplayOrder], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112105318_AddBannerPlacements'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261112105318_AddBannerPlacements', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112114723_AddProductExpiryDates'
)
BEGIN
    ALTER TABLE [Products] ADD [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME());
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112114723_AddProductExpiryDates'
)
BEGIN
    ALTER TABLE [Products] ADD [ExpiresAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112114723_AddProductExpiryDates'
)
BEGIN
    ALTER TABLE [Products] ADD [IsPerishable] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112114723_AddProductExpiryDates'
)
BEGIN
    ALTER TABLE [Products] ADD [ManufacturedAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112114723_AddProductExpiryDates'
)
BEGIN
    ALTER TABLE [Products] ADD [UpdatedAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112114723_AddProductExpiryDates'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261112114723_AddProductExpiryDates', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112151021_AddDealOfWeek'
)
BEGIN
    ALTER TABLE [Products] ADD [DealEndDate] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112151021_AddDealOfWeek'
)
BEGIN
    ALTER TABLE [Products] ADD [DealPrice] decimal(18,2) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112151021_AddDealOfWeek'
)
BEGIN
    ALTER TABLE [Products] ADD [DealStartDate] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112151021_AddDealOfWeek'
)
BEGIN
    ALTER TABLE [Products] ADD [IsDealOfWeek] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112151021_AddDealOfWeek'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261112151021_AddDealOfWeek', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112160512_AddFeaturedProducts'
)
BEGIN
    ALTER TABLE [Products] ADD [FeaturedOrder] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112160512_AddFeaturedProducts'
)
BEGIN
    ALTER TABLE [Products] ADD [IsFeatured] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112160512_AddFeaturedProducts'
)
BEGIN
    CREATE INDEX [IX_Products_IsFeatured_FeaturedOrder_Id] ON [Products] ([IsFeatured], [FeaturedOrder], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112160512_AddFeaturedProducts'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261112160512_AddFeaturedProducts', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113043939_AddStorePickupAvailability'
)
BEGIN
    ALTER TABLE [StoreSettings] ADD [IsPickupEnabled] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113043939_AddStorePickupAvailability'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261113043939_AddStorePickupAvailability', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113071654_AddProductClassifications'
)
BEGIN
    ALTER TABLE [Products] ADD [ProductTypeId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113071654_AddProductClassifications'
)
BEGIN
    ALTER TABLE [Products] ADD [SubCategoryId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113071654_AddProductClassifications'
)
BEGIN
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113071654_AddProductClassifications'
)
BEGIN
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113071654_AddProductClassifications'
)
BEGIN
    CREATE INDEX [IX_Products_ProductTypeId] ON [Products] ([ProductTypeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113071654_AddProductClassifications'
)
BEGIN
    CREATE INDEX [IX_Products_SubCategoryId] ON [Products] ([SubCategoryId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113071654_AddProductClassifications'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductTypes_SubCategoryId_Slug] ON [ProductTypes] ([SubCategoryId], [Slug]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113071654_AddProductClassifications'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SubCategories_CategoryId_Slug] ON [SubCategories] ([CategoryId], [Slug]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113071654_AddProductClassifications'
)
BEGIN
    ALTER TABLE [Products] ADD CONSTRAINT [FK_Products_ProductTypes_ProductTypeId] FOREIGN KEY ([ProductTypeId]) REFERENCES [ProductTypes] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113071654_AddProductClassifications'
)
BEGIN
    ALTER TABLE [Products] ADD CONSTRAINT [FK_Products_SubCategories_SubCategoryId] FOREIGN KEY ([SubCategoryId]) REFERENCES [SubCategories] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113071654_AddProductClassifications'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261113071654_AddProductClassifications', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113081030_AddWishlistTable'
)
BEGIN
    CREATE TABLE [Wishlists] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [ProductId] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Wishlists] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Wishlists_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113081030_AddWishlistTable'
)
BEGIN
    CREATE INDEX [IX_Wishlists_ProductId] ON [Wishlists] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113081030_AddWishlistTable'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261113081030_AddWishlistTable', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113092912_AddCategoryDeliveryPolicies'
)
BEGIN
    ALTER TABLE [Orders] ADD [DeliveryOption] nvarchar(20) NOT NULL DEFAULT N'Standard';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113092912_AddCategoryDeliveryPolicies'
)
BEGIN
    UPDATE [Orders] SET [DeliveryOption] = 'Scheduled' WHERE [RequestedDeliveryAt] IS NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113092912_AddCategoryDeliveryPolicies'
)
BEGIN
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113092912_AddCategoryDeliveryPolicies'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_DeliveryPolicies_CategoryId] ON [DeliveryPolicies] ([CategoryId]) WHERE [CategoryId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113092912_AddCategoryDeliveryPolicies'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_DeliveryPolicies_ProductTypeId] ON [DeliveryPolicies] ([ProductTypeId]) WHERE [ProductTypeId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113092912_AddCategoryDeliveryPolicies'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_DeliveryPolicies_SubCategoryId] ON [DeliveryPolicies] ([SubCategoryId]) WHERE [SubCategoryId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113092912_AddCategoryDeliveryPolicies'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261113092912_AddCategoryDeliveryPolicies', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    ALTER TABLE [Products] ADD [BranchInventoryEnabled] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    ALTER TABLE [Orders] ADD [BranchAddress] nvarchar(200) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    ALTER TABLE [Orders] ADD [BranchCode] nvarchar(30) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    ALTER TABLE [Orders] ADD [BranchId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    ALTER TABLE [Orders] ADD [BranchName] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    ALTER TABLE [Orders] ADD [Fulfillment] nvarchar(20) NOT NULL DEFAULT N'Delivery';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    UPDATE [Orders] SET [Fulfillment] = 'Pickup' WHERE [CustomerNote] LIKE N'Checkout reference: %' AND CHARINDEX(CHAR(10) + N'Fulfillment: Pickup' + CHAR(10), [CustomerNote]) > 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    ALTER TABLE [OrderItems] ADD [BranchProductId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    CREATE TABLE [Branches] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(100) NOT NULL,
        [Code] nvarchar(30) NOT NULL,
        [City] nvarchar(100) NOT NULL,
        [Address] nvarchar(200) NOT NULL,
        [Phone] nvarchar(20) NULL,
        [IsActive] bit NOT NULL,
        [AllowPickup] bit NOT NULL,
        [AllowDelivery] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Branches] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    CREATE INDEX [IX_Orders_BranchId] ON [Orders] ([BranchId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    CREATE INDEX [IX_OrderItems_BranchProductId] ON [OrderItems] ([BranchProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Branches_Code] ON [Branches] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    CREATE UNIQUE INDEX [IX_BranchProducts_BranchId_ProductId] ON [BranchProducts] ([BranchId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    CREATE INDEX [IX_BranchProducts_ProductId] ON [BranchProducts] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    ALTER TABLE [OrderItems] ADD CONSTRAINT [FK_OrderItems_BranchProducts_BranchProductId] FOREIGN KEY ([BranchProductId]) REFERENCES [BranchProducts] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    ALTER TABLE [Orders] ADD CONSTRAINT [FK_Orders_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113101657_AddBranchInventory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261113101657_AddBranchInventory', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    ALTER TABLE [Branches] ADD [Latitude] decimal(10,7) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    ALTER TABLE [Branches] ADD [Longitude] decimal(10,7) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    ALTER TABLE [Branches] ADD [OpeningTime] time NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    ALTER TABLE [Branches] ADD [ClosingTime] time NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    ALTER TABLE [Addresses] ADD [Latitude] decimal(10,7) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    ALTER TABLE [Addresses] ADD [Longitude] decimal(10,7) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    ALTER TABLE [Orders] ADD [DeliveryDistanceKm] decimal(18,2) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    ALTER TABLE [Orders] ADD [DeliveryRuleId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    CREATE TABLE [BranchDeliveryRules] (
        [Id] int NOT NULL IDENTITY,
        [BranchId] int NOT NULL,
        [ServiceType] nvarchar(30) NOT NULL,
        [IsEnabled] bit NOT NULL DEFAULT CAST(1 AS bit),
        [PricingMethod] nvarchar(20) NOT NULL DEFAULT N'Flat',
        [FlatFee] decimal(18,2) NOT NULL DEFAULT 0.0,
        [BaseFee] decimal(18,2) NOT NULL DEFAULT 0.0,
        [FeePerKm] decimal(18,2) NOT NULL DEFAULT 0.0,
        [MaximumDistanceKm] decimal(18,2) NULL,
        [MinimumPreparationHours] int NOT NULL DEFAULT 0,
        [AvailableDays] int NOT NULL DEFAULT 127,
        [WindowStartMinute] int NOT NULL DEFAULT 540,
        [WindowEndMinute] int NOT NULL DEFAULT 1080,
        [SlotMinutes] int NOT NULL DEFAULT 60,
        [SameDayCutoffTime] time NULL,
        [MaxDailyOrders] int NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_BranchDeliveryRules] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_BranchDeliveryRules_Fees] CHECK ([FlatFee] >= 0 AND [BaseFee] >= 0 AND [FeePerKm] >= 0),
        CONSTRAINT [CK_BranchDeliveryRules_Preparation] CHECK ([MinimumPreparationHours] BETWEEN 0 AND 2160),
        CONSTRAINT [CK_BranchDeliveryRules_Window] CHECK ([AvailableDays] BETWEEN 0 AND 127 AND [WindowStartMinute] >= 0 AND [WindowEndMinute] <= 1440 AND [WindowEndMinute] > [WindowStartMinute] AND [SlotMinutes] BETWEEN 1 AND ([WindowEndMinute] - [WindowStartMinute])),
        CONSTRAINT [FK_BranchDeliveryRules_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    CREATE TABLE [BranchDeliveryZones] (
        [Id] int NOT NULL IDENTITY,
        [BranchDeliveryRuleId] int NOT NULL,
        [District] nvarchar(100) NOT NULL,
        [Town] nvarchar(100) NULL,
        [Fee] decimal(18,2) NOT NULL,
        [MaximumDistanceKm] decimal(18,2) NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_BranchDeliveryZones] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_BranchDeliveryZones_Fee] CHECK ([Fee] >= 0),
        CONSTRAINT [FK_BranchDeliveryZones_BranchDeliveryRules_BranchDeliveryRuleId] FOREIGN KEY ([BranchDeliveryRuleId]) REFERENCES [BranchDeliveryRules] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_BranchDeliveryRules_BranchId_ServiceType] ON [BranchDeliveryRules] ([BranchId], [ServiceType]) WHERE [IsDeleted] = 0');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    CREATE INDEX [IX_BranchDeliveryZones_BranchDeliveryRuleId] ON [BranchDeliveryZones] ([BranchDeliveryRuleId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    CREATE INDEX [IX_Orders_DeliveryRuleId] ON [Orders] ([DeliveryRuleId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    ALTER TABLE [Orders] ADD CONSTRAINT [FK_Orders_BranchDeliveryRules_DeliveryRuleId] FOREIGN KEY ([DeliveryRuleId]) REFERENCES [BranchDeliveryRules] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113123000_AddBranchDeliveryPricing'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261113123000_AddBranchDeliveryPricing', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113152849_AddBranchDistrict'
)
BEGIN
    ALTER TABLE [Branches] ADD [District] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113152849_AddBranchDistrict'
)
BEGIN
    UPDATE Branches SET District = LTRIM(RTRIM(City))
    WHERE LTRIM(RTRIM(City)) IN ('Ampara', 'Anuradhapura', 'Badulla', 'Batticaloa', 'Colombo', 'Galle', 'Gampaha', 'Hambantota', 'Jaffna', 'Kalutara', 'Kandy', 'Kegalle', 'Kilinochchi', 'Kurunegala', 'Mannar', 'Matale', 'Matara', 'Monaragala', 'Mullaitivu', 'Nuwara Eliya', 'Polonnaruwa', 'Puttalam', 'Ratnapura', 'Trincomalee', 'Vavuniya');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113152849_AddBranchDistrict'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261113152849_AddBranchDistrict', N'8.0.33');
END;
GO

COMMIT;
GO

