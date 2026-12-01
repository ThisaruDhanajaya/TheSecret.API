# Local authentication

`POST /api/auth/register` creates a Customer. Public requests cannot choose an Admin role.
Users are saved in SQL Server through the scoped `ApplicationDbContext`. Registration
commits the user before returning 201, and login reads the saved password hash.
Accounts and their IDs survive API restarts. Products, addresses, carts and the
other implemented business APIs also use SQL; see [SQL-PERSISTENCE.md](SQL-PERSISTENCE.md).

Apply the `PersistUserAuthentication` migration before starting the updated API:

```powershell
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API -- --environment Development
dotnet run --project TheSecret.API --launch-profile http
```

The migration adds a computed, trimmed uppercase email and a unique index. Existing
users are preserved; duplicate emails must be resolved before applying it to a
database containing duplicates. Concurrent duplicate registrations return 409.
Passwords use ASP.NET Core Identity hashes and are never returned in responses.
Accounts created by the old in-memory implementation must be registered once again;
those temporary accounts were never saved in SQL.

`POST /api/auth/login` accepts an email and password for either role:

```json
{
  "email": "customer@example.com",
  "password": "ExamplePass123!"
}
```

Register the customer first. A successful login returns HTTP 200 with the user and
role, and sets an HttpOnly session cookie. Postman retains that cookie. Login does
not return a JWT. Incorrect credentials return HTTP 401 with a generic message.

`GET /api/auth/me` returns the signed-in user. `POST /api/auth/logout` clears the
cookie. Both accept an authenticated cookie or bearer token; logout clears only
the cookie and does not revoke a bearer token. The cookie expires after one hour and is
invalidated when the backend restarts through the application session version.
The saved account remains available; log in again to obtain a new session.
`POST /api/addresses` creates an address from its JSON body; `GET /api/addresses`
lists addresses without a body. `GET`, `PUT`, and `DELETE /api/addresses/{id}`
operate on one address. Log in first and retain the cookie. All address operations
use the signed-in user's ID, and another user's addresses return 404. Selecting a
default address clears that user's previous default.

These cookie sessions are for same-site clients and local Postman testing; use
HTTPS and add CSRF protection before using cookie-authenticated mutations from a
browser. Login does not add access restrictions to existing product endpoints.

## Provision a local Admin

Stop the running backend with Ctrl+C, then set server environment variables in
PowerShell. Use your own email and password; do not commit credentials to files:

```powershell
$env:Auth__Admin__Email = 'your-admin@example.com'
$taskAdminSecret = Read-Host 'Admin password (8 to 128 characters)' -AsSecureString
$taskAdminCredential = New-Object System.Management.Automation.PSCredential('admin', $taskAdminSecret)
$env:Auth__Admin__Password = $taskAdminCredential.GetNetworkCredential().Password
dotnet run --project TheSecret.API
```

Use that email and password with the same login endpoint. The response has
`"role": "Admin"`. No default Admin password is shipped. Admin credentials must
be supplied for initial provisioning only. The Admin is saved in SQL, and later
starts preserve its password and activation status. Removing the provisioning
environment variables does not delete the account or prevent login. Configuration
does not reset an existing password. If that email already belongs to a Customer,
startup fails instead of promoting that account. Without this configuration, no new
Admin account is created. The role is also recorded in the authenticated identity, so future
admin endpoints can use `[Authorize(Roles = "Admin")]`.

## JWT and the Admin dashboard

`POST /api/auth/token` accepts the same email/password JSON as login and returns
`accessToken`, `tokenType` (`Bearer`), `expiresAt`, and `user`. The token endpoint
does not set a cookie. Send the token with subsequent requests:

```http
GET /api/admin/dashboard/summary
Authorization: Bearer <accessToken>
```

Anonymous or invalid-token requests receive 401. Authenticated Customers receive
403; Admins receive 200. Existing Admin cookies also authorize this endpoint.
If a bearer header is supplied, it takes precedence over cookies. JWT validation
checks the HS256 signature, issuer, audience, expiration, server-side user role,
and the current in-memory session version. Tokens expire after 60 minutes by
default, with a 30-second validation clock tolerance. Restarting the backend
invalidates existing tokens. There is no refresh-token endpoint.

Non-secret JWT settings live under `Jwt` in `appsettings.json`. A Development
signing key was generated into this project's user-secrets store on this machine.
For another development machine, generate a key from at least 32 random bytes and
store it with `dotnet user-secrets --project TheSecret.API set 'Jwt:SigningKey' <your-generated-secret>`.
For deployment, supply `Jwt__SigningKey` through the server's secret configuration;
set `Jwt__Issuer` and `Jwt__Audience` for your clients if needed. Missing or short
signing keys fail startup. No signing key or default Admin credential is committed.

The summary returns `totalProducts`, `totalOrders`, `totalCustomers`,
`totalRevenue`, `pendingOrders`, and `pendingDeliveries`. Counts and revenue are
read from SQL through a scoped `ApplicationDbContext`, with request cancellation
passed to every query. Revenue sums `Payment.Amount` where `Status` is `Paid`;
it does not convert currencies. Customer counts use the SQL Users table, and the
registered SQL users, products and orders are included automatically.

Run the repeatable authentication persistence checks in a disposable SQL Express DB:

```powershell
dotnet run --project TheSecret.Tests/Integration/AuthPersistence/AuthPersistenceChecks.csproj
```

The harness upgrades a populated schema, checks SQL registration and password
hashes, concurrent duplicate emails, JWT/cookie authentication, deactivation,
Admin provisioning, and login after restarting the API. It removes its temporary
database and API processes; it does not write to `TheSecretDB`.
The older `TheSecret.Tests/Integration/DashboardAuthentication.ps1` requires an explicit
`-TestConnectionString` pointing to a disposable, migrated database because it
now creates persistent accounts. Configuration follows ASP.NET Core's
[JWT bearer authentication](https://learn.microsoft.com/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0)
and [policy schemes](https://learn.microsoft.com/aspnet/core/security/authentication/policyschemes)
documentation.
