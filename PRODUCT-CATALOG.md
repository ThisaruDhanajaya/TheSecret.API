# Product photos, Weekly Deals and Top Selling

Admin → Products now includes a photo gallery inside Add/Edit Product. Each product supports six photos total, including any primary image supplied by URL. Files must be PNG, JPEG, GIF or WebP, nonempty, and no larger than 5 MB each. The server validates size and file signatures. Its multipart request limit includes space for form headers.

New products are created first, then selected files upload sequentially to their product ID. An upload failure keeps the editor open, retains the saved product ID and failed files, and preserves successful uploads. Retrying saves against that ID rather than creating another product. Temporary preview URLs are revoked on removal, successful upload, and editor destruction.

Existing products can upload selected files directly without saving metadata. Main photo selection, ordering and confirmed deletions save immediately. Deleting the main photo promotes the first remaining image. The main URL field is sent only when changed, so saving metadata does not overwrite a separately selected main photo.

Image endpoints:

- `GET /api/products/{productId}/images`
- `POST /api/products/{productId}/images` with one multipart `file`
- `PATCH /api/products/{productId}/images/{imageId}/primary`
- `PATCH /api/products/{productId}/images/order` with `{ "imageIds": [3, 1, 2] }`
- `DELETE /api/products/{productId}/images/{imageId}`

All writes require Admin. Reordering must provide every current image ID exactly once. Upload, delete, reorder, and primary changes share a product update lock inside a SQL transaction. The image count is checked after acquiring that lock. Excess uploads receive HTTP 409, including concurrent requests. The legacy product URL update path also respects the limit. There are no numbered image columns or extra image tables.

Weekly Deals use the existing `IsDealOfWeek`, `DealPrice`, `DealStartDate`, and `DealEndDate` fields and `AddDealOfWeek` migration. The product editor exposes the price and optional local start/end timestamps. The deal price must be positive, lower than the regular price, and use at most two decimal places. An omitted start or end leaves that bound open. Start is inclusive; end is exclusive. Timestamps normalize to UTC.

- `GET /api/products/deals-of-week?limit=12`
- Alias: `GET /api/products/weekly-deals?limit=12`

These public endpoints include only active, in-stock products whose product expiry has not passed and whose deal is currently live. Results sort by deal end, then product ID. `limit` must be 1–50. Product responses include deal configuration, `isCurrentlyDeal`, `effectivePrice`, and `discountPercentage`. Regular `price` remains available for comparison.

Weekly deal prices are calculated on the server for product responses, coupon previews, and checkout order lines. Coupons apply to the effective deal subtotal. Checkout snapshots prices for the order and rejects a coupon preview mismatch if a price changes during checkout. Marketing banner price copy never changes selling prices.

- `GET /api/products/top-selling?limit=8&days=30`

Top Selling ranks positive sold quantities from paid, non-cancelled orders within the last `days` days. Payments must use the configured store currency; payment existence checks avoid multiplying items when an order has multiple payments. Ties sort by product ID. Current product details, prices, photos and `quantitySold` are returned. Inactive, out-of-stock and expired products are excluded. `limit` must be 1–50 and `days` 1–365. No sales returns an empty list.

The customer `/index-two` page loads real Weekly Deals and Top Selling cards and refreshes them every 30 seconds. It shows empty or unavailable messages without fabricated sales, reviews or discounts. Cards link to `/product-details-two/{id}`, whose main image and up to five additional thumbnails use the saved gallery. The original unparameterized template route remains available, and `?id=123` also selects a product. Dynamic product routes render in the client so build-time prerendering does not require enumerating product IDs.

Checks:

```powershell
dotnet run --project TheSecret.Tests/Integration/AdminIntegration/AdminIntegrationChecks.csproj
dotnet run --project TheSecret.Tests/Integration/ProductExpiry/ProductExpiryChecks.csproj
```

The integration suite exercises eight concurrent uploads, the six-photo limit, ordering, main photo replacement, content retrieval, permissions, Weekly Deals, Top Selling, coupon pricing and checkout. Date checks cover exact deal start/end boundaries and validation. Both use disposable LocalDB databases.

From the admin repository:

```powershell
npm run build
npm run build:customer
npm test -- --watch=false
```

Gallery tests cover selection limits, file validation, partial failure/retry without duplicate uploads, preview cleanup, image operations and preserving a newly created product ID after upload failure.

## Featured Products

Migration `AddFeaturedProducts` adds `IsFeatured` (default false), `FeaturedOrder` (default zero), and an index for stable featured ordering. Existing records remain unfeatured.

- `GET /api/products/featured?limit=12` is public. It returns active, in-stock, unexpired featured products, ordered by `FeaturedOrder` and then ID. Limits must be between 1 and 50. Responses include the current selling price, featured fields, and gallery metadata.
- `PUT /api/products/{id}/featured` requires Admin and accepts `{ "isFeatured": true, "featuredOrder": 0 }`. Negative orders return HTTP 400; missing products return 404. It returns the updated product response, preserves `CreatedAt`, and stamps `UpdatedAt`.

Product list/detail responses expose `isFeatured` and `featuredOrder`. Ordinary product metadata edits preserve them. Admin product editors provide a Featured Products toggle and nonnegative display order; changes use the dedicated endpoint. The `/index-two` Featured Products section loads this API and links to actual product details instead of template samples.

```powershell
dotnet ef migrations add AddFeaturedProducts --project TheSecret.Data --startup-project TheSecret.API
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API
```

This migration was generated and applied locally. The integration suite covers authorization, validation, empty results, stable ordering, limits, removal, creation timestamp preservation, image metadata, and retaining featured settings during ordinary product edits.
