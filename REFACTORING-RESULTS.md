# Multi-project refactoring results

The existing .NET 8 backend has been reorganized into six projects. Production source bodies and contracts were preserved; no application database update was executed. The original baseline was Git commit `8a0e63f`. The analysis and sequence are in [REFACTORING-PLAN.md](REFACTORING-PLAN.md).

## Final structure and projects

```text
TheSecret.API.sln
global.json
TheSecret.API/
  Controllers/
  Middleware/ApiExceptionHandler.cs
  Properties/
  App_Data/uploads/                    existing local media, ignored
  Program.cs
  GlobalUsings.cs
  appsettings.json
  appsettings.Development.json         existing local settings, ignored
  TheSecret.API.csproj
TheSecret.Models/
  Entities/
  DTOs/
  Configuration/                      options consumed by services and host
  TheSecret.Models.csproj
TheSecret.Data/
  Context/ApplicationDbContext.cs
  Context/README.md
  Migrations/                         all 24 migrations, designers, snapshot and SQL
  TheSecret.Data.csproj
TheSecret.Services/
  Interfaces/
  Implementations/
  TheSecret.Services.csproj
TheSecret.Utility/
  Helpers/
  Responses/ApiException.cs
  TheSecret.Utility.csproj
TheSecret.Tests/
  Unit/CompatibilityTests.cs
  Integration/                        all 17 existing executable check projects
  Baselines/                          original OpenAPI and generated SQL
  ExistingCheckTests.cs
  TheSecret.Tests.csproj
```

The API project was relocated. Models, Data, Services, Utility and the xUnit Tests project were created. All target `net8.0`; SDK pinning and existing production package versions were retained. The parent `.sln` and `.slnx` were also updated to point to these projects. Those parent files are outside this Git repository; the new in-repository solution is the portable entry point.

Empty repositories, seeders, enums, email implementations and templates were not introduced. EF mappings remain in the original DbContext. Existing service option classes live in Models/Configuration because Services cannot depend on API. Models retains a shared-framework reference for the existing IConfiguration-based marketing DTO validation; Services retains IFormFile-based image contracts.

## Moved files and source preservation

[MOVE-INVENTORY.txt](MOVE-INVENTORY.txt) lists individual original and final paths. The main moves are:

- Controllers, startup, launch profiles, HTTP request file, settings and existing local media moved under TheSecret.API.
- All 27 entity files and all DTOs moved to TheSecret.Models; service-consumed configuration options moved there too.
- DbContext and its README moved to Data/Context; all migration files and SQL moved to Data/Migrations.
- Service interfaces moved to Services/Interfaces; implementations and domain helpers moved to Services/Implementations.
- ImageFile, ProductPricing and SriLankaDistricts moved to Utility/Helpers. ApiException moved to Utility/Responses; its unchanged HTTP handler moved to API/Middleware.
- Existing Tests moved to TheSecret.Tests/Integration, including the Postman scripts and collection. Test process launch paths now resolve the API project and executable explicitly, including Debug/Release configuration. Reports no longer tries to execute the DbContext assembly.

An automated comparison against the original commit found **243 source files unchanged after the intentional namespace substitutions** (and Vendor's added namespace). Startup matches after allowing namespace substitutions and explicit migration assembly configuration. The tracked appsettings file is unchanged. The two parts of ApiException.cs were relocated without changing their error handling.

## References and dependency injection

```text
Models   -> no project references
Data     -> Models
Utility  -> Models
Services -> Data, Models, Utility
API      -> Services, Data, Models, Utility
Tests    -> API, plus build references to the current executable checks
```

The integration executables inherit their API reference from Integration/Directory.Build.props. Tests runs every existing suite. Analytics, Coupons, Notifications and Reviews have old service-contract compilation errors; those four are compiled during their individual test cases instead of the solution build. Their assertions were preserved, so their failures remain visible in dotnet test.

There are no circular project references. ClosedXML and the existing Pkcs dependency now live with Services. Existing EF and JWT versions are unchanged. Narrow InternalsVisibleTo declarations preserve existing shared internal helper access across the new assembly boundaries.

All service registrations and lifetimes remain in Program.cs, including session state, password hasher, TimeProvider, JWT services and hosted admin provisioning. DbContext now explicitly uses the assembly containing ApplicationDbContext for migrations. Authentication options, JWT validation, cookie behavior, role checks, error responses and middleware order are unchanged. No CORS registration existed, and none was added.

The original UserSecretsId and configuration source order remain intact. Development settings and uploaded media moved with the host and remain excluded from version control. No new credentials were written to tracked files.

## EF compatibility

- All **24 migration IDs** are discovered in TheSecret.Data by EF tooling.
- The complete generated SQL Server schema matches the pre-refactor baseline.
- The full idempotent migration SQL matches the pre-refactor baseline, preserving table/index/constraint names and operations.
- Snapshot and designer entity identity strings were updated consistently with entity namespaces.
- Migration history remains `__EFMigrationsHistory` with the same IDs; no history-table configuration was changed.
- Neither the configured database nor its data was migrated, recreated or deleted. Existing integration checks migrated only their generated disposable databases.
- `has-pending-model-changes` reports drift on **both the original commit and the refactored application**. Existing documentation already records Wishlist drift. No migration was generated to resolve that unrelated condition.

No database update is required solely for this refactor. Future migrations should be reviewed against the pre-existing drift before deployment.

## Validation results

Executed from this repository with the Debug configuration:

```powershell
dotnet restore TheSecret.API.sln
dotnet build TheSecret.API.sln --no-restore -t:Rebuild
dotnet test TheSecret.API.sln --no-build --no-restore
dotnet tool restore
dotnet ef migrations list --project TheSecret.Data --startup-project TheSecret.API --no-connect --no-build
dotnet ef migrations has-pending-model-changes --project TheSecret.Data --startup-project TheSecret.API --no-build
```

Restore passed. The clean solution build passed with **zero errors and six existing nullable warnings**, all in DeliveryPricing/Program.cs (CS8604, CS8620, CS8601). Production projects have no build warnings.

Test execution: **20 cases, 14 passed, 6 failed, none skipped**. Each existing executable suite is represented by one test case and can contain many internal assertions.

All three new compatibility cases passed:

- Full OpenAPI equality for **155 published HTTP operations**, covering paths, methods, parameters and JSON schemas; the isolated host also returned 401 for anonymous access and malformed bearer tokens on an Admin endpoint.
- Exact SQL schema, ordered migration IDs and historical migration SQL equality, plus migration assembly/snapshot discovery.
- Identity password hash creation and correct/incorrect password verification.

Eleven existing suites passed: AuthPersistence, Branches, Cart, Checkout, Classifications, Deliveries, DeliveryPricing, Marketing, ProductExpiry, Reports and Wishlist.

The six failures are existing test problems:

- Analytics: 26 compilation errors from old service signatures and date types.
- Coupons: two compilation errors assigning DateTimeOffset to DateTime.
- Notifications: 22 compilation errors from old service signatures.
- Reviews: 28 compilation errors from old service/response contracts.
- AdminIntegration: expects anonymous retrieval of an expired product, while the current controller returns 404; it stops at Program.cs line 124.
- Postman: its collection covers the historical 90 operations; its coverage guard rejects 65 additional operations already present in the original API. Newman and its subsequent persistence checks were not reached. Child-process diagnostics now expose this failure instead of only reporting a Node exit code.

The four compilation failures (**78 errors total**) and AdminIntegration's same HTTP 404 were independently reproduced from an untouched archive of the original commit. Postman's unchanged coverage builder also rejects the original captured OpenAPI document. Existing historical Postman result files are not evidence of this refactor's validation.

Runtime validation therefore covers the passing suites and explicit compatibility checks. Full end-to-end compatibility, a green legacy suite and live Angular browser behavior have **not** been verified. No production database verification was attempted.

## Remaining work and manual steps

- Open the solution in this directory, or use the updated parent solution. Update any external CI/deployment commands that still target the original single-project path.
- Start locally with `dotnet run --project TheSecret.API --launch-profile http`. User-secrets commands now need `--project TheSecret.API`; existing secrets keep the same identity.
- Keep production media storage mounted at the same configured Media:ImageDirectory, or carry the existing App_Data uploads into the relocated API content root. This workspace's uploads were moved intact.
- Repair the stale tests and Postman coverage separately against the existing contracts. No production endpoint or business rule was changed to satisfy outdated assertions.
- Review the pre-existing EF model/snapshot drift before generating any future migration. Do not apply a migration just for the project split.
- Database checks require LocalDB/SQL Express; Postman additionally requires Node/Newman as described in its README.

The requested feature list also contains capabilities that were not fully implemented in the original backend: Vendor has an entity but no management API/service; customizable products have flags/variant metadata without a dedicated gift/cake customization workflow; Card payments create pending records without an external charging gateway; notifications are persisted records without email/SMS/push transport. These were preserved as found, and no missing modules were added.

## Production compatibility investigation — 28 November 2026

Update: the later **Read-only production database verification** section below
supersedes this initial investigation's unverified production-schema and
migration-history concerns. Its original findings are retained as investigation history.

This section describes the current checkout and supersedes earlier assumptions in
this historical report about migration retention and baseline compatibility.
The recent security preparation did not introduce either compatibility failure.
The review API change is an optional addition used by the local admin frontend.
The database failure combines an overly strict schema comparison with a genuine
pre-existing migration-history continuity problem. Production database compatibility
is not established and should be checked before deploying binaries.

### Evidence that the failures predate security changes

- Pre-security HEAD is `3d7e67d674a84a38b8425a1f8029468a68b35178`, committed 28 November 2026 at 20:27:06 Asia/Colombo. The recent security changes remain working-tree changes after that commit.
- Built an isolated, source-only copy of that commit and ran the original `CompatibilityTests.cs` against the original baselines. Credential-bearing configuration and publish profiles were excluded; the isolated host used a disposable JWT key and an unusable SQL connection. A minimal test project ran the unchanged compatibility tests without unrelated integration suites.
- Current checkout: two compatibility failures and one pass. Isolated pre-security source: the same two failures at the same assertions and one pass.
- Captured OpenAPI from both local processes: semantically identical. Generated relational schema and enumerated migration IDs from both sources: identical. SQL generation and migration enumeration do not open a database connection.
- Controllers, models, services, EF context/migrations, compatibility tests, and baselines have no working-tree changes from pre-security HEAD.
- Git dates the optional review status filter to `3a157cf` on 15 November 2026, `IsFullImage` to `4bb581d` on 21 November, and the migration reset to `3d7e67d` on 28 November. Baselines were last changed in `6138ff1` on 14 November.

### Exact review endpoint difference and frontend impact

`GET /api/admin/reviews` retains the original optional parameters:
`isApproved` (boolean), `skip` (integer, 0..2147483647, default 0), and
`take` (integer, 1..100, default 20). It adds one optional string query parameter,
`status`, validated by `^(Pending|Approved|Rejected)$`. No existing parameter,
range, default, method, route, or declared response changed at this endpoint.
Admin authorization remains required; the status-update PATCH route is unchanged.

`AdminReviewsController.Get` forwards the filter to `ReviewService.GetAllAsync`.
Omitting status retains the unfiltered list. The legacy `isApproved=true` filter
still selects Approved; `false` selects statuses other than Approved. When both
parameters are supplied the service intersects the filters, so contradictory
values return no matching rows. Invalid status produces request validation failure.
The return remains a paginated array of review objects, without a new wrapper.

Source comparison with the baseline-era commit `6138ff1` also identifies payload
additions that Swagger does not describe: productName (nullable string),
reviewerName (string), status (string), updatedAt (nullable timestamp), and images
(string array). The original id, productId, rating, comment, isVerifiedPurchase,
and createdAt fields remain. These additions predate security hardening and match
the newer admin/customer review interfaces. Ordinary JavaScript clients ignore
unknown response fields; a client with strict unknown-field rejection would need
its decoder updated. The inspected local Angular interfaces do not impose that
kind of runtime response rejection.

The available local frontend sources are under
`F:/bissness software/v2/the-secret-admin/the-secret-admin`:

- Admin `src/app/core/services/admin-api.ts` sends optional status plus skip/take. Its review page filters Pending, Approved, and Rejected separately and calls the unchanged moderation PATCH. Removing the added filter would silently break moderation filtering for this frontend.
- Customer `customer-web/src/app/features/catalog/reviews/reviews-api.ts` uses `/api/products/{id}/reviews/page`, `/api/reviews/mine`, `/api/reviews/{id}`, and photo endpoints; it does not call the admin list. No direct customer API break is introduced by the optional admin filter.
- Both current and isolated pre-security hosts returned 401 for anonymous and invalid-token access to the admin dashboard. This was checked separately because the failing baseline assertion stops the original test before its authorization assertions.
- Swagger declares only a 200 description for the admin list; it does not include a typed review response schema. Consequently a passing OpenAPI comparison alone would not prove payload compatibility. Source review and behavioral tests provide additional evidence, but no live frontend/production end-to-end test was performed.

The test uses deep equality for every existing path object. It therefore rejects
the added optional parameter even though its comment says additions are permitted.
Keep the status feature. Recommended test repair is directional compatibility
checking: preserve old methods and parameters, constraints, defaults, and response
contracts, allow reviewed optional additions, and add explicit tests for each
status and legacy isApproved behavior. Do not replace the full baseline merely to
make this assertion pass.

### Further OpenAPI differences hidden by the first failure

An exhaustive comparison of existing baseline paths and component schemas found
these additional differences, all also present in the pre-security capture:

- Both `/api/checkout/fulfilment-options` and `/api/checkout/fulfillment-options` add optional `cartItemIds` (array of int32) and `quantity` (int32, default 1) query parameters. Existing parameters are preserved.
- `/api/users/me` adds a PUT operation using `UpdateCustomerProfileRequest`; the existing operations are preserved.
- `AddCartItemRequest`, `CheckoutCartItem`, and `CheckoutRequest` add nullable int32 `productVariantId`, minimum 1 and maximum 2147483647.
- `AssignDeliveryRequest` drops the required list containing riderName/riderPhone, removes their minimum length 1, marks them nullable, and adds nullable int32 `deliveryStaffId` with range 1..2147483647. This expands the request contract for staff-based assignment; existing clients can still supply the rider fields. Service-level assignment rules need their own regression coverage.
- `BannerRequest` adds boolean `isFullImage`; `DeliveryPolicyRequest` adds nullable int32 `standardMinDeliveryDays` and `standardMaxDeliveryDays`, range 0..180; `InitiatePaymentRequest` adds nullable double `expectedAmount`; `UserResponse` adds nullable date `dateOfBirth`.

No original path, method, or component schema was removed in this comparison.
The generated `artifacts/compatibility-investigation/openapi-differences.json`
contains the exact before/after JSON, including the complete parameter arrays.
It covers the original test's comparison surface; wholly new paths/schemas are
allowed by that test and were not treated as failures. These observations do not
establish that every newer business workflow behaves identically to the old version.

### Exact MarketingBanners schema difference

The baseline CREATE TABLE contains 18 columns. The current model contains those
same columns, types, nullability, string lengths, existing defaults, and primary
key, plus `[IsFullImage] bit NOT NULL` immediately after Id. There is no DEFAULT
constraint on that column in the current generated create-schema statement.
The existing `(Position, IsActive, DisplayOrder, Id)` banner index is unchanged.

The historical `20261121171502_AddFullImageBanners` migration in `4bb581d` added
the column with `defaultValue: false`, which would initialize existing banners
as ordinary image-with-text banners. That historical upgrade is not equivalent
to executing the current fresh-create script against an occupied database.

`MarketingService` materializes MarketingBanner entities and maps IsFullImage
into both public and admin responses. If production lacks the column, public
`/api/banners` (also `/api/marketing/banners`) and admin banner queries can fail
with SQL missing-column errors. This can break customer home-page banners and
admin marketing screens. It would not directly delete existing records.
Both local frontends already contain optional `isFullImage` support; the admin
editor defaults missing values to false. With a matching schema, the added field
is compatible with the inspected frontend code.

The schema test splits the old schema into complete GO-delimited statements and
requires each complete old CREATE TABLE string to occur in the new script.
An inserted column makes that substring check fail even when all old columns
are preserved. Repair should compare relational columns/constraints and approved
extensions instead of requiring identical complete CREATE TABLE text. Keep a
separate migration-continuity check; do not allow schema additions to mask it.

### Other schema differences and production risks

The baseline describes 25 tables; the current model describes 71. All 25 baseline
table names remain. Eleven existing table definitions differ. After ignoring
punctuation changes at the ends of constraint lines, no baseline column/type was
removed or changed in these tables; the additions are:

- MarketingBanners: IsFullImage (bit NOT NULL).
- StoreSettings: WebsiteUrl/LogoUrl (nvarchar(2048) NULL), PrimaryColor/AccentColor (nvarchar(7) NULL), IsAiChatEnabled/IsSupportChatEnabled (bit NOT NULL), PaymentConfigurationJson (nvarchar(max) NULL).
- Users: DateOfBirth (date NULL).
- Orders: CodFee (decimal(18,2) NOT NULL).
- DeliveryPolicies: StandardMinDeliveryDays/StandardMaxDeliveryDays (int NULL).
- Products: SellerVendorId (int NULL), HasVariants (bit NOT NULL), and a restrictive SellerVendorId foreign key to Vendors.
- Deliveries: DeliveryStaffId (int NULL) and a restrictive foreign key to DeliveryStaff.
- Payments: BillingName (nvarchar(150) NULL), BillingEmail (nvarchar(255) NULL).
- CartItems: ProductVariantId (int NULL).
- ProductReviews: Images (nvarchar(max) NOT NULL).
- OrderItems: SellerVendorId/ProductVariantId (int NULL).

The old unique index `IX_CartItems_CartId_ProductId` is replaced by
`IX_CartItems_CartId_ProductId_ProductVariantId` on all three columns. Retaining
only the old production index could reject multiple variants of the same product
in one cart. This is a meaningful uniqueness change requiring targeted regression
coverage, rather than an arbitrary formatting difference to accept.

Forty-six additional tables support newer vendor, customization, returns, chat,
payment, delivery, and management features. The exact table list and all changed
statement lines are in `artifacts/compatibility-investigation/schema-differences.json`.
If production still has only the baseline schema, risks extend beyond banners:
product, cart, customer, review, order, and payment queries can encounter missing
columns, and newer workflows can encounter missing tables. Deployment does not
delete those business records, but a schema-incompatible binary can make them
inaccessible through failing APIs. Conversely, if production already matches the
current model, these stale-baseline differences alone do not require a DB update.

### Migration-history continuity: deployment blocker until verified

The baseline expects 24 historical migration IDs, ending in
`20261113152849_AddBranchDistrict`. Git `4bb581d` contains 46 incremental migration
classes through AddFullImageBanners. Commit `3d7e67d` removed that chain and replaced
it with `20261126105927_InitialCreate`. The compiled assembly now contains only
that one ID. Offline generation targeting the baseline's last migration fails:
`The migration '20261113152849_AddBranchDistrict' was not found.` The original
compatibility test never reaches that assertion because its table check fails first.

The existing InitialCreate.sql gates CREATE TABLE statements on the new migration
ID, not the presence of the individual application tables. If an existing production
database has the old migration history but not this new ID, applying the new initial
migration/script can attempt to recreate existing tables and fail. The same concern
applies to a database created outside EF that has those tables without the new ID.
Do not execute this script, mark the new migration applied, delete migration-history
rows, drop/recreate the DB, or run database update as a shortcut.

`HasPendingModelChanges()` is false for both source versions. That only establishes
model/snapshot consistency; it says nothing about the actual production database
or whether its history matches the replacement migration. Application startup
still does not apply migrations, so deploying binaries alone will not automatically
recreate tables. It also will not repair a missing column or migrate old data.

Recommended next steps, in order:

1. Have the database owner inspect the production schema and __EFMigrationsHistory without changing data. `deployment/inspect-production-schema.sql` is a read-only metadata checklist for manual use; it was not executed. Compare all mapped tables/columns, cart index keys, and relevant constraints with the offline generated schema.
2. If production has the historical migration chain, review restoring the original migration/designer chain from Git before planning any future upgrade. Prefer preserving established IDs over inventing another initial migration. Check the model and snapshot after restoration and generate reviewed upgrade SQL offline. No restoration or new migration was performed here.
3. If production was intentionally created with the new InitialCreate migration, confirm its recorded ID and complete schema match. If all required features already exist, no schema update is justified solely by the security changes or stale baselines.
4. For genuinely missing features, prepare a separately approved, data-preserving upgrade after reconciling history. For IsFullImage, preserve existing banner behavior by backfilling false using the reviewed historical upgrade pattern. Validate changes against a disposable restored copy and back up production before any approved change.
5. Repair compatibility tests narrowly after deciding the supported contract/schema and preserving migration history. Add status-filter, cart-variant uniqueness, banner serialization, and older-schema upgrade regression checks. Keep baselines unchanged during investigation.

EF's idempotent scripts use migration history, not an automatic reconciliation of
existing tables: [Microsoft guidance](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying).

### Test results and limits

- Current Release CompatibilityTests: 1 passed, 2 failed, exactly the reported endpoint/schema failures.
- Isolated pre-security Release CompatibilityTests: 1 passed, 2 failed, same assertions. The source projects compiled successfully.
- Backend CustomerPurchaseReviewTests and ReviewPhotoTests: all 8 passed, including approved-only public visibility, eligibility, ownership, and photo moderation.
- Admin frontend reviews.spec.ts and banner-collection.component.spec.ts: all 9 passed. Additional marketing.spec.ts: all 4 passed, including full-image banner save behavior.
- Customer frontend reviews.spec.ts and marketing-banner.component.spec.ts: all 10 passed in ChromeHeadless. Non-fatal warnings included a fixture image 404 and delayed Chrome shutdown; admin build emitted existing Sass deprecations.
- Local standalone authorization probes: anonymous and invalid-token admin requests returned 401 for both source versions.
- Offline schema probes: identical generated SQL/migration IDs, no pending model/snapshot changes, unresolved historical migration target in both versions.

Commands and local evidence are under the Git-ignored
`artifacts/compatibility-investigation/` directory. No live database, hosting
configuration, baseline, migration, runtime target, or application source was
modified for this investigation. The only reviewable repository additions for
this investigation are this report section and the optional read-only metadata SQL.
Existing security changes remain intact.

### Hosting and runtime follow-up

SmarterASP.NET's [public hosting page](https://www.smarterasp.net/asp.net_hosting)
explicitly advertises .NET 10.x support. This does not confirm the installed runtime,
ASP.NET Core hosting bundle, architecture, or account settings on the specific
win8163/site1 server. Keep net8.0 unchanged in this investigation. Confirm that
account's support, then plan a separate .NET 10 upgrade with package updates,
Release builds, compatibility tests, and staging validation before deployment.

No browser/computer-control tool is available in this session, so the SmarterASP.NET
site1 physical root, screenshot, and live web.config backup could not be obtained.
The local publish-folder web.config is not evidence of hosting state. Privately
back up the actual hosting file before any approved deployment, preserve its
environment settings, and verify the Web Deploy preview's skip rules.

Configure separate exact HTTPS customer/admin origins when those URLs are known.
The current production validator requires at least one valid HTTPS public origin.
For a backend-only readiness check before the frontends exist, allowing only the
API's own actual HTTPS origin would satisfy that validator while granting no CORS
access to a future different frontend. It is not a substitute for configuring the
real frontend origins before browser integration. No hosting value was changed.

## Read-only production database verification — 28 November 2026

Verdict: the current EF Core model is structurally compatible with
`db_ad175e_thesecretdb`. No database schema change or migration-history change is
required for deploying the current backend binaries. This is a database-compatibility
conclusion, not authorization to publish or a substitute for deployment configuration
and application smoke tests. No deployment was performed.

### Scope and connection safety

Used the existing private local connection, without printing its value, to inspect
the explicitly named production database. The inspection client required
`Encrypt=True;TrustServerCertificate=False`, used ApplicationIntent=ReadOnly, and
did not fall back to bypassing certificate validation. The certificate-validating
connection succeeded from this machine with the current .NET 8/SQL client stack.
Neither the saved connection nor production hosting configuration was changed.
The hosting machine's trust store and final connection configuration still require
their own verification.

Executed only SELECT statements over SQL Server metadata and __EFMigrationsHistory.
No product, customer, order, payment, permission, or other business records were
queried. No migration, DDL, DML, history update, seeding, deletion, backup/restore,
or table recreation was executed. CRUD permissions below were inspected using
HAS_PERMS_BY_NAME, not tested with writes.

SQL Server reports version 16.0.4145.4, database compatibility level 160, ONLINE
state, and SQL_Latin1_General_CP1_CI_AS collation. VIEW DEFINITION permission was
available, allowing comparison of the complete visible database schema. The
inspection login reports SELECT/INSERT/UPDATE/DELETE permissions on every mapped
table. Those results apply to this login; configure the intended hosting connection
privately and preserve an appropriate permission scope.

### Complete model-to-production comparison

Compared the current EF **design-time relational model**, rather than the stale
25-table compatibility baseline, with production metadata. This comparison includes
SQL column types and lengths, decimal precision/scale, nullability, identity,
computed expressions/persistence, defaults, primary/unique keys, indexes and key
order/uniqueness/filter/direction, foreign-key columns/actions/trust/enabled state,
and check expressions/enabled/trusted state.

- All 71 mapped application tables exist in dbo.
- All 702 mapped columns exist with matching store types, lengths, precision/scale, nullability, identity and computed-column behavior. No extra columns exist within the mapped tables.
- All 71 primary keys match.
- All 128 model indexes match semantically and are enabled, including uniqueness, key order, sort direction, and filters. There is no additional restrictive unique index on mapped tables.
- All 102 model foreign-key constraints match and are enabled/trusted.
- All 11 check constraints are present, enabled/trusted, and semantically equivalent.
- No application-table triggers, row-level security predicates, or temporal-table mappings were found.
- The model/snapshot comparison reports no pending model changes.
- After reviewing equivalent SQL representations and retained historical defaults, no unresolved mapped-schema discrepancy remains.

MarketingBanners.IsFullImage is bit NOT NULL, with a retained production default
`CONVERT(bit,0)`. All 19 current banner columns match. The original missing-column
deployment concern is resolved; no banner backfill or column addition is needed.

CartItems has the expected unfiltered unique index on
`(CartId, ProductId, ProductVariantId)`. The obsolete unique index on only
`(CartId, ProductId)` is absent. The earlier concern about variant cart inserts
being blocked by the old two-column index is therefore resolved at schema level.

### Compatible physical differences retained

Forty-five mapped columns have historical server defaults that are absent from
the fresh-create model, for example banner IsFullImage=false, review Images='[]',
and historical status/flag defaults. Their column types and nullability match.
These additional defaults do not require removing or rewriting them: EF supplies
values for these non-generated properties, and the established defaults remain
available to existing insert paths that omit such columns.

Four other default spellings initially differed textually but express the same
configured bit value: SQL Server CONVERT(bit,0/1) versus model bool/CAST(bit).
Seventy-six model Restrict foreign keys are represented as NO_ACTION in SQL Server,
the provider's supported equivalent. Six check definitions differ only through
SQL Server normalization: BETWEEN becomes inclusive >= / <= comparisons and the
bounded CASE 0/1 sum gains grouping parentheses. These were reviewed against the
exact captured expression pairs; the remaining five checks match after ordinary
parentheses/whitespace normalization. None is an outstanding schema blocker.

SQL Server uses NO ACTION for Restrict because it does not support ON DELETE
RESTRICT: [Microsoft provider guidance](https://learn.microsoft.com/en-us/ef/core/saving/cascade-delete).

Production contains 75 tables: the 71 model tables, __EFMigrationsHistory, and
three retained application tables outside the current model:

- CakeCatalogValues, with its own self-referencing parent foreign key.
- LegacyPermissionAuditLogs, with an enabled/trusted NO_ACTION foreign key to Users.
- LegacyRolePermissionOverrides.

These tables and all their data were left intact. The current application source
does not map/reference those table names. The legacy audit foreign key can restrict
a future physical Users deletion; no current user hard-delete call was found.
Do not drop the tables or their constraints to make the database resemble a fresh
create script. Whether a future feature should expose retained legacy records is
an application/data review, not a prerequisite to satisfying the current EF model.
Business-record contents and entitlement equivalence were not inspected.

### Complete migration-history comparison

Production contains 48 migration-history rows:

- All 46 incremental migration IDs in Git commit 4bb581d are present; none is missing.
- Those 46 ProductVersion values match their historical Git designers exactly: 13 are 10.0.13 and 33 are 8.0.33.
- Production additionally contains `20261117083636_AddCakeCatalogHierarchyAndDefaultPackages` (8.0.33), whose source was not found in the reachable Git history.
- Production also contains the current `20261126105927_InitialCreate` (8.0.33).
- Total production versions: 13 rows at 10.0.13 and 35 at 8.0.33.

The current compiled migration assembly contains only InitialCreate, and that ID
is already recorded in production. The set of current assembly IDs absent from
production is empty. Forty-seven recorded historical IDs are not compiled into
the current assembly. This is a source-history/audit gap, not a missing physical
schema upgrade: every mapped object was independently verified above. The EF
model, context, and model snapshot are unchanged between the last historical Git
chain and the reset commit; the reset primarily changed migration source/history
representation.

The previous conditional warning about a fresh initial migration trying to recreate
tables does not apply as an unrecorded-current-ID scenario for this inspected
database: InitialCreate is already recorded. A history row alone cannot establish
how it was recorded or prove schema correctness; the independent full metadata
comparison supplies that evidence. No migration was executed to test the history.

Mixed ProductVersion rows describe the tooling versions that recorded migrations;
they are not a database-wide instruction to upgrade/downgrade EF or rewrite old
rows. Current EF 8 relational expectations match the inspected SQL Server schema.
Keep all 48 rows unchanged. Recover missing historical source and document the
extra cake migration before planning future schema changes. Do not blindly restore
or replace the migration chain in this production preparation.

Full captured history, historical Git manifest, relational model, metadata, and
comparison findings are in the Git-ignored directory
`artifacts/compatibility-investigation/production-comparison/`:
`production-metadata.json`, `historical-git-migrations.json`, `expected-model.json`,
`comparison.json`, and `reviewed-check-equivalences.json`. These contain schema
metadata/history, not credentials or business records.

### Deployment decision and remaining gates

No database change is justified for the current release. Deploying the existing
model does not require applying InitialCreate, re-adding IsFullImage, changing the
cart index, rewriting __EFMigrationsHistory, removing extra defaults, or deleting
legacy tables. Keep automatic migrations and database publishing disabled.

Remaining release and operational concerns are separate from schema compatibility:

1. The two stale compatibility-baseline tests remain red. Their baseline equality and historical-target assertions need a reviewed test/source-history repair; they are not evidence that production lacks current columns. No baseline was changed here.
2. Recover/document historical migration source, especially the extra cake-catalog migration, before future database work. Missing source is a maintenance risk; it does not require a production history edit for this binary-only deployment.
3. Verify actual SmarterASP.NET site root/bindings, hosting web.config backup and preservation, private Production environment variables/JWT key, exact customer/admin origins, Data Protection/upload storage permissions, and Web Deploy preview. Those hosting account settings were not inspected by the SQL probe.
4. Resolve the .NET 8 support lifecycle and supported-host-runtime upgrade plan separately. No framework or package upgrade was made here.
5. Validate the intended hosting connection's TLS behavior; local certificate validation passed, but no live hosting connection setting was changed.
6. Test normal business workflows after an explicitly approved deployment, or against a separately approved restored staging database. No production write workflow or business-record correctness test was performed.

Only this report and Git-ignored investigation artifacts were changed for this
continuation. Application source, migrations, baselines, production schema/history,
and all business records were preserved.

Validation during this continuation:

- Complete metadata comparison: zero unresolved schema differences, zero missing historical Git IDs, and zero current assembly IDs absent from production history.
- Reran Release CompatibilityTests with ProductionDeploymentTests: five passed, the two known baseline tests failed, and one missing-connection negative test hit its 30-second subprocess-exit timeout.
- An isolated direct subprocess probe emitted the expected missing-connection validation and exited nonzero. Reran all four negative configuration cases: all four passed. No application/test source was changed; the intermittent process-timing failure was not reproduced in that focused rerun and should be monitored when stabilizing release CI.
- `git diff --check` passed. No production write test or migration was used for validation.
