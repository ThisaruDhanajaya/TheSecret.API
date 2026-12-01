# Admin analytics

`IAnalyticsService` is registered as scoped in `TheSecret.API/Program.cs` and uses the existing
SQL Server `ApplicationDbContext`. The implementation uses the existing DbSets
and schema; no migration is needed.

All four GET endpoints require an authenticated Admin cookie or JWT bearer token:

- `/api/admin/analytics/revenue`: daily `date`, `revenue`, `paymentCount`, and `currency`.
- `/api/admin/analytics/orders`: `totalOrders`, `paidOrders`, and `statusCounts`
  containing each stored status and its `orderCount`.
- `/api/admin/analytics/top-products`: product ID/name, `unitsSold`, `salesAmount`,
  and `currency`. Use `limit=10` by default, between 1 and 100. Results rank by
  units sold, then sales amount, then product ID.
- `/api/admin/analytics/category-sales`: category ID/name, `unitsSold`,
  `salesAmount`, and `currency`. Uncategorized products have a null category ID
  and the name `Uncategorized`. Results rank by sales amount, units, and category ID.

For example:

```http
GET /api/admin/analytics/revenue?from=2026-01-10&to=2026-01-13
Authorization: Bearer <accessToken>
```

`from` and `to` are inclusive UTC calendar dates (`yyyy-MM-dd`). If omitted, `to`
defaults to today in UTC and `from` defaults to 29 days before `to`. A range can
contain at most 366 dates. Invalid dates, reversed ranges, or invalid limits
return 400. Anonymous requests return 401 and Customers return 403. Cancellation
is passed to every database operation.

Revenue sums payments whose current status is `Paid` and currency is `LKR`.
It groups by `PaidAt`, falling back to `CreatedAt` when no paid timestamp exists.
Every date in the range is returned, including zero-value days. Pending, failed,
refunded, and other-currency payments are excluded. This is a sum of payments
currently marked Paid, not a separate refund ledger.

Order statistics filter by `Order.CreatedAt`. A paid order here means an order
with at least one payment currently marked Paid in LKR; this includes partial
payments and does not verify that receipts cover the full order amount. All
stored order statuses are retained, including custom statuses.

Product and category sales use the same order-date filter and successful-payment
rule. Each order item contributes once even when its order has multiple paid
payments. Sales sum the captured `OrderItem.LineTotal`, and units sum item
quantities. These merchandise totals are assumed to be LKR; they are not a
currency conversion or allocation of partial payments. They can differ from cash
receipts, which use payment timestamps and amounts. Product/category names and
category membership use the current catalog records. Revenue and sales eligibility
use the current payment status, so later payment/status changes can change a
historical result.

Analytics reads SQL tables. The existing in-memory auth/product/address services
are not automatically included in these totals.

## Verification

Run from the API directory on a Windows machine with SQL Server LocalDB:

```powershell
dotnet run --project TheSecret.Tests/Integration/Analytics/AnalyticsChecks.csproj
```

The checks create a uniquely named, isolated LocalDB database, apply migrations,
seed known fixtures, verify SQL aggregation and date boundaries, test cancellation,
and exercise all four endpoints as anonymous, Customer, and Admin callers. They
also check invalid query responses and the default date range. The temporary API
process and test database are removed in cleanup. Development application data
is not modified.
