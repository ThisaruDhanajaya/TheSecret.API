# Marketing banners

The admin Marketing page manages every banner placement on the customer `/index-two` page using the existing `MarketingBanners` table. Existing records migrate to the `Hero` placement; no sample campaigns are inserted. Empty placements are hidden and adjacent product grids expand to fill the available width.

Public endpoints (both return only enabled banners inside their UTC schedule):

- `GET /api/banners` lists all currently visible banners.
- `GET /api/banners?position=Hero` filters by one supported position.
- `GET /api/marketing/banners` remains available, with the same optional position filter.

Admin endpoints require the `Admin` role:

- `GET /api/admin/banners` includes inactive, future, and expired records.
- `GET /api/admin/banners/{id}` reads a record.
- `POST /api/admin/banners` creates a record.
- `PUT /api/admin/banners/{id}` replaces its editable fields, including `isActive`.
- `PATCH /api/admin/banners/{id}/status` accepts `{ "isActive": true }` or false.
- `DELETE /api/admin/banners/{id}` permanently removes a record.

The original `/api/admin/marketing/banners` routes are retained. Its DELETE continues to deactivate for existing clients; use the new route for permanent deletion. Both route families support the status PATCH.

Supported positions and customer limits:

- `Hero`: all visible slides.
- `PromoSmall`: first 3 cards.
- `PromoHalf`: first 2 cards.
- `DealWeek`, `TopSelling`, `Trending`, `Featured`, `Recommended`, `Seasonal`: first 1 each.

Lists sort by `DisplayOrder`, then `Id`. Limits apply in the customer frontend; administrators can schedule replacement campaigns in the same placement without losing records. `StartsAt <= now < ExpiresAt` controls visibility. API response timestamps carry the UTC suffix, and `IsCurrentlyVisible` distinguishes an enabled record from a visible one. The admin editor accepts local times and submits UTC timestamps. API timestamps without a timezone are treated as UTC.

Fields include mobile and secondary images, eyebrow copy, display price text, and six-digit hex background/text colors. Mobile images use a `<picture>` source below 768px. Secondary images are decorative. A button requires a destination; internal links retain query strings and fragments. `PriceText` is marketing copy and never changes product or checkout pricing.

Upload images through the existing admin image picker (`POST /api/admin/media/images`), which checks file size (5 MB maximum) and supported image signatures. Local banner images must use `/assets/images/`, `/api/media/images/`, or product image content routes. External images and links must use HTTPS with an exact host listed in `Marketing:AllowedImageHosts` or `Marketing:AllowedLinkHosts`. Empty allowlists permit only local images and internal link routes. Credentials, non-default ports, control characters, encoded separators used to escape the origin, and protocol-relative URLs are rejected. Image paths are normalized before their allowed prefix is checked.

The customer loads `/api/banners` in the browser and refreshes every 30 seconds. Failed requests clear promotions until the next successful refresh. Production hosting must forward `/api` to the API on the same origin; `customer/proxy.conf.json` provides that forwarding during local development.

Apply and verify:

```powershell
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API -- --environment Development
dotnet run --project TheSecret.Tests/Integration/Marketing/MarketingChecks.csproj
```

Marketing checks use a uniquely named LocalDB database and remove it afterwards. They cover migration, schedule boundaries, ordering, placement isolation, persistence, status/deletion, new fields, and URL validation.

From the sibling admin repository:

```powershell
npm run build
npm run build:customer
node customer/scripts/check-banners.mjs
npm test -- --watch=false --include=src/app/features/marketing/marketing.spec.ts
npm run start:customer
```
