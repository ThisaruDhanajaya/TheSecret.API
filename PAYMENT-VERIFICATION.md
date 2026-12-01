# Bank transfer verification and COD collection

Card initiation returns HTTP 400 until a payment gateway is integrated. COD and BankTransfer use the existing Payment entity and server-calculated order total. Customer payments belong to the complete order, including vendor-supplied products and delivery charges; supplier payouts remain a separate concern.

## Customer endpoints

Existing initiation, COD selection, and payment lookup routes remain available. All customer payment routes require a Customer account and enforce ownership.

- `POST /api/payments/initiate`: `{ "orderId": 123, "paymentMethod": "BankTransfer" }` or `COD`.
- `POST /api/payments/orders/{orderId}/cod`: selects COD before delivery.
- `GET /api/payments/orders/{orderId}`: returns the latest payment.
- `POST /api/payments/orders/{orderId}/bank-reference`: `{ "reference": "customer-provided-reference" }`. Creates a Submitted claim while Payment.Status stays Pending. A rejected claim can be resubmitted; duplicate submissions conflict. Cancelled, delivered, and already-paid orders cannot submit a new claim.
- `GET /api/payments/bank-transfer/instructions`: returns only receiving bank, account name, account number, and branch. Returns 409 when disabled or account details are incomplete.

## Admin endpoints

The existing `GET /api/admin/payments` and AdminPaymentResponse are unchanged. The following endpoints require an active Admin account. Path IDs below identify payments, not orders.

- `GET /api/admin/payments/pending?page=1&pageSize=25`: paginated pending COD and bank transfers, including bank claim status, submitted reference, submission timestamp, and review note. Page size is limited to 100. The `payment` field uses the existing AdminPaymentResponse.
- `POST /api/admin/payments/{paymentId}/verify-bank`: `{ "bankTransactionId": "verified-bank-id", "confirmedAmount": 100.00, "note": "Checked receiving statement" }`.
- `POST /api/admin/payments/{paymentId}/reject-bank`: `{ "reason": "Funds not found" }`. The claim becomes Rejected and payment stays Pending.
- `POST /api/admin/payments/{paymentId}/confirm-cod`: `{ "collectedAmount": 100.00, "note": "Cash received" }`. Requires the order to be Delivered and records the collecting Admin, amount, and timestamp.

Bank verification records an Admin's independent reconciliation; it does not contact a bank. Check the receiving account, currency, settled amount, and bank transaction before confirming. Exact payment amounts are required. Repeating successful verification with the same bank ID and amount, or COD confirmation with the same amount, returns the existing payment. Conflicting bank IDs and payments on already-settled orders are rejected. SQL order locks serialize settlement of the same order; a unique filtered index prevents reusing a verified bank transaction across different payments.

Delivery and pickup completion allow Pending COD but no longer mark it Paid. An Admin confirms actual collection afterward. Payments already marked Paid by the older workflow remain unchanged; no collection history is fabricated for those legacy rows.

## Configuration

`TheSecret.API/appsettings.json` contains the BankTransfer section:

```json
"BankTransfer": {
  "Enabled": true,
  "BankName": "",
  "AccountName": "",
  "AccountNumber": "",
  "BranchName": ""
}
```

Populate receiving account details using configuration or environment variables such as `BankTransfer__AccountNumber`. `Enabled: false` prevents new bank-transfer initiation and hides the instructions. Existing claims can still be reconciled by an Admin.

## Migrations

`AddBankTransferAndCodCollection` only adds BankTransferClaims and CodCollections, with unique PaymentId indexes, a unique verified transaction ID index, decimal money precision, and restricted foreign keys. The existing Payments mapping is unchanged.

The separate preceding migration, `AlignTaskAndPermissionModels`, reconciles the newer task and granular permission models already present in the workspace. It retains every original role override and audit row in `LegacyRolePermissionOverrides` and `LegacyPermissionAuditLogs`, copies audit history into the new schema, maps non-admin granted module permissions to granular actions, and maps task priority Normal to Medium. The current permission service treats Admin as having all permissions. The alignment migration requires deliberate reconciliation for rollback, because a generic downgrade would lose newer task and audit details. Payment-table rollback itself remains available.

```powershell
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API
```

## Tests

```powershell
dotnet test TheSecret.Tests/TheSecret.Tests.csproj --filter FullyQualifiedName~PaymentVerificationTests
```

These tests use a unique disposable SQL Server LocalDB database and cover migration of populated legacy permission data, reference submission, rejection/resubmission, exact amounts, ownership, admin identity, COD completion/collection, concurrent retries, duplicate transactions across orders, method switches, pagination, and instructions configuration. ManagementHttpTests additionally exercises the real payment endpoints with customer and admin JWTs.
