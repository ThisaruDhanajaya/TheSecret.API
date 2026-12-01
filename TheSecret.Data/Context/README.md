# SQL Server

`ApplicationDbContext` contains `Orders`, `OrderItems`, `Payments`, `Deliveries`,
`Categories`, `ProductImages`, `Notifications`, `Coupons`, `CouponRedemptions`,
`Carts`, `CartItems`, `MarketingBanners`, `StoreSettings`, and `ProductReviews`.
It also maps `Users`,
`Addresses`, and `Products` because the orders have foreign keys to those entities.
Order amounts, item amounts, payment amounts, and product prices use `decimal(18,2)`.
Notifications are scoped to the persistent SQL user ID; see
[NOTIFICATIONS.md](../NOTIFICATIONS.md) for endpoints and identity lifetime.
Coupon CRUD and validation use SQL product prices and carts; see
[COUPONS.md](../COUPONS.md) for the preview API and remaining checkout integration.
Marketing banners use the scoped marketing service; see [MARKETING.md](../MARKETING.md).

Store settings use one row with explicit `Id = 1` (not an identity column).
`AddStoreSettings` creates that table, a singleton check constraint, and explicit
`decimal(18,2)` mappings for the delivery radius and fees. There is no seed row:
the first Admin `PUT /api/admin/settings` creates the settings. Before that,
`GET /api/admin/settings` and `PATCH /api/admin/settings/status` return 404.
The existing `StoreSettingsService` is scoped; all settings endpoints require Admin.

Product reviews have a unique `(UserId, OrderId, ProductId)` index and require a
delivered order belonging to the SQL user. See [REVIEWS.md](../REVIEWS.md) for
endpoints and moderation. Restarting the API does not change business record ownership.
Deleting an order cascades to its items; deleting referenced users, addresses, or
products is restricted.

Each payment belongs to one order through `OrderId`; an order can have multiple
payments. Deleting an order with payment records is restricted. The payment
schema contains an amount, status, and UTC creation time. `PaymentService` now
records COD/Card intents; a verified external Card gateway remains separate.

The `AddPayments` migration also includes the existing Order and OrderItem fields
added since `InitialOrders`, bringing the database in sync with the current models.

Each delivery belongs to one order through `OrderId`. A unique index on `OrderId`
allows at most one delivery per order; an order can exist without a delivery.
Deleting an order with a delivery record is restricted. The `AddDeliveries`
migration creates this table and relationship. The starter delivery model contains
only `Id`, `OrderId`, and the `Order` navigation.
`AddDeliveries` also includes the pending Payment fields `Currency`, `Method`,
`PaidAt`, `Provider`, and `TransactionReference` from the current model.

Categories have many products through the nullable `Products.CategoryId` foreign
key. Existing products remain uncategorized; deleting a referenced category is
restricted. `CategoryService` is scoped and persists category CRUD operations
through `ApplicationDbContext`. Its delete operation returns false for missing
categories or categories referenced by products. No category controller is added
by this registration.

The `AddCategories` migration creates `Categories`, adds `Products.CategoryId`,
and includes the pending fields already present on the Delivery model.

Products have many images through `Product.Images` and `ProductImage.ProductId`.
The `AddProductImages` migration creates `ProductImages` with an indexed, required
foreign key to `Products`. Deleting a product cascades to its images, following
the EF Core default for this required relationship.
This migration also includes the pending Category fields `CreatedAt`,
`DisplayOrder`, `ImageUrl`, and `Slug` already present in the model.

The Order and OrderItem files were empty when this schema was added. The starter
schema contains a user, address, status, total amount, and creation time on each
order; each item has a product, quantity, and unit price. An order service must
calculate totals and verify that the selected address belongs to the ordering
user before saving. The SQL-backed `OrderService` now implements these checks,
stock reservation, cancellation and cart checkout in a transaction.

`appsettings.json` selects `localhost\SQLEXPRESS` and database `TheSecretDB`
using Windows authentication. Development inherits this connection instead of
overriding it with LocalDB. Override `ConnectionStrings__DefaultConnection` for
another environment or server. Existing LocalDB data has not been copied to this
database; applying migrations creates the schema only.

The existing context is named `ApplicationDbContext`; do not add a second
`AppDbContext`. SQL Server, Design, and Visual Studio Package Manager Console
Tools packages use EF Core 8.0.33 to match the project's .NET 8 target.
The project already has an initial migration (`InitialOrders`) and subsequent
feature migrations, so do not create another `InitialCreate` migration.

In Visual Studio Package Manager Console, select TheSecret.API as the default
project and apply the existing migrations with:

```powershell
Update-Database -Context ApplicationDbContext -Args '--environment Development'
```

Stop the API before commands that rebuild it to avoid Windows executable locks:

```powershell
dotnet tool restore
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API -- --environment Development
dotnet run --project TheSecret.API
```

For future model changes:

```powershell
dotnet ef migrations add DescribeYourChange --project TheSecret.Data --startup-project TheSecret.API -- --environment Development
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API -- --environment Development
```

`AuthService` is scoped and now reads and writes `Users` through this DbContext.
`PersistUserAuthentication` adds a unique computed `NormalizedEmail` index;
registered users and password hashes survive API restarts. Initial Admin
provisioning is idempotent and never promotes an existing Customer. See
[AUTH.md](../AUTH.md) for setup and isolated persistence checks.

`PersistAllApiData` connects the remaining APIs to SQL. Products, addresses and
carts no longer use dictionaries. Product image metadata and binary bytes are
stored in SQL. Existing Users are preserved. Old in-memory demo products and
addresses are not copied automatically; create real records through the APIs.
See [SQL-PERSISTENCE.md](../SQL-PERSISTENCE.md) for the complete workflow.
