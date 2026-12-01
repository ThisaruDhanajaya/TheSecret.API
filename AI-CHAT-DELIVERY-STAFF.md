# Admin AI chat and delivery staff

The Angular admin checkout is at `F:\bissness software\v2\the-secret-admin\the-secret-admin`.

Open **Chat → AI Assistant** to start or resume a saved conversation. Each administrator sees only their own AI conversations. The assistant drafts text and answers questions; it does not access or modify store records. Failed provider requests leave the draft available for retry and do not save partial messages.

Open **Delivery → Delivery Staff** in the sidebar to create or edit rider contact details, vehicle number, notes and availability. Staff photos accept PNG, JPEG and WebP up to 3 MB. On **Deliveries → Assign rider**, select a registered active rider for an Own delivery, or enter manual contact details. The server copies registered riders' names and phones to the delivery. Inactive staff cannot receive assignments. Staff cannot be removed until their deliveries are completed, cancelled or reassigned; removal preserves delivery history.

## Server configuration

`Ai:Model` defaults to `gemini-flash-latest`, using Google's `generateContent` REST API. Configure `Ai:ApiKey` in .NET user secrets for development or `Ai__ApiKey` in the server environment. Never add the key to frontend code or tracked configuration. The supplied development key has been stored in this project's local .NET user secrets. Production requires its own environment configuration.

Run schema updates for other environments:

```powershell
dotnet ef database update --project TheSecret.Data --startup-project TheSecret.API
```

Migration `20261115101711_AddAiChatAndDeliveryStaff` adds AI conversation/message tables, delivery staff, and an optional staff reference on deliveries. It has been applied to the configured local SQL Express database.

Photos are stored below the API's `App_Data/uploads/delivery-staff` directory and served through an authenticated admin endpoint. Retain this directory across deployment and include it in backups.

## Endpoints

- `GET /api/ai-chat/conversations`: latest 50 conversations owned by the current administrator.
- `GET /api/ai-chat/conversations/{id}/messages`: latest 100 messages in chronological order.
- `POST /api/ai-chat`: `{ message, conversationId? }`; responds with `{ conversationId, messages }`. Last 20 saved messages provide model context. Limited to 10 requests per user per minute.
- `GET /api/admin/delivery-staff`: staff list.
- `POST /api/admin/delivery-staff`: create staff.
- `PUT /api/admin/delivery-staff/{id}`: update staff.
- `DELETE /api/admin/delivery-staff/{id}`: remove from roster while preserving history.
- `POST /api/admin/delivery-staff/{id}/photo`: multipart `file` upload.
- `GET /api/admin/delivery-staff/{id}/photo`: authenticated image content.
- `PATCH /api/admin/deliveries/{id}/assign`: accepts `deliveryStaffId` or manual `riderName` and `riderPhone`, plus optional `externalProvider` and `trackingReference`.

AI access requires Admin and `chat.view`; delivery staff operations require Admin and the corresponding `deliveries` action permission.

## Verification

Backend tests cover provider request shape, response parsing, errors, conversation ownership and persistence, and staff lifecycle. The SQL delivery integration suite covers migration upgrades, registered rider assignment, inactive rider rejection, deletion restrictions and history retention. Angular tests cover backend chat integration, drafts on failure, saved conversations, staff creation, deletion conflicts, photo validation and rider selection. Both application builds pass.

Live text generation could not be confirmed from this machine: the Gemini requests timed out. The UI reports provider timeout errors and preserves the draft for retry.
