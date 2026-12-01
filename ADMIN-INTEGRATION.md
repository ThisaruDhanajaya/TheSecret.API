# Angular admin integration

Frontend: `F:\bissness software\v2\the-secret-admin\the-secret-admin`.

Run this API with `dotnet run --project TheSecret.API --launch-profile http` on port 5206. The Angular development proxy forwards `/api/**` to this API. The admin client uses the existing cookie session and requires the server's `Admin` role.

The integration adds:

- `GET /api/admin/customers`: customer-only, safe directory DTOs with order counts and paid-order values in the store currency.
- `GET /api/admin/payments`: transaction records with original currencies, customer names and timestamps.
- Currency-aware dashboard totals and revenue/category/product analytics. Paid records without a payment timestamp use their creation timestamp for the revenue series.

Both new controllers require `[Authorize(Roles = "Admin")]`. They do not expose password hashes, grant roles or modify customer accounts. No schema migration is needed for these changes.

The frontend also uses the existing product, category, order, delivery, banner, coupon, settings, notification and analytics endpoints. Order and delivery state transitions remain enforced by the existing transactional backend services.

Administrator provisioning remains the existing `AdminUserInitializer`. Configure `Auth:Admin:Email` and `Auth:Admin:Password` through development user secrets or deployment configuration. Choose an unused email: the initializer does not promote existing customers or reset existing passwords. Public registration creates Customers.

Run the new integration checks from this API directory:

```powershell
dotnet run --project TheSecret.Tests/Integration/AdminIntegration/AdminIntegrationChecks.csproj
```

These checks use a disposable LocalDB database named `TheSecret_AdminIntegration_<random identifier>`, never the configured store database. The fixture API uses a separate loopback port and generated fixture credentials. Only its own database and process are cleaned up.
# Image uploads

`POST /api/admin/media/images` accepts an Admin-authenticated multipart `file` (PNG/JPEG/GIF/WebP, up to 5 MB). The API detects the image signature, generates a filename, saves it under `App_Data/uploads/images`, and returns `{ imageUrl }`. `GET /api/media/images/{generated-name}` serves it publicly for storefront use. Configure `Media:ImageDirectory` for persistent deployment storage and back up that folder alongside the database. Uploaded files remain available even if an editor is later cancelled.

Product create/update accepts an optional `imageUrl`, stored as the primary record in the existing ProductImages table. Omitting/null preserves the existing primary image; an empty string clears it. Product reads return image metadata without binary contents. Existing gallery upload endpoints remain available. No migration is required.

