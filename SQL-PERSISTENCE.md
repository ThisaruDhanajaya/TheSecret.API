# SQL persistence

All implemented business APIs use the configured SQL Server database
`localhost\SQLEXPRESS` / `TheSecretDB`, which can be inspected in SSMS.
SSMS is the database client; the API writes through EF Core to SQL Server.
No product/address/cart dictionaries, LocalDB connection, or local upload folder
are used for application data. JWT sessions still expire and require a new login
after an API restart; saved data remains available to the same SQL user.

## Apply and start

Stop the API before rebuilding on Windows. Existing accounts and tables are preserved.

```powershell
dotnet build
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API -- --environment Development
dotnet run --project TheSecret.API --no-build --launch-profile http
```

`PersistAllApiData` adds SKU, product activity/customization, image bytes/content
type, order discounts, unique cart ownership, unique default addresses and primary
images. Products with historical null SKUs remain valid; new product requests
require a unique SKU and existing active category. The stock constraint prevents
negative stock. No duplicate initial migration is needed.

The legacy `SessionVersion` columns remain for schema compatibility; business
ownership is now based on persistent `UserId`. Orders, carts, coupon limits,
notifications and review ownership are no longer filtered by a process-specific
session. Before upgrading another database containing old fixtures, resolve
multiple carts/default addresses/primary images for the same owner and invalid
foreign keys; the unique indexes reject conflicting records without deleting them.

## Product and address APIs

Public product GETs read SQL. Product POST/PUT/DELETE require Admin authorization.
The request fields `name`, `description`, `price`, `stockQuantity`, `sku`,
`categoryId`, `isCustomizable` and `isActive` are persisted. Referenced products
return 409 on deletion; deactivate them instead. Optional category descriptions
are saved as an empty string when omitted.

All `/api/addresses` operations use the authenticated SQL user. Only one address
per user may be default. An address used by an order cannot be changed/deleted;
create another address for a different destination. `/api/users/me` now returns
the persisted profile, without a password hash.

Product image upload/list/primary/delete routes are under
`/api/products/{productId}/images`. Uploads accept PNG, JPEG, GIF or WebP, up to
5 MB. Binary content is stored in `ProductImages.Data`, with generated URLs such
as `/api/products/1/images/2/content`. The content endpoint serves those SQL bytes;
the supplied filename is never used as a filesystem path. Existing external image
URLs remain metadata and are not downloaded or imported automatically.

## Cart and checkout

Log in and send `Authorization: Bearer <accessToken>` for customer requests.

1. `POST /api/cart/items` with `{ "productId": 1, "quantity": 2 }`.
2. `GET /api/cart`; `PUT /api/cart/items/{itemId}` changes quantity.
3. `DELETE /api/cart/items/{itemId}` removes an item; `DELETE /api/cart` clears it.
4. `POST /api/orders` with `{ "addressId": 1, "couponCode": "SAVE10" }`.
   `couponCode`, `customerNote` and `requestedDeliveryAt` are optional.
5. `GET /api/orders` or `GET /api/orders/{orderId}` reads saved orders.

Checkout verifies address ownership, product activity and stock, then calculates
prices and discounts from SQL. It reserves stock, saves the order/items and coupon
redemption, and clears the cart in one transaction. Competing customers cannot
oversell the same stock. Client totals, user IDs and payment statuses are ignored.
The delivery fee is the store's configured base fee; distance-based charges are
not calculated because checkout has no verified delivery distance.

Customers may `PATCH /api/orders/{orderId}/cancel` while Pending/Confirmed.
Admin `PATCH /api/admin/orders/{orderId}/status` progresses
Pending -> Confirmed -> Preparing -> Ready, or cancels an unpaid order before
pickup. Cancellation restores stock once, releases a coupon redemption and cancels
pending payments/delivery. Paid orders require a separate refund integration.
`GET /api/admin/orders` lists all orders for an Admin.

## Payments and delivery

`POST /api/payments/initiate` accepts `{ "orderId": 1, "paymentMethod": "COD" }`
or `"Card"`. `POST /api/payments/orders/{orderId}/cod` selects COD directly.
`GET /api/payments/orders/{orderId}` reads the customer's latest payment record.
Amounts always come from the saved order. Repeating the same pending payment
selection returns the existing record. Card requests create Pending records only:
there is no configured payment gateway, checkout URL or verified webhook, so this
does not charge a card or mark a card payment Paid.

Admins manage delivery:

1. `POST /api/admin/deliveries` with `{ "orderId": 1, "deliveryMethod": "Own" }`.
2. `PATCH /api/admin/deliveries/{deliveryId}/assign` with rider name/phone.
3. `PATCH /api/admin/deliveries/{deliveryId}/status` through
   PickedUp -> OutForDelivery -> Delivered. The order must be Ready before pickup.
4. `GET /api/admin/deliveries` and `/pending` list deliveries.

The customer can `GET /api/deliveries/orders/{orderId}` for their own delivery.
Only one delivery may exist per order. A trusted Admin marking a COD delivery
Delivered records the cash as Paid, sets UTC timestamps and updates order status
in the same transaction. Complete delivery only after collecting payment.
Failed deliveries may be reassigned. Notifications are saved with order/delivery
changes and remain visible after restart. Verified-purchase reviews use the saved
Delivered order and remain editable by their owner after logging in again.

Categories, coupons, notifications, marketing, settings and reviews retain their
existing SQL-backed endpoints. Dashboard, analytics and report/export endpoints
read the same saved SQL data.

## Verification

```powershell
dotnet run --project TheSecret.Tests/Integration/Postman/PostmanChecks.csproj -- --run
```

Install Newman as described in [TheSecret.Tests/Integration/Postman/README.md](TheSecret.Tests/Integration/Postman/README.md).
This runs all published routes against a disposable SQL Express database, restarts
the API, verifies saved records and image bytes, and races two checkouts for the
last unit of stock. Test databases/processes are removed afterwards.
It does not create test customers/products/orders in `TheSecretDB`.

In SSMS, execute queries again (F5) to see new rows; refresh Object Explorer for
schema changes. Refresh IntelliSense using Ctrl+Shift+R if new columns show stale
editor errors. For example:

```sql
USE TheSecretDB;
SELECT Id, Name, SKU, Price, StockQuantity FROM dbo.Products;
SELECT Id, UserId, Status, Subtotal, DiscountAmount, DeliveryFee, TotalAmount FROM dbo.Orders;
SELECT Id, OrderId, Method, Amount, Status FROM dbo.Payments;
SELECT Id, OrderId, Status FROM dbo.Deliveries;
SELECT Id, ProductId, ImageUrl, DATALENGTH(Data) AS ImageBytes FROM dbo.ProductImages;
```
