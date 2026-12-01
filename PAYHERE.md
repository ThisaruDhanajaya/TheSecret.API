# PayHere setup and payment data

## Where bank information belongs

Use Admin > Payments > Payment settings > Bank transfer to enter the receiving bank name, branch, account holder, account number and instructions. The admin page saves these through `PUT /api/admin/payments/settings`.

The existing `TheSecret.Models/Entities/StoreSetting.cs` entity persists them in `PaymentConfigurationJson`; `TheSecret.Models/Configuration/BankTransferSettings.cs` defines the typed bank settings. A second Bank entity is not needed for this single receiving-account configuration.

`TheSecret.Models/Entities/BankTransferClaim.cs` stores customer transfer references, sender, transfer date, receipt and verification status. These are customer submissions, separate from the store's receiving account.

The customer checkout now reads `GET /api/payments/bank-transfer/instructions` and displays those saved values. Until admin settings are saved, the existing `BankTransfer` application configuration remains the fallback. Do not put a made-up account into the customer UI.

## What was implemented for cards

- `TheSecret.Services/Implementations/PayHerePaymentProvider.cs` creates pending card payments and the server-generated PayHere request hash.
- `TheSecret.Models/DTOs/Payments/CardSessionRequest.cs` validates order ID, expected amount, billing name and billing email. Unknown fields are rejected. Card numbers, expiry and CVV are excluded.
- `GET /api/payments/card/configuration` exposes only availability, provider name and configured supported networks. No merchant secret is exposed.
- `POST /api/payments/card/session` checks JWT ownership and the backend amount, then returns the parameters required for the PayHere JavaScript SDK.
- `POST /api/payments/payhere/notify` receives PayHere's form-encoded, signed server notification. It validates merchant, signature, reference, currency and amount before settlement.
- The existing Payment entity now also stores BillingName and BillingEmail. Provider, TransactionReference, Amount, Currency, Status and PaidAt remain the settlement fields. No card number, masked number, expiry or CVV is saved.
- `customer/src/app/payment/payhere-checkout.ts` loads the official PayHere SDK and opens its hosted payment form. Card number, expiry and CVV are entered within that form. Your Angular application does not collect or send them to this API.
- Both the original checkout and saved-order payment route support PayHere. Billing name/email are shown in your page; sensitive fields appear inside PayHere when the customer continues to payment.
- Frontend popup completion or dismissal only triggers a backend status check. Only a verified server notification can mark an order Paid.

The backend handles pending, cancelled, failed, successful and chargeback notifications. Duplicate notifications are safe; stale pending/failure notifications cannot undo a verified payment. Late successful payments with a conflicting amount, an already paid order or an outstanding bank claim are recorded as ReviewRequired for manual reconciliation. Such orders are held from further payment/fulfillment. Do not approve a conflicting transfer simply to clear the hold; reconcile actual funds first.

## Configure PayHere on the API server

The code remains disabled until real merchant settings are supplied. Set these environment variables in the process that runs the API, or store equivalent keys in your private .NET configuration. The values below are placeholders, not merchant credentials:

```powershell
$env:PayHere__Enabled = 'true'
$env:PayHere__Sandbox = 'true'
$env:PayHere__MerchantId = '<your sandbox merchant ID>'
$env:PayHere__MerchantSecret = '<secret for your approved customer website domain>'
$env:PayHere__NotifyUrl = 'https://<public-api-domain>/api/payments/payhere/notify'
$env:PayHere__CustomerAppUrl = 'https://<customer-website-domain>'
```

The merchant secret stays on the backend. PayHere requires an approved integrating domain and a publicly reachable notification URL; a localhost callback cannot receive its notifications. The notification URL must reach the API directly and permit PayHere's POST requests. Local browser testing can use localhost for CustomerAppUrl only in sandbox mode, with an approved development/tunnel setup and public HTTPS notification URL.

Supported network badges are intentionally empty by default. Populate `PayHere:SupportedNetworks` only with networks enabled for the actual merchant account.

For live operation, use the live account's domain-approved credentials and set Sandbox=false. The configured site and API URLs must use HTTPS.

## Migration and restart

Apply the additive migrations before starting the updated API:

```powershell
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API --configuration Payment
```

The newest migration is `20261114155640_AddPayHereBillingAndReference`. It adds two optional billing columns and a filtered unique PayHere transaction-reference index. Previous bank-proof and COD configuration migrations are also required. Existing data is not recreated or deleted. The application's existing database has not been migrated by this coding task; only isolated test databases were migrated.

Restart the API after setting the environment variables. Do not leave the old Debug API running and expect it to serve the newly added routes. Configure the real bank account through Admin > Payments, then use a PayHere sandbox merchant to perform end-to-end payment and public callback testing. No real merchant transaction was run here because no credentials or public callback domain were supplied.

## API request example

This is the only card-related customer data sent to your API:

```json
{
  "orderId": 42,
  "expectedAmount": 5500.00,
  "billingName": "Customer Name",
  "billingEmail": "customer@example.com"
}
```

The backend derives the customer identity from JWT and compares the expected amount against the saved order. It gets the required phone/address/city from existing customer/address data (or store address for pickup), then returns a pending payment and signed checkout fields. Missing contact data returns a validation error rather than sending invented details to PayHere.

Official references: [PayHere JavaScript SDK](https://support.payhere.lk/api-%26-mobile-sdk/javascript-sdk) and [Checkout API](https://support.payhere.lk/api-%26-mobile-sdk/checkout-api).
