# Returns, custom cakes, gift boxes and variants

These endpoints use the existing cookie/JWT authentication. Customer ownership is taken from the authenticated identity. Admin operations require the Admin role. Monetary amounts are LKR; send future delivery and pickup timestamps in UTC. Swagger is available in Development.

## Returns and refunds

The item-based workflow uses `/api/product-returns`. The existing `/api/returns` endpoint and its order-level records remain available for compatibility; they are separate from the new workflow.

- Customer: GET/POST `/api/product-returns`, GET/PUT/DELETE `/api/product-returns/{id}`. DELETE cancels an unreviewed request; PUT edits its description, reason and evidence.
- Admin: GET `/api/admin/returns`, GET/DELETE `/api/admin/returns/{id}`. DELETE archives rejected or cancelled returns.
- Admin transitions: POST `/api/admin/returns/{id}/review`, `/pickup`, `/collected`, `/inspection`, `/confirm-manual-refund`, `/complete`.
- Policy CRUD: GET/POST `/api/admin/return-policies`, GET/PUT/DELETE `/api/admin/return-policies/{id}`.
- Customer policy display: GET `/api/products/{productId}/return-policy`.

Create a policy before accepting returns. Policy precedence is product, subcategory, category, store. With no matching active policy the item is non-returnable. Scope values: Store=0, Category=1, Subcategory=2, Product=3; a store policy uses targetId=0.

Example store policy:

```json
{
  "scope": 0, "targetId": 0, "isReturnable": true, "returnDays": 7,
  "allowDamaged": true, "allowWrongItem": true, "allowDefective": true,
  "allowChangeOfMind": false, "requiresImages": true, "requiresPickup": false,
  "allowReplacement": true, "allowPartialRefund": true,
  "policyDescription": "Return eligible products within seven days of delivery.",
  "isActive": true
}
```

Upload evidence first with POST `/api/request-images` (multipart field `file`, up to 5 MB). Use the returned `url`:

```json
{
  "orderId": 123, "reason": 0, "description": "The product arrived damaged.",
  "items": [{ "orderItemId": 456, "quantity": 1,
    "evidenceImages": ["/uploads/requests/returned-upload-name.png"] }]
}
```

Reason values: Damaged=0, WrongItem=1, Defective=2, ChangeOfMind=3. Other=4 is currently rejected because there is no policy flag permitting it. Orders must be delivered and have a recorded delivery timestamp. Quantities already in active returns cannot be requested again. Return creation uses a serializable database transaction to protect the remaining quantity.

Review body: `{"approve":true,"notes":"Approved after reviewing evidence"}`.
Inspection body: `{"inspectionNotes":"Damage confirmed","resolution":1,"refundAmount":900}`. Resolution: FullRefund=1, PartialRefund=2, Replacement=3, NoRefund=4. The maximum refund is based on order line prices after proportional order discounts; delivery and COD fees are excluded. Pickup and replacement/refund restrictions are snapshotted when the return is created.

Refund confirmation body: `{"paymentReference":"BANK-REF-123","verificationNotes":"Reconciled against the bank record"}`. This records a manually verified refund; it does not transfer money. Completion is a separate admin action. Status changes are recorded in history.

## Customized cakes

- Customer: GET/POST `/api/cake-requests`, GET/DELETE `/api/cake-requests/{id}`.
- Customer: POST `/api/cake-requests/{id}/accept` or `/decline` after receiving a quote.
- Admin: GET `/api/admin/cake-requests`, GET `/api/admin/cake-requests/{id}`, POST `/api/admin/cake-requests/{id}/review`.

Upload reference images using `/api/request-images`, then create:

```json
{
  "size": "2 kg", "flavor": "Chocolate", "message": "Happy birthday!",
  "contactNumber": "0771234567", "deliveryDate": "2027-01-15T04:30:00Z",
  "referenceImages": ["/uploads/requests/returned-upload-name.png"]
}
```

Attach 1–10 images. Review body: `{"approve":true,"quotedPrice":12500,"notes":"Price for the requested design"}`. Approval requires a positive quote. Workflow: Requested ? Quoted/Rejected ? Accepted/Declined. Customers can cancel Requested or Quoted requests. Acceptance records agreement to the quote; payment and fulfillment are handled separately.

## Gift-box builder

- GET `/api/gift-boxes/budgets`: 10000, 20000, 30000, 50000, 70000.
- GET `/api/gift-boxes`: active templates. GET `/api/gift-boxes/admin`: admin list.
- Admin: POST `/api/gift-boxes`, PUT/DELETE `/api/gift-boxes/{id}`. DELETE deactivates the template.
- Customer: GET/POST `/api/custom-gift-boxes`, PUT/DELETE `/api/custom-gift-boxes/{id}`.

Admins create package templates first:

```json
{
  "name":"Rs. 10,000 Package", "budget":10000, "sellingPrice":10000,
  "minItems":1, "maxItems":10, "allowedProductIds":[1,2,3]
}
```

An empty allowedProductIds list permits any eligible product. Customer selection:

```json
{
  "giftBoxTemplateId":1, "items":[{"productId":1,"quantity":2}],
  "giftMessage":"With love", "recipientName":"Recipient", "recipientPhone":"0771234567"
}
```

The server uses current effective prices, including active deals, and checks stock, expiration, allowed products, total budget and capacity. Capacity counts units, not distinct product lines. Duplicate lines are rejected. Templates currently support standard product inventory; branch inventory and variant products are rejected because the selection contract does not specify a branch or variant. Saved boxes are drafts and do not reserve stock or create orders. Updating a draft recalculates its prices and availability.

## Variants and catalog media

Product responses now include `hasVariants`.

- Options (admin): GET/POST `/api/admin/product-options/product/{productId}`, PUT/DELETE `/api/admin/product-options/{optionId}`; see Swagger for option-value endpoints.
- Public variants: GET `/api/product-variants/product/{productId}`.
- Admin variants: GET `/api/product-variants/admin/product/{productId}`, POST `/api/product-variants/product/{productId}`, PUT/DELETE `/api/product-variants/{variantId}`.
- Images: POST `/api/admin/variant-images/{variantId}/upload` (multipart `file`, optional `isPrimary`); POST `/api/product-variants/{variantId}/images`; DELETE `/api/product-variants/images/{imageId}`.
- Catalog media/videos: GET/POST `/api/admin/products/{productId}/media` and `/videos`; customer details are read from `/api/products/{productId}/enhanced-details`.

Create Color, Size or Flavor options and values, then create variants with `sku`, `price`, optional `compareAtPrice`, `stockQuantity`, `isActive`, and `optionValueIds`. Required options must be supplied exactly once, values must belong to the same product, and SKUs/combinations must be unique. Deleting a variant deactivates it. Video URLs must use HTTPS. These endpoints manage catalog variants; the existing cart/order contract has not been extended to select variants.

## Database and verification

`AddReturnsCakesGiftBoxesAndVariants` creates the feature tables and adds `Products.HasVariants`. Apply through the normal deployment migration process:

```powershell
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API
```

No update to the configured application database is performed by this implementation. Regression checks:

```powershell
dotnet test TheSecret.Tests/TheSecret.Tests.csproj --filter FullyQualifiedName~BackendFeatureTests
```

The tests include a disposable LocalDB migration check and service-level validation/ownership workflows. Historical SQL fixtures that pin `AddManagementModules` omit newer columns such as `Users.DateOfBirth`; those suites require fixture updates before they can validate the current model.
