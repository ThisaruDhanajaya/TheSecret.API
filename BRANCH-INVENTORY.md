# Multi-branch product assignment and inventory

## Existing implementation and rollout

There were no branch entities, branch services, or branch assignments. Products held available stock globally. The existing product API already validated Category -> SubCategory -> ProductType; checkout and cart-order services used SQL product locks, transactions, address snapshots, category delivery rules, and guarded payment/delivery workflows. Those mechanisms are reused.

This is a staged inventory conversion. Schema migration creates no branch records and moves no stock. Existing products retain their current global available stock until an Admin explicitly transfers them to a configured branch. No Colombo, Kandy, or default Kurunegala branch is invented. Existing product create/update clients without a `branches` field continue working for unconverted products.

Once `Product.BranchInventoryEnabled` becomes true, branch inventory is authoritative permanently, even if all assignments are later removed. Customers must choose a branch for converted products. A selected branch must fulfill every line in an order; branch-managed and unconverted lines cannot be combined until the unconverted products are assigned there. Without a common branch the server rejects checkout and rolls back the entire order.

## Stock and reservations

`BranchProduct.StockQuantity` is physical stock, including reserved units. `ReservedQuantity` is managed by the server. Available stock is physical minus reserved. For example, physical 20 with 3 reserved means 17 available. Admin writes specify physical stock and cannot reduce it below reserved quantities. The database checks both nonnegative quantities and reserved <= physical stock.

`Product.StockQuantity` is retained as a compatibility total: the sum of available units across assignments. It is refreshed by the shared `BranchInventory` operations for assignment changes, stock edits, reservations, cancellation, and completion. It is not an independently editable count for converted products. This total includes stock at unavailable/inactive locations; public catalog and branch availability separately filter active, fulfillable locations. Cart availability uses stock at the chosen branch, or the largest fulfillable quantity at a single branch when none is chosen.

All inventory writers obtain the existing Product `UPDLOCK, HOLDLOCK` inside a transaction. Multi-product orders lock products in ascending ID order. Checkout reserves units at the chosen branch; cancellation releases reservations; delivery or pickup completion consumes physical units and settles reservations. These transitions are idempotent through the existing order/delivery status guards. Competing customers cannot reserve the same last unit.

An assignment referenced by any order item, including cancelled or delivered orders, cannot be deleted or omitted from replacement PUT requests. Set its `isAvailable` to false instead. Unreferenced assignments can be explicitly removed. Branches are deactivated through `isActive`; no destructive branch-delete endpoint is provided. Products assigned to branches use the existing soft-deactivation approach rather than being deleted.

## Admin routes

All routes below require the Admin role:

- `GET /api/admin/branches`: all branches, including inactive records.
- `POST /api/admin/branches`: create a branch.
- `PUT /api/admin/branches/{branchId}`: edit or deactivate a branch. Codes are normalized uppercase and unique.
- `POST /api/admin/branches/{branchId}/backfill-legacy-products`: transfer existing global inventory and reservations without changing available quantities.
- `GET /api/admin/products/{productId}/branches`: all assignments, including unavailable records.
- `POST /api/admin/products/{productId}/branches`: add one assignment; duplicate branch assignments return 409.
- `PUT /api/admin/products/{productId}/branches`: replace the assignment collection with a JSON array. Referenced assignments must remain in the array.
- `PATCH /api/admin/products/{productId}/branches/{branchId}`: change only supplied inventory/availability/preparation fields.
- `DELETE /api/admin/products/{productId}/branches/{branchId}`: remove an unreferenced assignment.

Create/edit a branch:

```json
{
  "name": "Kurunegala Branch",
  "code": "KUR",
  "city": "Kurunegala",
  "address": "Configured branch address",
  "phone": "0771234567",
  "isActive": true,
  "allowPickup": true,
  "allowDelivery": true
}
```

The existing Admin `POST /api/products` and `PUT /api/products/{id}` accept an optional `branches` array. All existing category, price, image, expiry, deals, and customization fields retain their behavior:

```json
{
  "name": "Birthday Chocolate Cake",
  "sku": "CAKE-001",
  "categoryId": 1,
  "subCategoryId": 2,
  "productTypeId": 3,
  "price": 4500,
  "branches": [
    {
      "branchId": 1,
      "stockQuantity": 20,
      "isAvailable": true,
      "allowPickup": true,
      "allowHomeDelivery": true,
      "preparationHours": 24
    },
    {
      "branchId": 2,
      "stockQuantity": 15,
      "isAvailable": true,
      "allowPickup": true,
      "allowHomeDelivery": true,
      "preparationHours": 12
    }
  ]
}
```

Omit global `stockQuantity` when creating with branches. If supplied, it must equal total available branch stock. On converted-product edits a supplied global count must match the current aggregate; change stock through branch fields. Omit `branches` to preserve assignments; supply the full collection to replace it. Only active products and branches can receive normal assignment writes. Preparation hours range from 0 to 2160. Product and assignment changes save within the same transaction.

## Explicit legacy transfer

After creating the actual source branch, call:

```http
POST /api/admin/branches/1/backfill-legacy-products
```

```json
{ "productIds": [1, 2, 3] }
```

Send `{}` to explicitly transfer every still-unconverted product. Send an empty `productIds` array to transfer none. Already converted products are skipped, making retries safe. The operation is atomic.

For each product, the transfer takes existing available stock and adds quantities reserved by uncompleted, non-cancelled legacy orders to calculate physical branch stock. It attaches existing order items to the new assignment so cancellation and completion settle the correct source. Delivered/cancelled history is linked for reference protection without creating reservations. Existing order branch snapshots remain unknown rather than claiming a historical location that was never recorded. Inactive products transfer with unavailable assignments. Available product stock, pricing, and timestamps are preserved.

An equivalent first explicit assignment through product/assignment APIs must use exactly one source branch and the same physical quantity (existing available + pending reservations). Otherwise the API returns 409 directing the Admin to backfill first. After transfer, additional branches can be assigned and independently stocked.

## Customer routes and checkout

- `GET /api/branches`: active branches with pickup or delivery enabled.
- `GET /api/branches/{branchId}/products`: active, available, in-stock products at that active branch.
- `GET /api/products/{productId}/branches`: active, available assignments and effective pickup/delivery permissions.
- `GET /api/products?branchId=1`: available catalog products at that branch. Public product list/detail, recommendations, new arrivals, featured, and deal selections exclude inactive, expired, unavailable, or fully reserved products. Admin list/detail retains access to unavailable products.
- Authenticated `GET /api/checkout/branches?productId=123&pickup=false`: eligible buy-now branches; omit `productId` to intersect branches for the current customer's actual cart quantities. Use `pickup=true` for free store pickup.
- Authenticated `GET /api/deliveries/options?productId=123&branchId=1&date=2030-01-05`: category delivery options and common slots incorporating branch preparation. Omit `productId` for the customer's cart. Converted products without a selected branch receive no delivery options and a branch-selection message.
- Existing authenticated `GET /api/cart?branchId=1`: cart availability for a selected branch. This does not reserve stock or change the cart's contents.
- Existing `GET /api/checkout/options` retains store settings and legacy pickup locations and adds active `branches`. Use `/api/checkout/branches` for product/cart eligibility.

Select `branchId` in the existing `POST /api/checkout/orders` or cart-based `POST /api/orders`. All lines must be assigned, available, in stock, and eligible for the chosen fulfillment method there. Global store-open/delivery/pickup switches remain master controls; branch and assignment flags add restrictions.

For branch pickup, use `fulfillment: "Pickup"`, `branchId: 1`, and optionally `pickupLocationId: "branch-1"`. The server copies the configured branch address and sets the delivery fee to Rs. 0. A timestamp must respect branch preparation and be within 180 days; if omitted, nonzero preparation produces an earliest pickup timestamp. Delivery combines the strictest branch preparation requirement with existing category delivery rules and slot validation. Requests cannot bypass a disabled branch, assignment, pickup, delivery, or category option by submitting fields directly.

`Order.BranchId`, `BranchName`, `BranchCode`, and `BranchAddress` record the selected branch. `Order.Fulfillment` distinguishes Pickup and Delivery, while gift recipient/message selection remains in the existing checkout flow. Each item records `BranchProductId`. Changing branch details later does not change these order snapshots.

Existing delivery timestamps, status transitions, notifications, transport methods, and payment verification remain. Pickup orders create no Delivery row and cannot be dispatched via the delivery-create API. Admin pickup completion uses existing `PATCH /api/admin/orders/{orderId}/status` with `status: "Delivered"` after Ready. This requires a verified paid payment or a pending COD payment, settles COD when applicable, consumes the selected branch stock once, and notifies the customer.

## Migration and deployment

New migration: `20261113101657_AddBranchInventory`, following the existing category-delivery migration. Review `TheSecret.Data/Migrations/BranchInventory.sql` before deployment.

It adds Branches and BranchProducts, a unique normalized branch code index, a unique `(BranchId, ProductId)` index, restrictive foreign keys, stock/preparation checks, the product conversion flag, nullable branch snapshots on Orders, and nullable assignment references on OrderItems. No Product/Order tables are dropped, branches seeded, inventory overwritten, or stock transferred by migration. Existing checkout pickup notes backfill the new Fulfillment value; other orders default to Delivery.

Apply migrations through the normal deployment process before running the new API. Then explicitly create the real branch records and backfill legacy products. Neither migration nor backfill was applied to the configured application database during implementation. SQL tests create and delete uniquely named disposable databases only. Before any rollback, explicitly reconcile branch stock and reservations; rolling back schema alone discards this new inventory data.

The earlier Wishlist model/snapshot discrepancy remains outside this migration: its runtime User FK and unique `(UserId, ProductId)` index are absent from the previous migration history. They were excluded again to avoid unrelated duplicate/orphan-data failures. EF's pending-model check will still report that pre-existing drift.

## Files modified or added for this task

- Models: `Branch.cs`, `BranchProduct.cs`, `Product.cs`, `Order.cs`, `OrderItem.cs`.
- DTOs: `DTOs/Branches/BranchRequest.cs`, `BranchProductRequest.cs`, `BranchProductResponse.cs`; `DTOs/Products/ProductRequest.cs`, `ProductResponse.cs`; `DTOs/Checkout/CheckoutRequest.cs`; `DTOs/Orders/CreateOrderRequest.cs`.
- Interfaces: `IBranchService.cs`, `IProductService.cs`, `IDeliveryOptionsService.cs`.
- Services: `BranchService.cs`, `BranchInventory.cs`, `OrderPaymentCompletion.cs`, `ProductService.cs`, `CartService.cs`, `OrderService.cs`, `DeliveryService.cs`, `DeliveryOptionsService.cs`.
- Controllers: `BranchesController.cs`, `ProductsController.cs`, `CartController.cs`, `CheckoutController.cs`, `DeliveryOptionsController.cs`.
- Data/registration: `TheSecret.Data/Context/ApplicationDbContext.cs`, `TheSecret.API/Program.cs`.
- Migration: `20261113101657_AddBranchInventory.cs`, its designer, `ApplicationDbContextModelSnapshot.cs`, `BranchInventory.sql`.
- TheSecret.Tests/Integration/documentation: `TheSecret.Tests/Integration/Branches/BranchChecks.csproj`, `TheSecret.Tests/Integration/Branches/Program.cs`, `BRANCH-INVENTORY.md`.

The workspace already contained the preceding delivery-management changes; they have been retained.

## Verification

The running development API locks its normal Debug output, so validation uses the separate `BranchVerification` configuration. Example:

```powershell
dotnet build --no-restore -c BranchVerification -p:UseAppHost=false
dotnet build TheSecret.Tests/Integration/Branches/BranchChecks.csproj --no-restore -c BranchVerification -p:UseAppHost=false
dotnet TheSecret.Tests/Integration/Branches/bin/BranchVerification/net8.0/BranchChecks.dll
```

SQL tests require LocalDB access outside the restricted execution sandbox. The branch suite covers populated-schema upgrade, explicit migration of legacy reservations, multi-branch creation/editing, duplicates, independent stock, availability, preparation, free pickup, one-branch carts, rollback, historical protection, payment/status completion, and simultaneous purchases. Broader build/test results are recorded below after verification.
