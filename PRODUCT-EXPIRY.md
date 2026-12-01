# Product dates and expiry

Products can opt into product-level expiry tracking with `isPerishable`, `manufacturedAt`, and `expiresAt`. Tracked products require both dates and expiry must be strictly later than manufacture. Untracked products must submit null dates. Disabling tracking clears previously saved dates. Existing name, SKU, category, price, stock, and image validation remains in place.

The existing product endpoints and authorization rules are unchanged. Product responses now use `ProductResponse` and include all existing catalog fields and image metadata, plus:

- `isPerishable`, `manufacturedAt`, `expiresAt`
- `createdAt`, assigned by the backend when creating a product
- `updatedAt`, assigned when updating a product and initially null
- `isExpired`, computed at response time as a tracked expiry timestamp at or before the server UTC clock

`isExpired` is not stored in the database. Clients cannot set the system timestamps or computed status. Responses identify UTC timestamps with a `Z` suffix. Requests with an offset are normalized to UTC; timestamps without an offset are treated as UTC.

The admin product editor includes a Product Dates & Expiry section. Date inputs appear when tracking is enabled; system dates are read-only. Selected calendar dates are submitted as midnight UTC, and expiry begins at that instant, not at the end of the date. Editing an unrelated field preserves existing manufacturing/expiry times when the selected calendar day is unchanged.

The inventory list and details show Not Tracked, Fresh / Valid, Expiring Soon (within the next seven days, including exactly seven days), or Expired. Summary cards count expiring and expired products. Refresh the page data to update statuses as time passes.

Migration `AddProductExpiryDates` defaults existing products to `IsPerishable = false`. Manufacturing, expiry, and update timestamps are nullable. Existing products receive the migration's UTC time as their initial `CreatedAt`, because their original creation timestamps were not previously stored. Subsequent edits preserve that timestamp.

Apply and check from the API directory:

```powershell
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API -- --environment Development
dotnet run --project TheSecret.Tests/Integration/ProductExpiry/ProductExpiryChecks.csproj
dotnet run --project TheSecret.Tests/Integration/AdminIntegration/AdminIntegrationChecks.csproj
```

Both test programs use uniquely named disposable LocalDB databases. Expiry tests verify upgrading an existing product, stored fields, UTC handling, validation, date boundaries, image metadata, and timestamps. Admin integration checks verify the actual create/update/reload HTTP contracts, authorization, and existing admin workflows.

From the sibling admin repository:

```powershell
npm run build
npm test -- --watch=false
```

This feature records product-level dates and reports status. It does not automatically block cart or checkout allocation. Stock with multiple expiry batches needs batch-level inventory and allocation rules; made-to-order cakes and fresh flowers may need preparation tracking rather than fixed product dates.
