# Backend management modules

The API uses the existing API ? Services ? Data ? Models structure. FAQ endpoints access Data directly, matching the requested layers.

## Routes

- Email: `POST /api/admin/emails/send`, `GET /api/admin/emails/history` (latest 100).
- Vendors: CRUD at `/api/admin/vendors`; DELETE deactivates. `GET /{id}/assignments` lists product and branch links. `PUT /{id}/products` accepts `productId`, `purchasePrice`, and optional `leadTimeDays`. `DELETE /{id}/products/{productId}` disables that link. `PUT` and `DELETE /{id}/branches/{branchId}` activate or deactivate branch assignments. Admins can `PUT` or `DELETE /{id}/users/{userId}` to grant or revoke an existing Vendor user's access.
- Chat: `GET /api/chat/conversations` is the admin inbox. `GET` and `POST /api/chat/conversations/{customerId}/messages` read or send messages. GET accepts `afterId` and returns up to 100 messages in ID order; continue with the last ID to retrieve more. Customers can access only their own conversation.
- Order Q&A: `/api/support/orders/{orderId}/questions`, `/api/support/inbox`, `/api/support/questions/{questionId}/replies`, and PATCH `/api/support/questions/{questionId}/assign-vendor` or `/status`. Customers must own the order. A vendor assignment requires an order item and an available vendor/product link. Vendor replies are internal; admins can set `isInternal: true` to reply privately to vendors. Customers never receive internal replies. Vendor access also requires an active vendor and active user access link.
- FAQs: public `GET /api/support/faqs?category=Shipping`; management `GET /api/support/faqs/admin`, `POST /api/support/faqs`, `PUT` or `DELETE /api/support/faqs/{id}`. Categories are text fields; DELETE unpublishes the FAQ.
- Calendar: CRUD at `/api/admin/calendar`. List queries require UTC `start` and `end`, optionally `search` and `category`. Events can link an order, vendor, and branch. Category `Delivery` supports delivery schedules through the order link. Events are maintained explicitly; order creation does not automatically create calendar events. Maximum query range: 366 days.
- Tasks: CRUD at `/api/admin/tasks`; list filters: `status`, `assigneeId`. Fields: `title`, `description`, `priority`, `status`, `assignedToUserId`, `dueAt`. Priorities: `Low`, `Normal`, `High`, `Urgent`; statuses: `Pending`, `InProgress`, `Completed`, `Cancelled`. Assignees must be active Admin users; due dates must be UTC.
- Permissions: `GET /api/admin/permissions` lists roles and permissions; `GET /roles/{role}` returns effective grants; `PUT /roles/{role}/{permission}` accepts `{ "isGranted": false }`; `GET /audit?afterId=0` returns up to 100 changes, including actor and previous/new values.

## Authorization

Admins receive the eight module permissions by default; Customer and Vendor receive none of the management permissions by default. Persisted overrides take effect on subsequent checks without refreshing a token. Email, vendor, FAQ, calendar, and task management use permission policies, so an Admin can explicitly delegate a module to another role. Permission administration remains Admin-only and cannot be revoked or delegated. Chat staff access and Q&A administration additionally require the Admin role; customer ownership and vendor assignment rules always apply. Existing unrelated API modules retain their existing authorization.

## SignalR

Connect to `/hubs/chat` using the existing authentication cookie or JWT. Browser WebSocket clients can pass a JWT as the `access_token` query parameter on this hub path. Authentication expiry closes the connection.

Customers automatically join their own conversation. Admins call `JoinConversation(customerId)` or `LeaveConversation(customerId)`. Both roles can invoke `SendMessage(customerId, message)`; the server validates ownership or admin permission before persisting. Subscribe to `MessageReceived` for delivery from either the hub or REST endpoint. Use history to recover after reconnecting. Admins discover conversations through the inbox. Admin broadcasts stop when the role's chat permission is revoked. Deployment across multiple API instances requires a SignalR scale-out service or backplane.

## Configuration and database

Configure SMTP with `EmailSettings:Host`, `Port`, `Username`, `Password`, `FromEmail`, `FromName`, and `EnableSsl`. Use environment variables such as `EmailSettings__Password` or user secrets for credentials. Sending persists a Pending record before contacting SMTP and then records Sent or Failed. SMTP acceptance does not confirm delivery to the recipient. SMTP failures return 502 and appear in history without exposing server diagnostics.

Apply the additive migration before using the management routes:

```powershell
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API
```

Set `Jwt__SigningKey` as required by the existing startup validation. The migration adds all management tables and leaves existing application tables intact. It has been exercised on disposable LocalDB databases; the application's configured database is not changed by the tests.

## Verification

```powershell
dotnet build TheSecret.API.sln
dotnet test TheSecret.Tests/TheSecret.Tests.csproj --no-build --filter "FullyQualifiedName~ManagementModuleTests|FullyQualifiedName~ManagementHttpTests|FullyQualifiedName~CompatibilityTests"
```

The focused tests cover permissions, audit records, ownership, internal Q&A replies, vendor assignments, task validation, calendar overlap, failed email history, and migration/model consistency. The HTTP test applies migrations to a unique disposable SQL Server LocalDB database and exercises real JWT authentication, REST routes, and SignalR WebSocket delivery. It requires Windows SQL Server LocalDB. Original schema statements, historical migrations, existing OpenAPI contracts, and anonymous authorization remain checked by the compatibility suite; additional tables and endpoints are permitted.
