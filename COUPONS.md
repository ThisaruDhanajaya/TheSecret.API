# Coupons

`CouponService` is registered once as scoped. Admins manage coupons; signed-in
users preview a coupon against their own SQL cart. Existing JWT and cookie
authentication work, with the user ID taken from the validated identity.

## Endpoints

- `GET /api/admin/coupons` lists all coupons, including inactive coupons.
- `GET /api/admin/coupons/{id}` returns one coupon, or 404.
- `POST /api/admin/coupons` creates a coupon and returns 201 with its location.
- `PUT /api/admin/coupons/{id}` updates its rules and code, or returns 404.
- `PATCH /api/admin/coupons/{id}/status` accepts `{ "isActive": false }` and
  returns 204. The status property is required. There is no hard-delete endpoint.
- `POST /api/coupons/validate` accepts `{ "code": "SAVE10" }` and returns a
  validation preview. Invalid coupons/cart conditions return 200 with
  `isValid: false` and a message. Invalid request shapes return 400.

Admin routes return 401 for anonymous callers and 403 for non-Admins. Codes are
trimmed and normalized to uppercase. Duplicate codes return 409, including when
concurrent creates reach the database unique index.

Example create request:

```json
{
  "code": "SAVE10",
  "discountType": "Percentage",
  "discountValue": 10,
  "minimumOrderAmount": 1000,
  "maximumDiscountAmount": 500,
  "usageLimit": 100,
  "perCustomerLimit": 1,
  "startsAt": "2026-11-10T00:00:00Z",
  "expiresAt": "2026-12-01T00:00:00Z"
}
```

`discountType` must be `Percentage` or `Fixed`. Discounts must be positive;
percentages cannot exceed 100. Minimum amounts and optional maximum discounts
must be nonnegative; monetary/percentage inputs allow up to two decimal places.
Optional usage limits must be positive integers. The expiry must follow the start.
Timestamp inputs accept ISO 8601 offsets and are converted to UTC.

Validation uses current `Products.Price` values and cart quantities from SQL.
Client-provided totals, discounts, or recipient IDs are ignored. The start is
inclusive and expiry is exclusive. Global usage, per-customer usage, minimum
spend, and active status are checked. Maximum discounts and the cart subtotal cap
the result; discount amounts round to two places with midpoint-to-even rounding.
Invalid cart quantities and missing/nonpositive product prices fail validation.

## Cart identity and checkout integration

Cart models existed without SQL mappings. `AddCoupons` adds `Carts` and
`CartItems` alongside `Coupons` and `CouponRedemptions`. It includes unique
indexes for coupon code, redemption order ID, one cart per user,
and one item per product in each cart. Monetary columns use `decimal(18,2)`.

Auth users now have persistent SQL IDs. `CartService` and `/api/cart` populate
the SQL carts; `PersistAllApiData` enforces one cart per `UserId`. Cart history
and per-customer redemption limits survive restarts. Legacy session columns
remain for compatibility and are no longer used to filter ownership.

Validation remains a read-only preview. Actual checkout via `POST /api/orders`
reprices SQL products, verifies stock, locks/revalidates the coupon, saves the
discount, increments `UsedCount` and inserts one redemption in the order
transaction. Cancellation releases the reservation and coupon usage once.
See [SQL-PERSISTENCE.md](SQL-PERSISTENCE.md).

The migration also includes the current Notification model's pending `Type` and
`OrderId` fields. Existing notification storage lengths are preserved. The
Notification model retains the legacy session column, while ownership now uses
the stable SQL user ID.

## Verification

```powershell
dotnet run --project TheSecret.Tests/Integration/Coupons/CouponChecks.csproj
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API -- --environment Development
dotnet run --project TheSecret.API
```

The coupon checks use an isolated LocalDB database, known carts/redemptions,
a controllable clock, and a temporary API process. They verify CRUD, uniqueness,
discount math, price changes, start/expiry boundaries, usage limits, cancellation,
identity isolation, and Admin/Customer HTTP behavior. Cleanup removes the test
database and process without changing Development application data.
