# Product reviews

`ProductReviews` is registered once in `ApplicationDbContext`; `IReviewService`
and `ReviewService` are registered once as scoped. `AddProductReviews` adds the
review table and the exact unique key `(UserId, OrderId, ProductId)`, including
protection against concurrent duplicate submissions. It also adds a 1-to-5 rating
check and restricted foreign keys to Orders and Products. Review creation needs
an active author and a Delivered order belonging to that author, containing the
requested product.

## Endpoints

- `GET /api/products/{productId}/reviews`: public, approved reviews only. User,
  order, and session IDs are omitted. An empty result is an empty array.
- `GET /api/products/{productId}/reviews/rating`: average rating of approved reviews.
- `POST /api/products/{productId}/reviews`: authenticated creation of a pending
  review. Accepts `orderId`, `rating` (1 to 5), and a nonblank `comment` up to
  1000 characters. The product ID comes from the route.
- `PUT /api/reviews/{id}`: owner updates rating/comment. Approval resets to false
  so edited content requires moderation again.
- `DELETE /api/reviews/{id}`: owner deletes a review and receives 204.
- `GET /api/admin/reviews?isApproved=false`: Admin moderation list; omit the
  approval filter to include all reviews.
- `PATCH /api/admin/reviews/{id}/status`: Admin-only approval using
  `{ "status": "Approved" }` or `{ "status": "Rejected" }`. Success returns 204.

The public list returns up to 50 approved reviews, newest first. The Admin list
supports `skip=0` and `take=20`, with at most 100 records per page. User identity and reviewer
display name come from the authenticated server registry; request bodies cannot
choose the author or approve themselves. Timestamps are returned in UTC.

Anonymous callers receive 401 for personal/moderation endpoints; non-Admins
receive 403 for moderation. Other users' edit/delete targets return 404. Duplicate
reviews and ineligible purchases return 400 under the current API contract.
Invalid ratings, comments, paging, or request shapes return 400.

## Current auth/order integration

Auth identities and orders now persist in SQL. Review creation verifies that the
Delivered order belongs to the authenticated SQL user and contains the product.
The SQL-backed checkout and delivery services populate those records through
the real API workflow. Owner edit/delete operations use the stable `UserId`, so
reviews remain manageable after restarting and logging in again. Legacy session
columns are retained for schema compatibility and no longer filter ownership.
See [SQL-PERSISTENCE.md](SQL-PERSISTENCE.md) and run the current integration checks
with `dotnet run --project TheSecret.Tests/Integration/Postman/PostmanChecks.csproj -- --run`.

```powershell
dotnet build
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API -- --environment Development
dotnet run --project TheSecret.API
```

The current API/model definitions use a string moderation status and an
IsVerifiedPurchase response flag. `AlignProductReviewModeration` adds these
columns without dropping the existing session, reviewer-name, or approval
columns. It backfills status from the previous approval flag and checks the
stored order when backfilling verified-purchase status. The retained approval
flag is synchronized when moderation status changes. SQL review comment storage
remains 2000 characters; the current request contract accepts at most 1000.
