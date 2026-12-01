# Postman API checks

The historical collection covered **90 published HTTP operations** with **147 sequential
requests**. That historical run passed **147/147**, followed by **26 SQL persistence,
restart and competing-checkout checks**. Expected rejection responses count as
passing only when the negative test explicitly expects them.

The checked workflows include registration/token/cookie login, category and product
CRUD, addresses, SQL image upload/content/primary/delete, marketing/settings,
coupon validation and checkout redemption, cart operations, server-priced orders,
cancellation/restocking, pending Card intent and COD, delivery assignment/completion,
verified-purchase reviews, notifications, dashboard, analytics, CSV and Excel exports.
Ownership and Admin authorization are checked. The previous category null error,
missing image service, placeholder profile and anonymous product writes are fixed.

Card processing requires a separate gateway integration. A Pending Card record is
not a charge and cannot be marked Paid by customer input. The tested completed
payment workflow uses COD confirmed by an Admin at delivery.

The current API has additional operations. During the multi-project refactor, this
suite's coverage guard rejected 65 uncovered operations before Newman ran. Those
operations also exist in the original API. The earlier results are historical,
not validation of the refactored application; see the root refactoring report.

## Files

- `TheSecret.API.postman_collection.json`: reusable collection; password/token
  variables are blank. Import this updated version into Postman for the new routes.
- `results/results.html`: every request's status/assertions.
- `results/results.json`: request results without credential-bearing bodies.
- `results/coverage.json`: coverage of 90/90 published operations.
- `results/persistence.json`: restart/SQL/concurrency verification result.

Tests use a uniquely named SQL Express database and separate API on a temporary
loopback port. They do not insert test records into `TheSecretDB`. Cleanup stops
the test API, drops only its generated test database and redacts runtime credentials.
The same stateful collection must be run against a fresh fixture for each full run.

## Automatic run

From the API root:

```powershell
$postmanRunnerDir = Join-Path $env:TEMP 'TheSecretNewman-6.2.3'
npm.cmd install --prefix $postmanRunnerDir newman@6.2.3 --no-audit --no-fund
dotnet run --project TheSecret.Tests/Integration/Postman/PostmanChecks.csproj -- --run
```

The harness applies all migrations, provisions real SQL users, seeds known
orders/products and runs Newman. It restarts the API against the same database,
verifies that saved records and image bytes remain accessible, then races two
customers for the last unit of stock. The loser receives 409 with its cart intact.
The API builds into an isolated output directory so the main API can remain running.

## Desktop Postman or manual runner

In terminal 1:

```powershell
dotnet run --project TheSecret.Tests/Integration/Postman/PostmanChecks.csproj
```

Import `results/TheSecret.API.runtime.postman_collection.json` into Postman and
run it once in numbered order. Its credentials are valid only for this temporary
API and database. The generated `pixel.png` supplies the upload fixture.
Alternatively, from terminal 2:

```powershell
node TheSecret.Tests/Integration/Postman/run-newman.cjs (Join-Path $env:TEMP 'TheSecretNewman-6.2.3/node_modules/newman') (Resolve-Path TheSecret.Tests/Integration/Postman).Path
```

When finished, trigger cleanup:

```powershell
$postmanRun = Get-Content TheSecret.Tests/Integration/Postman/results/ready.json -Raw | ConvertFrom-Json
New-Item -ItemType File -Path $postmanRun.stopFile -Force
```

The manual harness also cleans up after 30 minutes. For requests against the real
API at port 5206, supply your own credentials and create matching categories,
products, addresses, carts and orders. The reusable collection's fixture IDs refer
to generated test data and are not real `TheSecretDB` records. See
[SQL-PERSISTENCE.md](../../SQL-PERSISTENCE.md) for the real API workflow.
