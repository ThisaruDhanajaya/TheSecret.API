# Admin reports

The scoped `IReportService` / `ReportService` uses the existing SQL Server
DbContext and existing Orders, OrderItems, Products, Payments, and Deliveries
DbSets. No new schema or migration is required.

Admin-only GET endpoints:

- `/api/admin/reports/sales`: daily `date`, `orderCount`, `totalSales`.
- `/api/admin/reports/products`: `productId`, captured `productName`,
  `quantitySold`, and `revenue`.
- `/api/admin/reports/payments`: `paymentMethod`, `transactionCount`, `totalAmount`.
- `/api/admin/reports/deliveries`: `deliveryMethod`, `deliveryCount`, `deliveryRevenue`.

Every endpoint requires `start` and `end` as ISO 8601 timestamps. Offsets are
converted to UTC; the interval includes `start` and excludes `end`. Missing,
malformed, equal, or reversed ranges return 400. Anonymous callers receive 401;
authenticated non-Admins receive 403. Existing JWT or Admin cookie sessions work.

```http
GET /api/admin/reports/sales?start=2026-11-01T00:00:00Z&end=2026-12-01T00:00:00Z
Authorization: Bearer <accessToken>
```

Sales and product reports use `Order.CreatedAt`, exclude Cancelled orders, and
require at least one payment marked Paid. An EXISTS query prevents multiple
payments from multiplying an order or its items. Sales sum order TotalAmount;
product revenue sums captured OrderItem.LineTotal. Product groups retain the
captured product name, so historical names for one product ID may appear as
separate groups. Quantities aggregate as 64-bit integers. Aggregation runs in SQL,
with deterministic ordering and cancellation passed to every query. Empty
reports return empty arrays; missing dates are not filled with zero rows.

Payment reports group Paid transactions by method using `PaidAt`; null PaidAt
values are excluded. They do not filter by the order's creation date or cancelled
status. Delivery reports group Delivered records by method using `DeliveredAt`;
null delivery timestamps are excluded. These distinct timestamps and inclusion
rules mean report totals can legitimately differ.

The supplied reporting rules do not net refunds or allocate partial payments.
An order with any Paid payment qualifies for its full order/item amounts. Payment
amounts are summed as stored without currency conversion or currency grouping;
use these totals only when amounts share a currency. DeliveryRevenue is fee
revenue, not delivery profit; costs are not stored. No `/summary` endpoint is added.

## CSV exports

The scoped `IReportExportService` / `ReportExportService` reuses the same report
service and exposes four Admin-only CSV downloads:

- `/api/admin/reports/export/sales/csv`
- `/api/admin/reports/export/products/csv`
- `/api/admin/reports/export/payments/csv`
- `/api/admin/reports/export/deliveries/csv`

Each requires the same `start` and `end` timestamps and follows the same UTC,
authorization, and validation rules. Responses are `text/csv; charset=utf-8`
attachments named `the-secret-{report}.csv`, with `Cache-Control: no-store`.
CSV includes a UTF-8 BOM, CRLF row endings, invariant dates/numbers, and two
decimal places for money. Fields containing commas, quotes, or newlines are
quoted and embedded quotes are doubled. Formula-like text fields beginning with
`=`, `+`, `-`, or `@` (including whitespace-prefixed variants), or initial tab/CR/LF,
receive an apostrophe prefix so spreadsheets treat them as text. This prefix is
intentional in exported text; numeric fields retain their numeric representation.
Empty reports download a header-only CSV. Cancellation propagates to report
queries and CSV generation. No database migration is required.

The existing sales/products Excel exports remain available at
`/api/admin/reports/export/sales/excel` and
`/api/admin/reports/export/products/excel`. They use the same report source,
date validation, Admin authorization, and no-cache headers. Product names are
written as text cells. Export labels assume LKR, matching the current store;
no export performs currency conversion.

```powershell
dotnet run --project TheSecret.Tests/Integration/Reports/ReportChecks.csproj
```

Checks create a uniquely named LocalDB database, seed known orders, payments,
and deliveries, and verify aggregation, timestamp boundaries, historical names,
multiple payments, nullable timestamps, cancellation, UTC offsets, and HTTP
authorization/validation, CSV round-tripping, formula neutralization, culture
independence, download headers, and CSV authorization. Cleanup removes the test database and temporary API
process without modifying Development data.
