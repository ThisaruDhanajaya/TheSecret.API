# Category delivery configuration

## Existing implementation reused

The existing `Category -> SubCategory -> ProductType` hierarchy, nullable product classification IDs, active-classification checks in product create/update, parent validation, filtered classification APIs, and restricted foreign keys already cover classification management. No duplicate classifications or product fields were added.

Orders already had `RequestedDeliveryAt`; deliveries had `ScheduledAt`, one delivery per order, rider/provider tracking, and guarded status transitions. Store settings already controlled store opening, delivery enablement, pickup, and delivery fees. Checkout supports buy-now, cart orders, gift recipients, address snapshots, retries, and automatic delivery creation. The separate `/api/orders` cart-order path creates deliveries through the existing admin API. These behaviors remain in place.

Previously there were no category delivery policies, customer-specific delivery options, preparation-time rules, or common-slot checks. Date validation only rejected past timestamps. The actual transport enum was `Own|Outsourced`; `External` is now also accepted, preserving both existing values.

## Rules

- A policy belongs to exactly one category, subcategory, or product type. Products continue using their existing classification IDs.
- Inheritance is product type override, then subcategory override, then category settings, then compatibility defaults. Each override is a complete policy; it can intentionally enable a service disabled by its parent. Delete an override to resume inheritance. Global store delivery disablement always wins.
- Unconfigured products retain Standard and Scheduled, zero preparation hours, all days, and continuous scheduling. SameDay and Surprise are opt-in. Existing products without classification IDs use these defaults.
- Configured policies control availability, four option switches, minimum preparation hours (0â€“2160), weekdays, local delivery window, and slot length. AvailableDays uses Sunday=1, Monday=2, Tuesday=4, Wednesday=8, Thursday=16, Friday=32, Saturday=64; 127 means every day and 0 means unavailable every day.
- Windows use minutes after local midnight, with an inclusive start and exclusive end, and cannot cross midnight. Slots align from the window start and must fit completely in that window. Example: start=540, end=1080, slot=60 offers 09:00 through 17:00.
- Every cart product must support the selected option and slot. Preparation hours use the strictest applicable product requirement. Disjoint options, weekdays, windows, or slot grids produce no eligible combination; no automatic order splitting occurs.
- SameDay must arrive on the current store-local date and may become unavailable after the last eligible slot. Scheduled and Surprise require a selected timestamp. Standard and SameDay may omit the timestamp; configured policies reserve the first common available slot. Surprise records a distinct selection and uses scheduled delivery; gift recipient/message behavior continues through the existing Gift fulfillment flow.
- Dates must be future timestamps within 180 local calendar days. Send ISO 8601 with `Z` or an offset. Bare dates/times without a timezone are rejected for delivery scheduling. Customer options return UTC timestamps for the requested local date.
- `DeliveryScheduling:TimeZoneId` defaults to `Asia/Colombo`; use the same configured timezone for display and scheduling. Store-wide opening/closing display hours are unchanged; category delivery windows explicitly control delivery slots.
- Omitted `deliveryOption` infers Scheduled when a requested timestamp is present, otherwise Standard. The server still checks that inferred option, so older clients cannot bypass disabled services.
- Both customer order paths revalidate current policies inside their existing order transaction. Rejection does not consume stock, clear carts, save addresses, or create an order. Existing accepted orders retain their promised option/time after policies change; creating a delivery for them does not retroactively invalidate that promise. Supplying a different admin schedule validates current policies and updates the existing order timestamp.
- Pickup, pricing, payments, coupons, notifications, cancellation, and rider/status transitions retain their existing workflows. Pickup bypasses delivery policies. Category settings do not change delivery fees or transport providers.

## Routes and examples

All existing routes remain. New routes:

- `GET /api/deliveries/options`: authenticated customer's current cart.
- `GET /api/deliveries/options?productId=123&date=2030-01-05`: authenticated buy-now options for a product, with slots on a local date. Omit date for today.
- `GET /api/admin/delivery-settings/{scope}/{id}`: Admin only; returns the effective policy, source, and whether this classification has its own override.
- `PUT /api/admin/delivery-settings/{scope}/{id}`: Admin only; creates/replaces the complete policy.
- `DELETE /api/admin/delivery-settings/{scope}/{id}`: Admin only; removes the policy and restores inheritance/defaults. Idempotent when the classification exists.

The supported scopes are `categories`, `subcategories`, and `product-types`. Invalid scope/ID returns 404. Inactive classifications remain manageable by Admin, but cannot be purchased for delivery.

Example `PUT /api/admin/delivery-settings/categories/1`:

```json
{
  "isDeliveryAvailable": true,
  "standardEnabled": true,
  "sameDayEnabled": false,
  "scheduledEnabled": true,
  "surpriseEnabled": true,
  "minimumPreparationHours": 24,
  "availableDays": 127,
  "windowStartMinute": 540,
  "windowEndMinute": 1080,
  "slotMinutes": 60
}
```

The settings response is `{ "scope": "categories", "id": 1, "inheritedFrom": "categories", "hasOverride": true, "policy": { ... } }`. Unconfigured effective policies report source `default` and `slotMinutes: 0` to indicate continuous compatibility scheduling. Explicit admin policies require a positive slot length.

Illustrative customer response (actual options depend on products and current time):

```json
{
  "timeZoneId": "Asia/Colombo",
  "date": "2030-01-05",
  "options": [
    {
      "option": "Scheduled",
      "earliestDeliveryAt": "2030-01-05T03:30:00Z",
      "availableSlots": ["2030-01-05T03:30:00Z", "2030-01-05T04:30:00Z"]
    }
  ],
  "message": null
}
```

`earliestDeliveryAt` searches the booking horizon; `availableSlots` only covers the requested date and can be empty even when a later date supports the option. Continuous compatibility policies offer hourly suggestions while still accepting arbitrary valid future instants.

Unsupported combinations return HTTP 200 with `options: []` and a clear `message` explaining that every product must have a common option/time. Attempting checkout with a disabled or unsupported option returns 409 ProblemDetails; invalid dates/slots return 400. Store-wide disablement returns no options and rejects delivery checkout. Unavailable/inactive products return 409, and missing products return 404.

Add these fields to the existing `POST /api/checkout/orders` or `POST /api/orders` body (all existing required fields still apply):

```json
{
  "deliveryOption": "Scheduled",
  "requestedDeliveryAt": "2030-01-05T04:30:00Z"
}
```

Accepted names are `Standard`, `SameDay`, `Scheduled`, and `Surprise`. Read the resulting `Order.DeliveryOption` and the existing order/delivery timestamps. Own/External/Outsourced remain transport methods on the admin delivery API; they are separate from customer delivery options.

## Migration and deployment

Reviewed migration history through `20261113081030_AddWishlistTable` before scaffolding. New migration: `20261113092912_AddCategoryDeliveryPolicies`.

The migration adds `DeliveryPolicies`, its restrictive classification FKs, filtered unique indexes for one policy per classification, and checks for a single owner and valid settings. It adds `Orders.DeliveryOption` with default Standard and backfills Scheduled for rows with `RequestedDeliveryAt`. It does not change existing requested/scheduled timestamps, products, classifications, delivery methods, statuses, cart rows, or payment rows. No policies are seeded, so existing classifications inherit compatibility defaults.

`TheSecret.Data/Migrations/CategoryDeliveryPolicies.sql` is a reviewable SQL script from the previous migration to this one. Apply the migration through the normal deployment process before running the new API. No migration was applied to the configured application database. Tests migrate and delete uniquely named disposable databases only.

There is pre-existing model/snapshot drift for Wishlist: the runtime model defines the unique `(UserId, ProductId)` index and User FK, but the prior migration/snapshot omits them. This change intentionally leaves that unrelated drift intact. `dotnet ef migrations has-pending-model-changes --project TheSecret.Data --startup-project TheSecret.API` therefore still reports pending model changes; do not blindly include those Wishlist changes in this delivery migration. They require a separate data review for duplicates/orphans.

Rolling this migration back removes new configuration and option selections; review that data before a rollback. No destructive rollback was run.

## Files changed

- `Models/DeliveryPolicy.cs`, `Models/Order.cs`
- `TheSecret.Data/Context/ApplicationDbContext.cs`
- `Configuration/DeliverySchedulingSettings.cs`, `TheSecret.API/Program.cs`
- `TheSecret.Services/Interfaces/IDeliveryOptionsService.cs`, `TheSecret.Services/Implementations/DeliveryOptionsService.cs`
- `TheSecret.API/Controllers/DeliveryOptionsController.cs`
- `DTOs/Deliveries/DeliveryPolicyRequest.cs`, `DTOs/Deliveries/DeliveryOptionsResponse.cs`, `DTOs/Deliveries/CreateDeliveryRequest.cs`
- `DTOs/Orders/CreateOrderRequest.cs`, `DTOs/Checkout/CheckoutRequest.cs`
- `TheSecret.Services/Implementations/OrderService.cs`, `TheSecret.API/Controllers/CheckoutController.cs`, `TheSecret.Services/Implementations/DeliveryService.cs`
- `TheSecret.Data/Migrations/20261113092912_AddCategoryDeliveryPolicies.cs`, its designer, model snapshot, and review SQL script
- `TheSecret.Tests/Integration/Deliveries/DeliveryChecks.csproj`, `TheSecret.Tests/Integration/Deliveries/Program.cs`
- `TheSecret.Tests/Integration/Checkout/Program.cs`, `TheSecret.Tests/Integration/Cart/Program.cs` (inject the shared service; the checkout expiry fixture now explicitly marks its expired product as perishable)
- `DELIVERY-MANAGEMENT.md`

## Verification

Passed 119 SQL-backed checks: 46 delivery, 24 checkout, 29 cart, and 20 classification checks. Delivery checks cover upgrading populated pre-change tables, inheritance and overrides, mixed-option/slot intersections, disabled-service bypass attempts through every customer order path, rollback, admin rescheduling, accepted-order preservation, UTC/local-date rules, tracking, COD settlement, authorization metadata, and service resolution. API and regression test builds succeeded. The new delivery test project's initial restore emitted NU1900 because NuGet vulnerability metadata was unreachable; no package dependency was added.

Builds use a separate output/configuration because the running development API locks its normal DLL. SQL integration checks require LocalDB access outside the restricted execution sandbox. NuGet vulnerability metadata retrieval can warn when network access is unavailable; compilation does not require new package dependencies.

```powershell
dotnet build --no-restore -c DeliveryVerification -p:UseAppHost=false
dotnet build TheSecret.Tests/Integration/Deliveries/DeliveryChecks.csproj --no-restore
dotnet TheSecret.Tests/Integration/Deliveries/bin/Debug/net8.0/DeliveryChecks.dll
dotnet build TheSecret.Tests/Integration/Checkout/CheckoutChecks.csproj --no-restore
dotnet TheSecret.Tests/Integration/Checkout/bin/Debug/net8.0/CheckoutChecks.dll
dotnet build TheSecret.Tests/Integration/Cart/CartChecks.csproj --no-restore
dotnet TheSecret.Tests/Integration/Cart/bin/Debug/net8.0/CartChecks.dll
dotnet build TheSecret.Tests/Integration/Classifications/ClassificationChecks.csproj --no-restore
dotnet TheSecret.Tests/Integration/Classifications/bin/Debug/net8.0/ClassificationChecks.dll
```

## Branch service fees and customer eligibility

Each branch can configure Standard, SameDay, Scheduled and Surprise independently using either:
- `Flat`: the fixed `flatFee`.
- `Distance`: `baseFee + distanceKm * feePerKm`.

Districts and legacy zones do not restrict these services or override their fees. Fixed fees do not require a map pin unless a separate distance restriction applies. Distance pricing needs coordinates or a recognized town; the current routing service estimates distance using straight-line distance multiplied by the configured road factor.

New rules accept only Flat or Distance. Existing Zone rules must be changed to fixed or per-km pricing and saved in the admin form before they can be used. The form clears legacy zones on save. Historical order fees remain unchanged.

Branch stock, service enablement, preparation times, configured maximum distance and store opening/delivery settings still apply. A closed store returns no eligible branches; enable store ordering separately when ready.

## Branch districts and setup

The branch form lists all 25 Sri Lankan districts and suggests application branch codes: Kurunegala = KU, then KU-2, KU-3 when used. These short prefixes are store identifiers, not official administrative codes. The API also generates an unused code when omitted and validates explicit codes for uniqueness. District names follow the [Department of Census and Statistics district list](https://www.statistics.gov.lk/Population/StaticalInformation/DistrictAtlases).

The customer's selected address supplies the delivery district. Checkout displays it and marks matching branches as “Your district.” Real available distance remains the first sorting criterion; district is a fallback when distances are unavailable or equal. District does not restrict eligibility or set delivery fees.

Apply `AddBranchDistrict` using `dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API` and restart the API. The migration adds a nullable district and fills it only for existing branches whose city exactly matches a district name. Existing branch codes remain unchanged.

For existing products, the inventory editor now offers “Move existing stock to branch.” This action calls the existing transfer endpoint for that product only, preserving available stock and order reservations. After transfer, the editor loads authoritative quantities before allowing branch edits.
