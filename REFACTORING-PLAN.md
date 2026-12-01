# Multi-project refactoring plan

## Baseline findings

- The working tree was clean. The application targets .NET 8; the parent pins SDK 8.0.400 with latest-patch roll-forward (installed: 8.0.427). Baseline API build passed with zero warnings/errors.
- One Web SDK project owns controllers, 27 entity files, DTOs, direct EF Core services, configuration, SQL Server mappings and historical migrations. There is no repository abstraction or AutoMapper profile to preserve.
- Authentication uses cookie-or-bearer selection, persisted session validation, JWT HS256 validation, role authorization and ASP.NET Identity password hashing. The existing startup has no CORS registration.
- Existing tests are 17 standalone executable check projects, using disposable LocalDB/SQL Express databases. Several launch the API using assembly locations or paths that must change when assemblies split.
- Marketing DTO validation depends on IConfiguration, product image contracts use IFormFile, and some controllers share internal service helpers. These dependencies must remain available without referencing the host from libraries.
- Uploaded media exists under App_Data and must move with the API content root. The existing UserSecretsId and ignored development settings must follow the host unchanged.

## Planned sequence

1. Capture compatibility baselines before moving files: API contracts and SQL Server schema/migration SQL. Inventory all source moves.
2. Create Models, Utility, Data and Services class libraries targeting net8.0, and a Tests project. Keep all projects inside the existing Git root, with TheSecret.API.sln as the solution name.
3. Move entities/DTOs, then DbContext/migrations, then service interfaces/implementations and shared utilities. Preserve SQL model configuration and all migration IDs/operations.
4. Keep host startup, controllers, exception middleware and runtime settings in API. Move service-consumed options to Models/Configuration to avoid a host dependency. Preserve registrations, authentication and middleware order.
5. Update namespaces (including snapshot entity identity strings), references, test discovery/launch paths and documentation. Do not introduce repositories, modules or automatic database migrations.
6. Restore/build the entire solution, run compatibility checks and all existing executable checks against their own disposable databases; report actual results and any environment limitations.

## Dependency direction

- Models has no project references.
- Utility references Models only when required by existing helpers.
- Data references Models.
- Services references Data, Models and Utility.
- API references Services, Data, Models and Utility.
- Tests references API and the libraries, and orchestrates existing check executables.

No operation targets or migrates the configured application database. Database-dependent checks retain their generated disposable database names and cleanup.
