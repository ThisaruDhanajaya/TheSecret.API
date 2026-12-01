# Notifications

`NotificationService` is scoped and stores notifications in the SQL Server
`Notifications` table. `ApplicationDbContext.Notifications` and the service are
registered once. JWT and existing cookie authentication both work.

Authenticated endpoints always use the user ID from the validated identity:

- `GET /api/notifications?skip=0&take=50&unreadOnly=false` returns the caller's
  notifications, newest first. `take` accepts 1 to 100; `skip` must be nonnegative.
  Equal creation times are ordered by descending ID for stable pagination.
- `GET /api/notifications/unread-count` returns `{ "count": 0 }`.
- `PATCH /api/notifications/{id}/read` marks one notification as read and returns
  204. Repeating it preserves the first read timestamp.
- `PATCH /api/notifications/read-all` returns `{ "updated": 0 }` with the number
  of previously unread notifications changed.
- `DELETE /api/notifications/{id}` deletes one notification and returns 204.

Missing notifications and notifications owned by another user both return 404
for read/delete operations. Anonymous requests return 401; invalid query values
return 400. Responses contain ID, title, message, read status, creation time, and
read time. Timestamps are UTC. Every database operation accepts cancellation.

Notifications are created by trusted backend code through the scoped service:

```csharp
await notificationService.CreateAsync(
    userId,
    "Order updated",
    "Your order is being prepared.",
    cancellationToken);
```

Creation checks that the recipient exists in the active auth registry, trims
text, and requires a nonblank title up to 200 characters and a nonblank message
up to 2000 characters. It creates an unread notification. There is no public
create/send endpoint, and this implementation does not send email, SMS, or push
messages. Order placement/status and delivery changes now save notifications
inside the corresponding SQL transaction.

## Identity lifetime

`AuthService` now persists users in SQL. Notifications filter by that stable
`UserId`, so inbox history remains visible after an API restart and new login.
The legacy `SessionVersion` column remains for schema compatibility and is no
longer an ownership filter. Callers cannot choose another recipient via the
customer endpoints.

## Database and checks

`AddNotifications` creates only the Notifications table, its primary key, and a
composite recipient/session/read-state index. Apply migrations in Development:

```powershell
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API -- --environment Development
dotnet run --project TheSecret.API
```

Run the current SQL Express workflow/restart checks with:

```powershell
dotnet run --project TheSecret.Tests/Integration/Postman/PostmanChecks.csproj -- --run
```

The checks use an isolated SQL Express database and temporary API processes.
They cover recipient isolation, read counts, idempotency, JWT endpoints, actual
order/delivery notifications and inbox visibility after restart. Test data and
processes are removed in cleanup. See [TheSecret.Tests/Integration/Postman/README.md](TheSecret.Tests/Integration/Postman/README.md).
