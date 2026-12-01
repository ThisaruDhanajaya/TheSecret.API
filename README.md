# TheSecret backend

Bank transfer verification and COD cash collection are documented in [Payment verification](PAYMENT-VERIFICATION.md), including routes, receiving-account configuration, migrations, and tests.

Email, vendors, live chat, order Q&A, FAQs, calendar, tasks, and role permissions are covered in [Backend management modules](BACKEND-MODULES.md). These modules require the new `AddManagementModules` migration; the guide includes setup, routes, authorization rules, and validation commands.

The existing backend is organized into six .NET 8 projects. Open `TheSecret.API.sln` from this directory. The parent solution entry points also point to the relocated projects.

```text
TheSecret.API.sln
TheSecret.API/         Controllers, Middleware, Properties, Program.cs, appsettings
TheSecret.Models/      Entities, DTOs, Configuration
TheSecret.Data/        Context, Migrations
TheSecret.Services/    Interfaces, Implementations
TheSecret.Utility/     Helpers, Responses
TheSecret.Tests/       Unit, Integration, Baselines
```

From this directory:

```powershell
dotnet restore TheSecret.API.sln
dotnet build TheSecret.API.sln
dotnet test TheSecret.API.sln
dotnet run --project TheSecret.API --launch-profile http
```

Configuration still comes from the API's appsettings, development settings, user secrets, environment variables and command-line arguments in the existing order. The API retains its original UserSecretsId. Development settings and uploaded media moved with the host and remain ignored by Git. Run user-secrets commands with `--project TheSecret.API`.

## Secure backend-only deployment

The requested net8.0 target is retained. As of 28 November 2026, .NET 8 is out of
support (ended 10 November 2026). Coordinate a supported runtime upgrade with
SmarterASP.NET before treating the deployment as fully security-maintained:
[Microsoft lifecycle policy](https://learn.microsoft.com/en-us/lifecycle/products/microsoft-net-and-net-core).

The API retains its existing UserSecretsId. `WebApplication.CreateBuilder` loads
User Secrets only in Development, then environment variables override JSON and
User Secrets. No secrets belong in appsettings, publish profiles, or Git.
The tracked connection string is intentionally empty. Startup requires a private
connection string and a JWT signing key of at least 32 UTF-8 bytes.

For local development, use `dotnet user-secrets set --project TheSecret.API` with
a JSON object on standard input. Use the keys `ConnectionStrings:DefaultConnection`
and `Jwt:SigningKey`; optionally set `Hosting:AllowedOrigins:0`, SMTP credentials,
and provider keys there too. Avoid secret values in shell arguments/history.
Existing local secrets were preserved during this hardening. User Secrets are
outside the repository and are not encrypted; restrict access to the developer account.

The optional `tools/Configure-SmarterAspDatabase.ps1` helper prompts privately,
checks connectivity, and saves a Development connection. It does not migrate data.
It now validates the SQL certificate by default. Its `-TrustServerCertificate`
switch explicitly bypasses validation for that local connection only, and prints
a warning. Do not run it against production as a deployment prerequisite.

On SmarterASP.NET, configure these privately through the site's supported
environment settings, or the IIS `aspNetCore/environmentVariables` section:

- `ASPNETCORE_ENVIRONMENT=Production` (ensure `DOTNET_ENVIRONMENT` is not set to Development).
- `ConnectionStrings__DefaultConnection`: the existing production database connection.
- `Jwt__SigningKey`: the existing private production signing key. Do not generate a replacement during deployment; that would invalidate existing tokens.
- `Hosting__AllowedOrigins__0`, `Hosting__AllowedOrigins__1`, etc.: exact HTTPS **frontend** origins, without trailing slashes, paths, wildcards, or localhost. Hosting the API alone does not make its own URL a frontend origin.
- Any enabled integrations' secrets, such as `EmailSettings__Username`, `EmailSettings__Password`, `Ai__ApiKey`, and payment provider settings, using their existing configuration keys. Preserve current integration values.

`deployment/web.config.template` contains placeholders only. It is a reference
outside the API project, so it is not automatically published. On the host, merge
its environment variables into the existing IIS configuration and replace every
placeholder privately; XML-escape values (for example `&` becomes `&amp;`). Keep
the existing framework-dependent .NET 8 handler/module and DLL launch settings.
Do not commit the filled file. Host environment variables and web.config remain
sensitive plaintext accessible to administrators; use hosting access controls.

### Database transport security

The previous repository connection used `Encrypt=True;TrustServerCertificate=True`.
That encrypts traffic but does **not** validate server identity. No live connection,
certificate probe, database update, or production setting change was performed.
Ask SmarterASP.NET to confirm the correct SQL hostname, trusted certificate chain,
and SQL client compatibility. Verify `Encrypt=True;TrustServerCertificate=False`
on an approved connection before changing production; do not silently turn off
encryption or reintroduce a certificate bypass if verification fails. The helper's
new default does not prove compatibility with this hosting account.

Credentials previously committed may remain in Git history or existing publish
folders. Source cleanup does not remove those copies. Review history privately;
coordinate any credential rotation separately with explicit approval. No history
rewrite or live credential rotation is part of this preparation.

### Web Deploy1 and preservation of server files

`dilshandunith1g-002-site1 - Web Deploy1.pubxml` targets
`DeployIisAppPath=dilshandunith1g-002-site1`, with no `/API` suffix: this is the
website root in the profile. Confirm that site's actual physical root and bindings
in the hosting panel before deploying; those cannot be verified from local files.
The profile stays Release / net8.0 / framework-dependent, retains
`SkipExtraFilesOnServer=true`, excludes App_Data, and skips synchronization of
root web.config and App_Data. Publish credentials must be supplied privately;
profiles contain no usernames/passwords and `_SavePWD=false`.

`SkipExtraFilesOnServer=true` prevents deletion of destination-only files; it does
**not** prevent replacing matching files. The Web SDK normally generates or
transforms web.config during publish. Web Deploy1 now adds a specific skip rule
to retain the host's web.config and its environment variables. Other profiles,
FTP uploads, or manual folder copies do not inherit that rule and can overwrite it.
Back up the **actual hosting** web.config privately before any deployment; a local
publish copy is not a hosting backup. Retain App_Data/keys and all uploaded media,
and review the publish preview for unexpected updates. Do not copy old secret-bearing
appsettings files from an existing publish folder. Use a fresh local staging folder.

For a first deployment the skip rule means web.config must be provisioned on the
host separately. For later runtime/module changes, review and update the preserved
host file explicitly; the skip rule will also skip legitimate web.config upgrades.
The API requires a .NET 8 hosting bundle/ASP.NET Core Module V2 and write access to
App_Data/keys and its existing upload locations. Keep those directories private.

The final Web Deploy1 rules also skip both files and directories under
`wwwroot/uploads` (request images, variant images, and uploaded product videos).
The API project excludes App_Data uploads/keys and wwwroot/uploads from publish
content. Existing custom `Media:ImageDirectory` storage must remain configured at
its existing location; if it lies outside those protected directories but inside
the site root, review a matching skip rule before deployment. Other publishing
profiles and direct file copies do not inherit Web Deploy1's preservation rules.

### Manual SmarterASP.NET configuration and approval gate

1. In the hosting panel, confirm the website's physical root/bindings and open Files → File Manager → site1. The profile targets the IIS site root, with no `/API` sub-application. Local profile inspection does not verify the hosting panel's physical mapping.
2. Privately download the actual hosting web.config and back up existing uploaded media, App_Data/keys, and current binaries. Do not save populated backups in Git or a public web directory. Keep a rollback copy; no database restore/change is required for this release.
3. Merge the required environmentVariables from `deployment/web.config.template` into the host's existing aspNetCore element. Replace placeholders privately. Set ASPNETCORE_ENVIRONMENT=Production, ensure DOTNET_ENVIRONMENT is unset or Production, preserve the existing JWT key and existing production database connection, and set the actual HTTPS customer/admin frontend origins. Remove any unused indexed origin variable rather than leaving a placeholder.
4. Retain existing SMTP, payment, AI, routing, password-recovery URL, and custom media-path settings. Their environment names follow the existing configuration keys, for example EmailSettings__Password, PayHere__MerchantSecret, Ai__ApiKey, DeliveryRouting__GoogleApiKey, PasswordRecovery__CustomerAppUrl, and Media__ImageDirectory. A backend-only deployment must not reset enabled integrations.
5. Prefer Encrypt=True;TrustServerCertificate=False after confirming the hosting machine's certificate validation. A read-only probe from this workstation succeeded with those client settings; no production connection value was changed automatically.
6. Grant the application identity the required access to the existing upload locations and App_Data/keys. These private directories must remain outside public static-file serving. For browser authentication, verify the existing frontend proxy/same-site flow or JWT flow: credentialed CORS alone does not override the retained SameSite=Lax cookie policy.
7. Select Web Deploy1, keep Remove additional files at destination unchecked, and leave database publishing/EF migration options unchecked. Supply publishing credentials privately without saving them to tracked files.
8. Inspect the deployment preview: the application DLLs should update, while web.config, App_Data (including uploads and keys), and wwwroot/uploads must not be updated or deleted. Reject the preview if these host-owned files would change. Use fresh local staging output when preparing artifacts; old publish folders may contain stale secrets/uploads.
9. Review the final readiness/test report and obtain explicit production deployment approval. This preparation does not publish automatically. The reference template is not itself a configured production web.config.
10. Only after approved deployment, recycle the application, verify HTTPS /api/health, Products/Categories, CORS for both real origins, authentication, and existing media. Confirm normal business workflows and rollback if needed; health alone does not test SQL connectivity. Preserve all 48 migration-history rows and do not run a database update command.

### .NET 10 upgrade compatibility assessment

The current target remains net8.0 and global.json still selects SDK 8.0.400 with
latestPatch roll-forward (installed SDK 8.0.427). SDK 10.0.402 is also installed
locally, but was not selected for this release. .NET 8 support ended 10 November
2026; .NET 10 is LTS through 14 November 2028. Upgrade in a separately reviewed
change: [Microsoft lifecycle](https://learn.microsoft.com/en-us/lifecycle/products/microsoft-net-and-net-core).

The inspected direct NuGet dependencies and upgrade implications are:

- Microsoft.AspNetCore.Authentication.JwtBearer 8.0.33 is referenced by both API and Services. Align both with the selected supported 10.0.x servicing release when retargeting ASP.NET Core.
- Microsoft.EntityFrameworkCore, SqlServer, Design, Tools, and test InMemory are 8.0.33. Upgrade them together to a consistent supported 10.0.x version. EF10 requires .NET 10; updating only the provider while keeping net8.0 is not a valid upgrade. The local API dotnet-tool manifest is empty; if adopting dotnet-ef, pin a compatible 10.0.x tool privately in the reviewed upgrade. [EF requirements](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/whatsnew)
- Swashbuckle.AspNetCore is 6.6.2 with Microsoft.OpenApi 1.6.14 transitively. Assess a maintained Swashbuckle 10.x release and its OpenAPI 2.x requirements as one change. The new OpenAPI type namespace/interfaces can break filters; this API currently uses AddSwaggerGen without custom OpenAPI filter implementations. Rerun the contract checks and review any document changes rather than replacing baselines. [Publisher migration guide](https://github.com/domaindrivendev/Swashbuckle.AspNetCore/blob/master/docs/migrating-to-v10.md)
- ClosedXML 0.105.1 uses .NET Standard-compatible assets and is a retention candidate, not a reason to force a package-major upgrade. Validate all XLSX/report exports, including DocumentFormat.OpenXml 3.1.1, its Framework package, ClosedXML.Parser 2.0.0, and SixLabors.Fonts 1.0.0 dependencies on Windows hosting. [Package metadata](https://www.nuget.org/packages/ClosedXML/0.105.1)
- System.Security.Cryptography.Pkcs 8.0.2 is direct in Services. Assess a supported servicing version compatible with the new target and test payment signature/callback behavior; do not infer support from a successful assembly load alone.
- Microsoft.NET.Test.Sdk 17.11.1, xunit 2.9.2, and xunit.runner.visualstudio 2.8.2 need runner compatibility validation with SDK 10. Retain the current VSTest/xUnit model initially; adopting xUnit v3 or Microsoft.Testing.Platform is a separate change.
- The resolved graph also contains Microsoft.Data.SqlClient 5.1.9 / native SNI 5.1.2. IdentityModel/JWT resolve to 7.7.3 in API/Services/tests and 6.35.0 in the Data-only/tool graph. Review their newly resolved versions under EF/JWT 10 rather than forcing isolated transitive upgrades. Validate TLS, SQL authentication, JWT algorithms/claims, and native runtime assets on the target IIS architecture.

Assessment commands `dotnet list TheSecret.API.sln package --include-transitive
--format json` and `--vulnerable --include-transitive --format json` completed.
The configured vulnerability feed reported no vulnerable packages at inspection
time. This is a point-in-time advisory result, not proof that the unsupported
.NET 8 runtime remains security-maintained. Full reports are in Git-ignored
`artifacts/compatibility-investigation/release-package-*.json`. No package version
was changed for this assessment.

Application-specific upgrade checks:

- Review both .NET 9 and 10 breaking changes when moving directly from 8. The current custom cookie handlers already return 401/403 for APIs; verify authentication, expiration, redirects, SignalR token expiry, and CORS with the real frontend topology. [ASP.NET changes](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/10/overview)
- ApiExceptionHandler returns true for handled exceptions and does not explicitly log them. .NET 10 suppresses handled-exception diagnostics by default; choose the intended logging/metrics behavior explicitly during upgrade so operational visibility is preserved without logging secrets. [Diagnostics change](https://learn.microsoft.com/aspnet/core/breaking-changes/10/exception-handler-diagnostics-suppressed)
- EF10 changes parameterized collection SQL and can use native JSON at SQL compatibility level 170/Azure SQL. Production is SQL Server 2022 at level 160. Retain its existing SQL compatibility and nvarchar JSON representations; compare generated queries/model metadata and do not change the database level or apply inferred migrations as part of a runtime upgrade. The new SQL client graph can also include broker/native dependencies; inspect deployment size and Windows assets. [EF10 changes](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/breaking-changes)
- Verify forwarded HTTPS headers through the actual IIS proxy. Do not trust arbitrary forwarded headers to suppress redirect failures. [Proxy trust guidance](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/8/forwarded-headers-unknown-proxies)

SmarterASP.NET publicly advertises [.NET 10 support](https://www.smarterasp.net/asp.net_hosting),
but the exact win8163 account's installed hosting bundle/runtime and architecture
remain unverified. Ask hosting support to confirm Microsoft.NETCore.App 10.x,
Microsoft.AspNetCore.App 10.x, ASP.NET Core Module V2/Hosting Bundle, supported
Windows/IIS configuration, app-pool bitness, WebSockets for chat, and storage write
permissions. Installing only a developer SDK is not a substitute for the IIS
hosting prerequisites. [IIS hosting requirements](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/iis/?view=aspnetcore-10.0)

For the separate upgrade, retarget all dependent projects/tests/tools, update the
SDK and package graph consistently, compile, run the entire suite, compare model
metadata offline, and stage against an approved disposable/restored database.
Preserve the existing key ring/JWT key and verify XLSX exports, checkout/payment
callbacks, media, and SignalR. Keep the previous binaries/configuration for rollback.
None of these assessment steps authorizes a production schema or runtime change.

No automatic migrations, EnsureCreated, EnsureDeleted, database seeding, or
startup schema updates exist in the application startup path. This preparation
adds none and does not publish the database. Leave database publishing and EF
migration options unchecked in Visual Studio. Do not run `dotnet ef database update`
as part of deployment. The existing database, data, migrations, services, and
business workflows are not changed by these configuration changes.

After approved deployment, recycle the app after setting environment variables,
verify HTTPS `/api/health`, expected frontend CORS behavior and authentication,
and test normal read/business flows against the existing database. Health confirms
process readiness only, not database connectivity. Keep the previous binaries and
private hosting configuration backup available for rollback.

Validation performed for this preparation:

- `dotnet build TheSecret.API.sln -c Release`: passed, zero errors and seven warnings in existing test code.
- ProductionDeploymentTests: all five passed. Environment-only Production startup and health work with an unusable SQL connection; CORS admits only the configured origin; missing key/connection and HTTP/wildcard origins are rejected. The local test simulates HTTPS forwarding from the loopback IIS proxy.
- AccessReviewTests, CatalogContentTests, WebsiteBrandingTests, VendorStoreTests: all 17 passed using isolated/in-memory fixtures.
- CompatibilityTests: one passed, two failed. The current OpenAPI baseline differs at `/api/admin/reviews`; the schema baseline differs for `MarketingBanners`. No controller, model, service, migration, or baseline files were changed to resolve those unrelated differences.
- Template XML, secret hygiene, Git ignore rules, evaluated MSBuild site/skip rules, sensitive publish-content exclusions, helper PowerShell syntax, and `git diff --check`: passed.

No production database connection or deployment was attempted. Database integration
suites were not run as part of these configuration checks.

`dotnet test` runs the new compatibility checks and all 17 existing executable suites. The integration suites create and delete uniquely named disposable LocalDB or SQL Express databases; they require the same installed SQL instances as before. The Postman suite also needs Node and Newman; setup is in [its README](TheSecret.Tests/Integration/Postman/README.md). Run database-independent compatibility checks with:

```powershell
dotnet test TheSecret.API.sln --filter FullyQualifiedName~CompatibilityTests
```

Four historical suites (Analytics, Coupons, Notifications, Reviews) already fail compilation against the original service contracts. Their assertions are preserved. The runner builds them separately and reports their errors as failed tests; they are excluded from the solution's build references so application builds remain usable. See [the refactoring report](REFACTORING-RESULTS.md) for validation results and limitations, and [the move inventory](MOVE-INVENTORY.txt) for individual file destinations.
