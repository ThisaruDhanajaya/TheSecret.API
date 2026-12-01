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
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [AiConversations] (
        [Id] int NOT NULL IDENTITY,
        [CustomerId] nvarchar(100) NOT NULL,
        [Mode] nvarchar(30) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [AssignedAgentId] nvarchar(100) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AiConversations] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [BrandStories] (
        [Id] int NOT NULL IDENTITY,
        [BrandId] int NULL,
        [Title] nvarchar(250) NOT NULL,
        [Description] nvarchar(max) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_BrandStories] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [CakeDesigns] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [CakeType] nvarchar(100) NOT NULL,
        [Size] nvarchar(100) NOT NULL,
        [Flavor] nvarchar(100) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [ImageUrl] nvarchar(500) NULL,
        [StartingPrice] decimal(18,2) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_CakeDesigns] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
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
        [UsedCount] int NOT NULL,
        [PerCustomerLimit] int NULL,
        [StartsAt] datetime2 NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Coupons] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [DeliveryStaff] (
        [Id] int NOT NULL IDENTITY,
        [FullName] nvarchar(100) NOT NULL,
        [Phone] nvarchar(20) NOT NULL,
        [Email] nvarchar(254) NULL,
        [VehicleNumber] nvarchar(50) NULL,
        [Notes] nvarchar(1000) NULL,
        [IsActive] bit NOT NULL,
        [IsDeleted] bit NOT NULL,
        [PhotoPath] nvarchar(100) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_DeliveryStaff] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [EmailLogs] (
        [Id] int NOT NULL IDENTITY,
        [RecipientEmail] nvarchar(max) NOT NULL,
        [Subject] nvarchar(max) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [ErrorMessage] nvarchar(max) NULL,
        [OrderId] int NULL,
        [CreatedAt] datetime2 NOT NULL,
        [SentAt] datetime2 NULL,
        CONSTRAINT [PK_EmailLogs] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [GiftBoxTemplates] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [BoxType] nvarchar(20) NOT NULL,
        [Description] nvarchar(max) NULL,
        [ImageUrl] nvarchar(max) NULL,
        [Budget] decimal(18,2) NOT NULL,
        [SellingPrice] decimal(18,2) NOT NULL,
        [MinItems] int NOT NULL,
        [MaxItems] int NOT NULL,
        [IsActive] bit NOT NULL,
        [AllowCustomization] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_GiftBoxTemplates] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [MarketingBanners] (
        [Id] int NOT NULL IDENTITY,
        [IsFullImage] bit NOT NULL,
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ProductContentSections] (
        [Id] int NOT NULL IDENTITY,
        [ProductId] int NOT NULL,
        [SectionType] nvarchar(60) NOT NULL,
        [Title] nvarchar(250) NULL,
        [Description] nvarchar(max) NULL,
        [ContentJson] nvarchar(max) NOT NULL,
        [ImageUrl] nvarchar(2048) NULL,
        [SortOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_ProductContentSections] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ProductSpecifications] (
        [Id] int NOT NULL IDENTITY,
        [ProductId] int NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Value] nvarchar(1000) NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_ProductSpecifications] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ReturnPolicies] (
        [Id] int NOT NULL IDENTITY,
        [Scope] int NOT NULL,
        [TargetId] int NOT NULL,
        [IsReturnable] bit NOT NULL,
        [ReturnDays] int NOT NULL,
        [AllowDamaged] bit NOT NULL,
        [AllowWrongItem] bit NOT NULL,
        [AllowDefective] bit NOT NULL,
        [AllowChangeOfMind] bit NOT NULL,
        [RequiresImages] bit NOT NULL,
        [RequiresPickup] bit NOT NULL,
        [AllowReplacement] bit NOT NULL,
        [AllowPartialRefund] bit NOT NULL,
        [PolicyDescription] nvarchar(max) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ReturnPolicies] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [RolePermissions] (
        [Id] int NOT NULL IDENTITY,
        [RoleName] nvarchar(50) NOT NULL,
        [PermissionKey] nvarchar(100) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_RolePermissions] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [StoreSettings] (
        [Id] int NOT NULL,
        [StoreName] nvarchar(150) NOT NULL,
        [Description] nvarchar(200) NULL,
        [City] nvarchar(150) NOT NULL,
        [Address] nvarchar(200) NULL,
        [ContactPhone] nvarchar(20) NULL,
        [WebsiteUrl] nvarchar(2048) NULL,
        [LogoUrl] nvarchar(2048) NULL,
        [PrimaryColor] nvarchar(7) NULL,
        [AccentColor] nvarchar(7) NULL,
        [ContactEmail] nvarchar(255) NULL,
        [DeliveryRadiusKm] decimal(18,2) NOT NULL,
        [BaseDeliveryFee] decimal(18,2) NOT NULL,
        [FeePerKm] decimal(18,2) NOT NULL,
        [Currency] nvarchar(3) NOT NULL,
        [OpeningTime] time NOT NULL,
        [ClosingTime] time NOT NULL,
        [IsAiChatEnabled] bit NOT NULL,
        [IsSupportChatEnabled] bit NOT NULL,
        [IsStoreOpen] bit NOT NULL,
        [IsDeliveryEnabled] bit NOT NULL,
        [IsPickupEnabled] bit NOT NULL,
        [PaymentConfigurationJson] nvarchar(max) NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_StoreSettings] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_StoreSettings_Singleton] CHECK ([Id] = 1)
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [SupportFaqs] (
        [Id] int NOT NULL IDENTITY,
        [Category] nvarchar(100) NOT NULL,
        [Question] nvarchar(500) NOT NULL,
        [Answer] nvarchar(4000) NOT NULL,
        [IsPublished] bit NOT NULL,
        [DisplayOrder] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_SupportFaqs] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] int NOT NULL IDENTITY,
        [FullName] nvarchar(100) NOT NULL,
        [Email] nvarchar(255) NOT NULL,
        [PhoneNumber] nvarchar(20) NULL,
        [DateOfBirth] date NULL,
        [PasswordHash] nvarchar(max) NOT NULL,
        [Role] nvarchar(20) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [NormalizedEmail] AS UPPER(LTRIM(RTRIM([Email]))) PERSISTED,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [Vendors] (
        [Id] int NOT NULL IDENTITY,
        [BusinessName] nvarchar(150) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [LogoUrl] nvarchar(2048) NULL,
        [BannerUrl] nvarchar(2048) NULL,
        [WebsiteUrl] nvarchar(2048) NULL,
        [ContactPerson] nvarchar(100) NULL,
        [Email] nvarchar(max) NOT NULL,
        [Phone] nvarchar(20) NOT NULL,
        [Address] nvarchar(250) NULL,
        [District] nvarchar(100) NULL,
        [VendorType] nvarchar(50) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Vendors] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [AiChatMessages] (
        [Id] int NOT NULL IDENTITY,
        [ConversationId] int NOT NULL,
        [SenderType] nvarchar(20) NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AiChatMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AiChatMessages_AiConversations_ConversationId] FOREIGN KEY ([ConversationId]) REFERENCES [AiConversations] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [BrandStorySlides] (
        [Id] int NOT NULL IDENTITY,
        [BrandStoryId] int NOT NULL,
        [ImageUrl] nvarchar(2048) NOT NULL,
        [Title] nvarchar(max) NULL,
        [Description] nvarchar(max) NULL,
        [LinkUrl] nvarchar(max) NULL,
        [SortOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_BrandStorySlides] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_BrandStorySlides_BrandStories_BrandStoryId] FOREIGN KEY ([BrandStoryId]) REFERENCES [BrandStories] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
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
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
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
        [Latitude] decimal(10,7) NULL,
        [Longitude] decimal(10,7) NULL,
        [IsDefault] bit NOT NULL,
        CONSTRAINT [PK_Addresses] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Addresses_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [Carts] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [SessionVersion] nvarchar(32) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Carts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Carts_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ChatMessages] (
        [Id] int NOT NULL IDENTITY,
        [CustomerId] int NOT NULL,
        [SenderId] int NOT NULL,
        [Message] nvarchar(4000) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ChatMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ChatMessages_Users_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ChatMessages_Users_SenderId] FOREIGN KEY ([SenderId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [PermissionAuditLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [RoleName] nvarchar(50) NOT NULL,
        [Action] nvarchar(30) NOT NULL,
        [Details] nvarchar(2000) NOT NULL,
        [ChangedByUserId] int NOT NULL,
        [ChangedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_PermissionAuditLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PermissionAuditLogs_Users_ChangedByUserId] FOREIGN KEY ([ChangedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [StaffMessages] (
        [Id] int NOT NULL IDENTITY,
        [SenderId] int NOT NULL,
        [RecipientId] int NOT NULL,
        [Message] nvarchar(4000) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_StaffMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StaffMessages_Users_RecipientId] FOREIGN KEY ([RecipientId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StaffMessages_Users_SenderId] FOREIGN KEY ([SenderId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [StoreFollows] (
        [Id] int NOT NULL IDENTITY,
        [StoreId] int NOT NULL,
        [UserId] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_StoreFollows] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StoreFollows_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [VendorBranches] (
        [Id] int NOT NULL IDENTITY,
        [VendorId] int NOT NULL,
        [BranchId] int NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_VendorBranches] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_VendorBranches_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_VendorBranches_Vendors_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [Vendors] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [VendorUserAccesses] (
        [Id] int NOT NULL IDENTITY,
        [VendorId] int NOT NULL,
        [UserId] int NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_VendorUserAccesses] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_VendorUserAccesses_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_VendorUserAccesses_Vendors_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [Vendors] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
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
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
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
        [CodFee] decimal(18,2) NOT NULL,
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [CatalogAttribute] (
        [Id] int NOT NULL IDENTITY,
        [CategoryId] int NOT NULL,
        [SubCategoryId] int NULL,
        [ProductTypeId] int NULL,
        [Name] nvarchar(60) NOT NULL,
        [ValuesJson] nvarchar(max) NOT NULL,
        [UseForVariants] bit NOT NULL,
        [IsFilterable] bit NOT NULL,
        [IsActive] bit NOT NULL,
        [DisplayOrder] int NOT NULL,
        CONSTRAINT [PK_CatalogAttribute] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CatalogAttribute_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CatalogAttribute_ProductTypes_ProductTypeId] FOREIGN KEY ([ProductTypeId]) REFERENCES [ProductTypes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CatalogAttribute_SubCategories_SubCategoryId] FOREIGN KEY ([SubCategoryId]) REFERENCES [SubCategories] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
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
        [StandardMinDeliveryDays] int NULL,
        [StandardMaxDeliveryDays] int NULL,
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
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [Products] (
        [Id] int NOT NULL IDENTITY,
        [SellerVendorId] int NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [Price] decimal(18,2) NOT NULL,
        [StockQuantity] int NOT NULL,
        [BranchInventoryEnabled] bit NOT NULL,
        [CategoryId] int NULL,
        [SubCategoryId] int NULL,
        [ProductTypeId] int NULL,
        [SKU] nvarchar(50) NULL,
        [HasVariants] bit NOT NULL,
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
        CONSTRAINT [FK_Products_SubCategories_SubCategoryId] FOREIGN KEY ([SubCategoryId]) REFERENCES [SubCategories] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Products_Vendors_SellerVendorId] FOREIGN KEY ([SellerVendorId]) REFERENCES [Vendors] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [CakeRequests] (
        [Id] int NOT NULL IDENTITY,
        [CustomerId] int NOT NULL,
        [CakeDesignId] int NULL,
        [DesignName] nvarchar(150) NULL,
        [CakeType] nvarchar(100) NOT NULL,
        [StartingPrice] decimal(18,2) NULL,
        [OrderId] int NULL,
        [Size] nvarchar(100) NOT NULL,
        [Flavor] nvarchar(100) NOT NULL,
        [Message] nvarchar(500) NULL,
        [ContactNumber] nvarchar(30) NOT NULL,
        [DeliveryDate] datetime2 NOT NULL,
        [ReferenceImagesJson] nvarchar(max) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [QuotedPrice] decimal(18,2) NULL,
        [AdminNotes] nvarchar(2000) NULL,
        [ReviewedById] int NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_CakeRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CakeRequests_CakeDesigns_CakeDesignId] FOREIGN KEY ([CakeDesignId]) REFERENCES [CakeDesigns] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CakeRequests_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CakeRequests_Users_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CakeRequests_Users_ReviewedById] FOREIGN KEY ([ReviewedById]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [CalendarEvents] (
        [Id] int NOT NULL IDENTITY,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [StartAt] datetime2 NOT NULL,
        [EndAt] datetime2 NOT NULL,
        [IsAllDay] bit NOT NULL,
        [Category] nvarchar(30) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [Color] nvarchar(7) NOT NULL,
        [OrderId] int NULL,
        [VendorId] int NULL,
        [BranchId] int NULL,
        [CreatedByUserId] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_CalendarEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CalendarEvents_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CalendarEvents_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CalendarEvents_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CalendarEvents_Vendors_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [Vendors] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [CustomerReturnRequests] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [OrderId] int NOT NULL,
        [Reason] nvarchar(2000) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CustomerReturnRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomerReturnRequests_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CustomerReturnRequests_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [CustomGiftBoxes] (
        [Id] int NOT NULL IDENTITY,
        [OrderId] int NULL,
        [AdminNotes] nvarchar(2000) NULL,
        [GiftBoxTemplateId] int NOT NULL,
        [CustomerId] nvarchar(30) NOT NULL,
        [Budget] decimal(18,2) NOT NULL,
        [SellingPrice] decimal(18,2) NOT NULL,
        [SelectedTotal] decimal(18,2) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [GiftMessage] nvarchar(max) NULL,
        [RecipientName] nvarchar(max) NULL,
        [RecipientPhone] nvarchar(max) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CustomGiftBoxes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomGiftBoxes_GiftBoxTemplates_GiftBoxTemplateId] FOREIGN KEY ([GiftBoxTemplateId]) REFERENCES [GiftBoxTemplates] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CustomGiftBoxes_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [Deliveries] (
        [Id] int NOT NULL IDENTITY,
        [OrderId] int NOT NULL,
        [DeliveryStaffId] int NULL,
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
        CONSTRAINT [FK_Deliveries_DeliveryStaff_DeliveryStaffId] FOREIGN KEY ([DeliveryStaffId]) REFERENCES [DeliveryStaff] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Deliveries_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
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
        [BillingName] nvarchar(150) NULL,
        [BillingEmail] nvarchar(255) NULL,
        CONSTRAINT [PK_Payments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Payments_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ProductReturns] (
        [Id] int NOT NULL IDENTITY,
        [ReturnNumber] nvarchar(30) NOT NULL,
        [OrderId] int NOT NULL,
        [CustomerId] nvarchar(max) NOT NULL,
        [Reason] int NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [Status] int NOT NULL,
        [Resolution] int NOT NULL,
        [RefundStatus] int NOT NULL,
        [RefundAmount] decimal(18,2) NOT NULL,
        [AdminNotes] nvarchar(max) NULL,
        [RejectionReason] nvarchar(max) NULL,
        [ReviewedBy] nvarchar(max) NULL,
        [PickupAddress] nvarchar(max) NULL,
        [DeliveryPersonId] nvarchar(max) NULL,
        [PickupScheduledAt] datetime2 NULL,
        [CollectedAt] datetime2 NULL,
        [DeliveredAt] datetime2 NULL,
        [ReviewedAt] datetime2 NULL,
        [InspectedAt] datetime2 NULL,
        [CompletedAt] datetime2 NULL,
        [InspectionNotes] nvarchar(max) NULL,
        [RefundReference] nvarchar(max) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [IsDeleted] bit NOT NULL,
        CONSTRAINT [PK_ProductReturns] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProductReturns_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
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
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [CartItems] (
        [Id] int NOT NULL IDENTITY,
        [CartId] int NOT NULL,
        [ProductId] int NOT NULL,
        [ProductVariantId] int NULL,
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
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [GiftBoxAllowedProducts] (
        [Id] int NOT NULL IDENTITY,
        [GiftBoxTemplateId] int NOT NULL,
        [ProductId] int NOT NULL,
        CONSTRAINT [PK_GiftBoxAllowedProducts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_GiftBoxAllowedProducts_GiftBoxTemplates_GiftBoxTemplateId] FOREIGN KEY ([GiftBoxTemplateId]) REFERENCES [GiftBoxTemplates] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_GiftBoxAllowedProducts_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [GiftBoxDefaultItem] (
        [Id] int NOT NULL IDENTITY,
        [GiftBoxTemplateId] int NOT NULL,
        [ProductId] int NOT NULL,
        [Quantity] int NOT NULL,
        CONSTRAINT [PK_GiftBoxDefaultItem] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_GiftBoxDefaultItem_GiftBoxTemplates_GiftBoxTemplateId] FOREIGN KEY ([GiftBoxTemplateId]) REFERENCES [GiftBoxTemplates] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_GiftBoxDefaultItem_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ProductAttributeValue] (
        [Id] int NOT NULL IDENTITY,
        [ProductId] int NOT NULL,
        [AttributeId] int NOT NULL,
        [Value] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_ProductAttributeValue] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProductAttributeValue_CatalogAttribute_AttributeId] FOREIGN KEY ([AttributeId]) REFERENCES [CatalogAttribute] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProductAttributeValue_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ProductMedia] (
        [Id] int NOT NULL IDENTITY,
        [ProductId] int NOT NULL,
        [MediaType] nvarchar(20) NOT NULL,
        [Url] nvarchar(2048) NOT NULL,
        [ThumbnailUrl] nvarchar(2048) NULL,
        [AltText] nvarchar(300) NULL,
        [Title] nvarchar(200) NULL,
        [IsPrimary] bit NOT NULL,
        [IsActive] bit NOT NULL,
        [SortOrder] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ProductMedia] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProductMedia_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ProductOptions] (
        [Id] int NOT NULL IDENTITY,
        [ProductId] int NOT NULL,
        [Name] nvarchar(60) NOT NULL,
        [IsRequired] bit NOT NULL,
        [DisplayOrder] int NOT NULL,
        CONSTRAINT [PK_ProductOptions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProductOptions_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ProductQuestions] (
        [Id] int NOT NULL IDENTITY,
        [ProductId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [Question] nvarchar(1000) NOT NULL,
        [Answer] nvarchar(4000) NULL,
        [IsPublished] bit NOT NULL,
        [AnsweredById] int NULL,
        [CreatedAt] datetime2 NOT NULL,
        [AnsweredAt] datetime2 NULL,
        CONSTRAINT [PK_ProductQuestions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProductQuestions_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProductQuestions_Users_AnsweredById] FOREIGN KEY ([AnsweredById]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProductQuestions_Users_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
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
        [Images] nvarchar(max) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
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
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ProductVariants] (
        [Id] int NOT NULL IDENTITY,
        [ProductId] int NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [PriceAdjustment] decimal(18,2) NOT NULL,
        [SKU] nvarchar(100) NOT NULL,
        [CombinationKey] nvarchar(500) NOT NULL,
        [Price] decimal(18,2) NOT NULL,
        [CompareAtPrice] decimal(18,2) NULL,
        [StockQuantity] int NOT NULL,
        [UpdatedAt] datetime2 NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_ProductVariants] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProductVariants_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ProductVideos] (
        [Id] int NOT NULL IDENTITY,
        [ProductId] int NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(max) NULL,
        [VideoUrl] nvarchar(2048) NOT NULL,
        [ThumbnailUrl] nvarchar(2048) NULL,
        [VideoType] nvarchar(30) NOT NULL,
        [DurationSeconds] int NULL,
        [SortOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_ProductVideos] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProductVideos_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [VendorProducts] (
        [Id] int NOT NULL IDENTITY,
        [VendorId] int NOT NULL,
        [ProductId] int NOT NULL,
        [PurchasePrice] decimal(18,2) NOT NULL,
        [IsAvailable] bit NOT NULL,
        [LeadTimeDays] int NULL,
        CONSTRAINT [PK_VendorProducts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_VendorProducts_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_VendorProducts_Vendors_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [Vendors] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [Wishlists] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [ProductId] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Wishlists] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Wishlists_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Wishlists_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [CustomGiftBoxItems] (
        [Id] int NOT NULL IDENTITY,
        [CustomGiftBoxId] int NOT NULL,
        [ProductId] int NOT NULL,
        [Quantity] int NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_CustomGiftBoxItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomGiftBoxItems_CustomGiftBoxes_CustomGiftBoxId] FOREIGN KEY ([CustomGiftBoxId]) REFERENCES [CustomGiftBoxes] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_CustomGiftBoxItems_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [TodoTasks] (
        [Id] int NOT NULL IDENTITY,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(3000) NULL,
        [Status] nvarchar(20) NOT NULL,
        [Priority] nvarchar(20) NOT NULL,
        [StartAt] datetime2 NULL,
        [DueAt] datetime2 NULL,
        [CompletedAt] datetime2 NULL,
        [AssignedToUserId] int NULL,
        [OrderId] int NULL,
        [DeliveryId] int NULL,
        [VendorId] int NULL,
        [BranchId] int NULL,
        [CreatedByUserId] int NOT NULL,
        [IsDeleted] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_TodoTasks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TodoTasks_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TodoTasks_Deliveries_DeliveryId] FOREIGN KEY ([DeliveryId]) REFERENCES [Deliveries] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TodoTasks_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TodoTasks_Users_AssignedToUserId] FOREIGN KEY ([AssignedToUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TodoTasks_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TodoTasks_Vendors_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [Vendors] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [BankTransferClaims] (
        [Id] int NOT NULL IDENTITY,
        [PaymentId] int NOT NULL,
        [CustomerReference] nvarchar(150) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [VerifiedTransactionId] nvarchar(150) NULL,
        [AdminNote] nvarchar(1000) NULL,
        [ReviewedByUserId] int NULL,
        [SubmittedAt] datetime2 NOT NULL,
        [ReviewedAt] datetime2 NULL,
        [SenderName] nvarchar(150) NULL,
        [TransferDate] datetime2 NULL,
        [CustomerNote] nvarchar(500) NULL,
        [ProofFileName] nvarchar(200) NULL,
        [ProofContentType] nvarchar(50) NULL,
        [ProofContent] varbinary(max) NULL,
        CONSTRAINT [PK_BankTransferClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_BankTransferClaims_Payments_PaymentId] FOREIGN KEY ([PaymentId]) REFERENCES [Payments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BankTransferClaims_Users_ReviewedByUserId] FOREIGN KEY ([ReviewedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [CodCollections] (
        [Id] int NOT NULL IDENTITY,
        [PaymentId] int NOT NULL,
        [CollectedAmount] decimal(18,2) NOT NULL,
        [CollectedByUserId] int NOT NULL,
        [Note] nvarchar(1000) NULL,
        [CollectedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CodCollections] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CodCollections_Payments_PaymentId] FOREIGN KEY ([PaymentId]) REFERENCES [Payments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CodCollections_Users_CollectedByUserId] FOREIGN KEY ([CollectedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ReturnStatusHistories] (
        [Id] int NOT NULL IDENTITY,
        [ProductReturnId] int NOT NULL,
        [FromStatus] int NULL,
        [ToStatus] int NOT NULL,
        [ChangedBy] nvarchar(max) NOT NULL,
        [Notes] nvarchar(max) NULL,
        [ChangedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ReturnStatusHistories] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ReturnStatusHistories_ProductReturns_ProductReturnId] FOREIGN KEY ([ProductReturnId]) REFERENCES [ProductReturns] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [OrderItems] (
        [Id] int NOT NULL IDENTITY,
        [OrderId] int NOT NULL,
        [ProductId] int NOT NULL,
        [SellerVendorId] int NULL,
        [ProductVariantId] int NULL,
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
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ProductOptionValues] (
        [Id] int NOT NULL IDENTITY,
        [ProductOptionId] int NOT NULL,
        [Value] nvarchar(100) NOT NULL,
        [ColorHex] nvarchar(20) NULL,
        [ImageUrl] nvarchar(max) NULL,
        [DisplayOrder] int NOT NULL,
        CONSTRAINT [PK_ProductOptionValues] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProductOptionValues_ProductOptions_ProductOptionId] FOREIGN KEY ([ProductOptionId]) REFERENCES [ProductOptions] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ProductVariantImages] (
        [Id] int NOT NULL IDENTITY,
        [ProductVariantId] int NOT NULL,
        [ImageUrl] nvarchar(2048) NOT NULL,
        [IsPrimary] bit NOT NULL,
        [DisplayOrder] int NOT NULL,
        CONSTRAINT [PK_ProductVariantImages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProductVariantImages_ProductVariants_ProductVariantId] FOREIGN KEY ([ProductVariantId]) REFERENCES [ProductVariants] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [OrderQuestions] (
        [Id] int NOT NULL IDENTITY,
        [OrderId] int NOT NULL,
        [OrderItemId] int NULL,
        [CustomerId] int NOT NULL,
        [Question] nvarchar(2000) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [AssignedVendorId] int NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_OrderQuestions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OrderQuestions_OrderItems_OrderItemId] FOREIGN KEY ([OrderItemId]) REFERENCES [OrderItems] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_OrderQuestions_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_OrderQuestions_Users_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_OrderQuestions_Vendors_AssignedVendorId] FOREIGN KEY ([AssignedVendorId]) REFERENCES [Vendors] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ReturnItems] (
        [Id] int NOT NULL IDENTITY,
        [ProductReturnId] int NOT NULL,
        [OrderItemId] int NOT NULL,
        [ProductId] int NOT NULL,
        [ProductName] nvarchar(max) NOT NULL,
        [Quantity] int NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        [AllowsReplacement] bit NOT NULL,
        [AllowsPartialRefund] bit NOT NULL,
        [RequiresPickup] bit NOT NULL,
        [AllowedReturnDays] int NOT NULL,
        [ConditionNotes] nvarchar(max) NULL,
        [EvidenceImagesJson] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_ReturnItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ReturnItems_OrderItems_OrderItemId] FOREIGN KEY ([OrderItemId]) REFERENCES [OrderItems] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReturnItems_ProductReturns_ProductReturnId] FOREIGN KEY ([ProductReturnId]) REFERENCES [ProductReturns] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [ProductVariantValues] (
        [ProductVariantId] int NOT NULL,
        [ProductOptionValueId] int NOT NULL,
        CONSTRAINT [PK_ProductVariantValues] PRIMARY KEY ([ProductVariantId], [ProductOptionValueId]),
        CONSTRAINT [FK_ProductVariantValues_ProductOptionValues_ProductOptionValueId] FOREIGN KEY ([ProductOptionValueId]) REFERENCES [ProductOptionValues] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProductVariantValues_ProductVariants_ProductVariantId] FOREIGN KEY ([ProductVariantId]) REFERENCES [ProductVariants] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE TABLE [OrderQuestionReplies] (
        [Id] int NOT NULL IDENTITY,
        [OrderQuestionId] int NOT NULL,
        [SenderId] int NOT NULL,
        [SenderRole] nvarchar(20) NOT NULL,
        [IsInternal] bit NOT NULL,
        [Message] nvarchar(4000) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_OrderQuestionReplies] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OrderQuestionReplies_OrderQuestions_OrderQuestionId] FOREIGN KEY ([OrderQuestionId]) REFERENCES [OrderQuestions] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_OrderQuestionReplies_Users_SenderId] FOREIGN KEY ([SenderId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Addresses_OneDefault] ON [Addresses] ([UserId]) WHERE [IsDefault] = 1');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AiChatMessages_ConversationId_Id] ON [AiChatMessages] ([ConversationId], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AiConversations_CustomerId] ON [AiConversations] ([CustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AiConversations_CustomerId_Id] ON [AiConversations] ([CustomerId], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_BankTransferClaims_PaymentId] ON [BankTransferClaims] ([PaymentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BankTransferClaims_ReviewedByUserId] ON [BankTransferClaims] ([ReviewedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_BankTransferClaims_VerifiedTransactionId] ON [BankTransferClaims] ([VerifiedTransactionId]) WHERE [VerifiedTransactionId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_BranchDeliveryRules_BranchId_ServiceType] ON [BranchDeliveryRules] ([BranchId], [ServiceType]) WHERE [IsDeleted] = 0');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BranchDeliveryZones_BranchDeliveryRuleId] ON [BranchDeliveryZones] ([BranchDeliveryRuleId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Branches_Code] ON [Branches] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_BranchProducts_BranchId_ProductId] ON [BranchProducts] ([BranchId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BranchProducts_ProductId] ON [BranchProducts] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BrandStorySlides_BrandStoryId] ON [BrandStorySlides] ([BrandStoryId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CakeRequests_CakeDesignId] ON [CakeRequests] ([CakeDesignId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CakeRequests_CustomerId_Id] ON [CakeRequests] ([CustomerId], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CakeRequests_OrderId] ON [CakeRequests] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CakeRequests_ReviewedById] ON [CakeRequests] ([ReviewedById]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CalendarEvents_BranchId] ON [CalendarEvents] ([BranchId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CalendarEvents_CreatedByUserId] ON [CalendarEvents] ([CreatedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CalendarEvents_EndAt] ON [CalendarEvents] ([EndAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CalendarEvents_OrderId] ON [CalendarEvents] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CalendarEvents_StartAt] ON [CalendarEvents] ([StartAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CalendarEvents_VendorId] ON [CalendarEvents] ([VendorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CartItems_CartId_ProductId_ProductVariantId] ON [CartItems] ([CartId], [ProductId], [ProductVariantId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CartItems_ProductId] ON [CartItems] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Carts_UserId] ON [Carts] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CatalogAttribute_CategoryId] ON [CatalogAttribute] ([CategoryId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CatalogAttribute_ProductTypeId] ON [CatalogAttribute] ([ProductTypeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CatalogAttribute_SubCategoryId] ON [CatalogAttribute] ([SubCategoryId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ChatMessages_CustomerId_Id] ON [ChatMessages] ([CustomerId], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ChatMessages_SenderId] ON [ChatMessages] ([SenderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CodCollections_CollectedByUserId] ON [CodCollections] ([CollectedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CodCollections_PaymentId] ON [CodCollections] ([PaymentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CouponRedemptions_CouponId_UserId] ON [CouponRedemptions] ([CouponId], [UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CouponRedemptions_OrderId] ON [CouponRedemptions] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Coupons_Code] ON [Coupons] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CustomerReturnRequests_OrderId] ON [CustomerReturnRequests] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CustomerReturnRequests_UserId_Id] ON [CustomerReturnRequests] ([UserId], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CustomGiftBoxes_CustomerId] ON [CustomGiftBoxes] ([CustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CustomGiftBoxes_CustomerId_Id] ON [CustomGiftBoxes] ([CustomerId], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CustomGiftBoxes_GiftBoxTemplateId] ON [CustomGiftBoxes] ([GiftBoxTemplateId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CustomGiftBoxes_OrderId] ON [CustomGiftBoxes] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CustomGiftBoxItems_CustomGiftBoxId_ProductId] ON [CustomGiftBoxItems] ([CustomGiftBoxId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CustomGiftBoxItems_ProductId] ON [CustomGiftBoxItems] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Deliveries_DeliveryStaffId] ON [Deliveries] ([DeliveryStaffId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Deliveries_OrderId] ON [Deliveries] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_DeliveryPolicies_CategoryId] ON [DeliveryPolicies] ([CategoryId]) WHERE [CategoryId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_DeliveryPolicies_ProductTypeId] ON [DeliveryPolicies] ([ProductTypeId]) WHERE [ProductTypeId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_DeliveryPolicies_SubCategoryId] ON [DeliveryPolicies] ([SubCategoryId]) WHERE [SubCategoryId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GiftBoxAllowedProducts_GiftBoxTemplateId_ProductId] ON [GiftBoxAllowedProducts] ([GiftBoxTemplateId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_GiftBoxAllowedProducts_ProductId] ON [GiftBoxAllowedProducts] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GiftBoxDefaultItem_GiftBoxTemplateId_ProductId] ON [GiftBoxDefaultItem] ([GiftBoxTemplateId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_GiftBoxDefaultItem_ProductId] ON [GiftBoxDefaultItem] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_MarketingBanners_Position_IsActive_DisplayOrder_Id] ON [MarketingBanners] ([Position], [IsActive], [DisplayOrder], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Notifications_UserId_IsRead_CreatedAt_Id] ON [Notifications] ([UserId], [IsRead], [CreatedAt], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderItems_BranchProductId] ON [OrderItems] ([BranchProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderItems_OrderId] ON [OrderItems] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderItems_ProductId] ON [OrderItems] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderItems_SellerVendorId] ON [OrderItems] ([SellerVendorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderQuestionReplies_OrderQuestionId_CreatedAt] ON [OrderQuestionReplies] ([OrderQuestionId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderQuestionReplies_SenderId] ON [OrderQuestionReplies] ([SenderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderQuestions_AssignedVendorId] ON [OrderQuestions] ([AssignedVendorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderQuestions_CustomerId] ON [OrderQuestions] ([CustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderQuestions_OrderId_CreatedAt] ON [OrderQuestions] ([OrderId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OrderQuestions_OrderItemId] ON [OrderQuestions] ([OrderItemId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Orders_AddressId] ON [Orders] ([AddressId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Orders_BranchId] ON [Orders] ([BranchId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Orders_DeliveryRuleId] ON [Orders] ([DeliveryRuleId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Orders_UserId] ON [Orders] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Payments_OrderId] ON [Payments] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Payments_Provider_TransactionReference] ON [Payments] ([Provider], [TransactionReference]) WHERE [Provider] = N''PayHere'' AND [TransactionReference] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PermissionAuditLogs_ChangedAt] ON [PermissionAuditLogs] ([ChangedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PermissionAuditLogs_ChangedByUserId] ON [PermissionAuditLogs] ([ChangedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProductAttributeValue_AttributeId] ON [ProductAttributeValue] ([AttributeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductAttributeValue_ProductId_AttributeId] ON [ProductAttributeValue] ([ProductId], [AttributeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProductContentSections_ProductId_SortOrder] ON [ProductContentSections] ([ProductId], [SortOrder]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ProductImages_OnePrimary] ON [ProductImages] ([ProductId]) WHERE [IsPrimary] = 1');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProductMedia_ProductId_SortOrder] ON [ProductMedia] ([ProductId], [SortOrder]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductOptions_ProductId_Name] ON [ProductOptions] ([ProductId], [Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductOptionValues_ProductOptionId_Value] ON [ProductOptionValues] ([ProductOptionId], [Value]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProductQuestions_AnsweredById] ON [ProductQuestions] ([AnsweredById]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProductQuestions_CustomerId_Id] ON [ProductQuestions] ([CustomerId], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProductQuestions_ProductId_Id] ON [ProductQuestions] ([ProductId], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProductReturns_OrderId] ON [ProductReturns] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductReturns_ReturnNumber] ON [ProductReturns] ([ReturnNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProductReviews_OrderId] ON [ProductReviews] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProductReviews_ProductId] ON [ProductReviews] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductReviews_UserId_OrderId_ProductId] ON [ProductReviews] ([UserId], [OrderId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Products_CategoryId] ON [Products] ([CategoryId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Products_IsFeatured_FeaturedOrder_Id] ON [Products] ([IsFeatured], [FeaturedOrder], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Products_ProductTypeId] ON [Products] ([ProductTypeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Products_SellerVendorId] ON [Products] ([SellerVendorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Products_SKU] ON [Products] ([SKU]) WHERE [SKU] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Products_SubCategoryId] ON [Products] ([SubCategoryId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProductSpecifications_ProductId_SortOrder] ON [ProductSpecifications] ([ProductId], [SortOrder]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductTypes_SubCategoryId_Slug] ON [ProductTypes] ([SubCategoryId], [Slug]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProductVariantImages_ProductVariantId] ON [ProductVariantImages] ([ProductVariantId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductVariants_ProductId_CombinationKey] ON [ProductVariants] ([ProductId], [CombinationKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductVariants_SKU] ON [ProductVariants] ([SKU]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProductVariantValues_ProductOptionValueId] ON [ProductVariantValues] ([ProductOptionValueId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProductVideos_ProductId_SortOrder] ON [ProductVideos] ([ProductId], [SortOrder]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ReturnItems_OrderItemId] ON [ReturnItems] ([OrderItemId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ReturnItems_ProductReturnId] ON [ReturnItems] ([ProductReturnId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ReturnPolicies_Scope_TargetId] ON [ReturnPolicies] ([Scope], [TargetId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ReturnStatusHistories_ProductReturnId] ON [ReturnStatusHistories] ([ProductReturnId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_RolePermissions_RoleName_PermissionKey] ON [RolePermissions] ([RoleName], [PermissionKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_StaffMessages_RecipientId_SenderId_Id] ON [StaffMessages] ([RecipientId], [SenderId], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_StaffMessages_SenderId_RecipientId_Id] ON [StaffMessages] ([SenderId], [RecipientId], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StoreFollows_StoreId_UserId] ON [StoreFollows] ([StoreId], [UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_StoreFollows_UserId] ON [StoreFollows] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SubCategories_CategoryId_Slug] ON [SubCategories] ([CategoryId], [Slug]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SupportFaqs_IsPublished_DisplayOrder] ON [SupportFaqs] ([IsPublished], [DisplayOrder]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TodoTasks_AssignedToUserId] ON [TodoTasks] ([AssignedToUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TodoTasks_BranchId] ON [TodoTasks] ([BranchId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TodoTasks_CreatedByUserId] ON [TodoTasks] ([CreatedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TodoTasks_DeliveryId] ON [TodoTasks] ([DeliveryId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TodoTasks_IsDeleted_Status_DueAt] ON [TodoTasks] ([IsDeleted], [Status], [DueAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TodoTasks_OrderId] ON [TodoTasks] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TodoTasks_VendorId] ON [TodoTasks] ([VendorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_NormalizedEmail] ON [Users] ([NormalizedEmail]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_VendorBranches_BranchId] ON [VendorBranches] ([BranchId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_VendorBranches_VendorId_BranchId] ON [VendorBranches] ([VendorId], [BranchId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_VendorProducts_ProductId] ON [VendorProducts] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_VendorProducts_VendorId_ProductId] ON [VendorProducts] ([VendorId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_VendorUserAccesses_UserId] ON [VendorUserAccesses] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_VendorUserAccesses_VendorId_UserId] ON [VendorUserAccesses] ([VendorId], [UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Wishlists_ProductId] ON [Wishlists] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Wishlists_UserId_ProductId] ON [Wishlists] ([UserId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126105927_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126105927_InitialCreate', N'8.0.33');
END;
GO

COMMIT;
GO

