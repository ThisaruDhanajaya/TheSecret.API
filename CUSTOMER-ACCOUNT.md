# Customer account profile and returns

The customer account frontend can now edit supported profile fields and submit/view persisted return requests. All writes require the Customer role, and the authenticated identity determines ownership. Responses never expose passwords, password stamps or session secrets.

## Endpoints

- `PUT /api/users/me`: `{ fullName, phoneNumber, dateOfBirth }`. Name is required, up to 100 characters; phone is optional, validated and limited to 20 characters; date of birth is an optional ISO calendar date that cannot be in the future. Returns the updated customer. Email, role, user ID and activation state are not writable. `GET /api/users/me` and existing auth responses include nullable `dateOfBirth`.
- `GET /api/returns?limit=20&beforeId=123`: newest requests belonging to the signed-in customer. Limit is 1–100; `beforeId` is optional and supports stable cursor pagination.
- `GET /api/returns/{id}`: one owned request, or 404. Other customers' records also return 404.
- `POST /api/returns`: `{ orderId, reason }`. Requires an owned order with status `Delivered` (also used for collected pickups) and a trimmed reason of 10–2,000 characters. Returns 201 with the persisted request and its location. A duplicate request returns 409. Invalid input/status returns 400; nonexistent or unowned orders return 404.

A request response contains `id`, `orderId`, `reason`, `status` and `createdAt` (UTC). New status is `Submitted`. Submission records a request for review; it does not approve returns, change order/payment/inventory records or issue refunds. Administrative review/refund tooling is outside this customer-account implementation.

## Persistence

Migration `20261115174218_AddCustomerAccountProfileAndReturns` adds nullable `Users.DateOfBirth` and a `CustomerReturnRequests` table. Foreign keys restrict deletion of referenced users/orders. A unique index on order ID enforces one request per order even when submissions race, and an owner/ID index supports history pagination.

The migration has been applied to the configured local development database. For another environment, apply it before starting this version:

```powershell
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API --configuration Release
```

Restarting this API invalidates old sessions through its existing session-version mechanism. The local development instance was restarted on port 5206 after migration.

## Files

- Existing: `TheSecret.API/Controllers/UsersController.cs`, `TheSecret.API/Program.cs`, `TheSecret.Data/Context/ApplicationDbContext.cs`, EF model snapshot, `TheSecret.Models/Entities/User.cs`, `TheSecret.Models/DTOs/Auth/UserResponse.cs`, `TheSecret.Models/DTOs/Users/UserProfileResponse.cs`, `TheSecret.Services/Implementations/AuthService.cs`.
- New: `TheSecret.API/Controllers/CustomerReturnsController.cs`, `TheSecret.Services/Implementations/CustomerAccountService.cs`, `TheSecret.Models/Entities/CustomerReturnRequest.cs`, `TheSecret.Models/DTOs/Users/UpdateCustomerProfileRequest.cs`, `TheSecret.Models/DTOs/Returns/CustomerReturnDtos.cs`, migration plus designer, and `TheSecret.Tests/CustomerAccountTests.cs`.

## Verification

```powershell
dotnet build TheSecret.API --configuration Release
dotnet test TheSecret.Tests/TheSecret.Tests.csproj --configuration Release --filter FullyQualifiedName~CustomerAccountTests
dotnet ef migrations has-pending-model-changes --project TheSecret.Data --startup-project TheSecret.API --configuration Release --no-build
```

The two tests exercise the real MVC routing, role authorization, validation, identity-derived ownership, mass-assignment resistance, customer isolation, duplicate handling, pagination and unchanged order/payment status. The SQL test migrates a uniquely named disposable LocalDB database, verifies persistence from a fresh context, tests the unique index and concurrent submissions, then deletes only that test database. The test-only authentication handler is defined in the test assembly and is never registered in the application.
