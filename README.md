# t_life_new_claim_service_api

SMS / OTP service for Claim, ported from the Sms module of `t_life_new_web_site_api`.
.NET 10, EF Core 10 (SQL Server), Serilog.

## Endpoints (`api/Sms/*`, JSON snake_case, Azure AD bearer token)

| Endpoint | Description | Status |
|---|---|---|
| `POST /api/Sms/SendMessage` | Sends an SMS: `message` if given, otherwise the `SMSMessage` template with `$(name)` | 200 / 400 / 429 / 502 |
| `POST /api/Sms/SendMessageOtp` | Creates an OTP and sends it by SMS, returns `message_id`, `ref`, `expires_date` | 200 / 400 / 429 (locked) / 502 |
| `POST /api/Sms/VerifyMessageOtp` | Verifies an OTP. Always 200: check `success` + `code` + `checksum` | 200 / 400 |
| `GET /health` | Health check (includes the DB) | |

Codes (`code`): `00`, `INVALID_REQUEST`, `SMS_FAILED`, `OTP_INVALID`, `OTP_EXPIRED`, `OTP_LIMIT`

When `code` is `SMS_FAILED`, `message` ends with the reason, for example `Send Otp not Success. [504] Insufficient Balance (...)`. The same text is stored in `SmsLogs.ErrorMessage`.

| Error code | Meaning |
|---|---|
| `500` | Service Error or Invalid Request Parameter (Service ที่เรียกไปไม่มีตัวตนอยู่จริง หรือ parameter ที่ส่งมาไม่ถูกต้อง) |
| `501` | Incomplete Request (การร้องขอไม่สมบูรณ์) |
| `502` | Authentication Failed: wrong account or password (username หรือ password ไม่ถูกต้อง) * |
| `503` | Data Format Error (รูปแบบของข้อมูลไม่ถูกต้อง) |
| `504` | Insufficient Balance (เครดิตไม่พอส่ง หรือเครดิตหมดอายุการใช้งาน) * |
| `505` | Invalid Mobile No. (เบอร์มือถือไม่ถูกต้อง หรือไม่มีอยู่จริงในระบบ) |
| `506` | Invalid Activation Key (รหัสสำหรับลงทะเบียนไม่ถูกต้อง) * |
| `507` | Sender Not Allowed (Sender ที่ใช้งานอยู่ไม่มีอยู่จริงในระบบ) * |
| `HTTP_xxx` | The provider answered with an HTTP error |
| `TIMEOUT` / `NETWORK_ERROR` | No answer from the provider in time, or the connection failed |

`500`–`507` are the SmartComm (sc4msg) `STATUS` codes. \* These are problems with the account or the configuration, so every SMS fails until they are fixed. They are logged at Error level, so alerts can fire. All other codes are logged at Warning level.

`checksum` = HMAC-SHA256(`MessageOtpKey:ClientSecret`, message_id + ref + otp + success), the same format as web_site_api

OTP rules: expires after `SMSExpire` minutes. `SMSReject` wrong attempts lock the number for `SMSDown` minutes. Sending a new OTP revokes the previous one.

## Push notifications (`api/Notification/*`, FCM)

| Endpoint | Description | Status |
|---|---|---|
| `POST /api/Notification/SendToDevice` | Send to one device (`token`) | 200 / 400 / 502 / 503 |
| `POST /api/Notification/BroadcastToDevices` | Same message to many devices (`tokens`), sent in FCM batches of 500, up to `Fcm:MaxBroadcastTokens` | 200 / 400 / 502 / 503 |
| `POST /api/Notification/SendToTopic` | Send to a group: every device subscribed to `topic` | 200 / 400 / 502 / 503 |
| `POST /api/Notification/SubscribeTopic` | Add `tokens` to a group (`topic`) | 200 / 400 / 502 / 503 |
| `POST /api/Notification/UnsubscribeTopic` | Remove `tokens` from a group (`topic`) | 200 / 400 / 502 / 503 |

Body fields:

| Field | In the card | Notes |
|---|---|---|
| `title`, `body` | Title, text | Required. `\n` = new line |
| `image_url` | Large banner | https. Also shown in the system tray (Android: big picture; iOS needs a Notification Service Extension) |
| `icon_url` | Small icon at the top | https |
| `click_url`, `click_label` | "Click" link | https URL or app deep link (`tlife://...`); http/javascript/data are refused |
| `reference` | Chip under the card (e.g. policy no.) | max 50 |
| `category` | For the app's icon/tab/filter | e.g. `promotion`, `claim` |
| `data` | | Extra string key/values for the app |
| `priority`, `android_channel_id`, `badge` | | |

FCM limits a message to 4 KB. Title and body are sent twice (tray + data), and Thai text is 3 bytes per character in UTF-8: a request over the limit gets 400 with the size.

**Data payload received by the app** (render the in-app card from this; Android gives only data to the app when a tray notification is tapped):
`notification_id`, `sent_at` (UTC, `yyyy-MM-ddTHH:mm:ssZ`), `title`, `body`, `image_url`, `icon_url`, `click_url`, `click_label`, `reference`, `category`, plus the request's own `data` keys.

Codes: `00`, `NOTIFY_PARTIAL` (200, some tokens failed, see `data.failures`), `NOTIFY_FAILED` (502), `NOTIFY_TOKEN_INVALID` (400, token unregistered: delete it), `NOTIFY_NOT_CONFIGURED` (503), `INVALID_REQUEST`.
`failures[].remove_token = true` marks tokens that will never work again: the caller should delete them.

Credentials: a Firebase service account with the "Firebase Cloud Messaging API Admin" role. The Firebase app is created on first use, so the API starts even when FCM is not configured.

```powershell
dotnet user-secrets set "Fcm:CredentialJson" (Get-Content .\firebase-service-account.json -Raw)
# or: dotnet user-secrets set "Fcm:CredentialFile" "C:\secure\firebase-service-account.json"
```

`Fcm:DryRun=true` validates messages with FCM without delivering them (topic subscribe/unsubscribe is not affected).

### FCM test page / mock app (Development only)

`https://localhost:7067/fcm-test/` (files in `wwwroot/fcm-test`, served only in Development and never published):

1. Paste the Firebase **web** app config and the **VAPID key** (Project settings → Cloud Messaging → Web Push certificates), then Save.
2. Click "เปิดรับ Notification" and allow notifications: the page gets an FCM token for this browser.
3. Send from the right-hand panel (calls this API: device / broadcast / topic, subscribe / unsubscribe) or from Postman with that token.
4. The mock app shows the inbox card (icon, title, body, Click, image, reference, time) and a heads-up banner; Chrome shows a system notification. With the tab hidden or closed, Chrome shows it from the service worker and the card is added to the inbox the next time the page is opened.

## Logs and records (correlated by the same TraceId)

1. **File**: `Logs/t_life_claim_api-yyyyMMdd.txt` (rolls daily, kept 30 days; configured under `Serilog` in appsettings). Mobile numbers are masked (081***5678).
2. **`ApiLogs` table**: every request/response (LoggingMiddleware → queue → background batch insert). The `Authorization`/`Cookie` headers and the `otp`/`password` fields are masked.
3. **`SmsLogs` table**: every call to the SMS provider (status, provider message id, duration). OTP codes are stored as `******`.
4. **Notification tables** (what was sent, for reports and a future inbox; same id as `data.notification_id` in the app):
   - **`PersonalNotifications`**: one row per `SendToDevice` (individual): `UserId` (optional `user_id` in the request), `Token`, card content, `Status` (`SENT`/`FAILED`), FCM message id / error, `IsRead`.
   - **`BroadcastNotifications`**: one row per broadcast. `BroadcastType` = `INDIVIDUAL` (`BroadcastToDevices`, per-token results in `NotificationLogs` where `BatchId = BroadcastId`) or `GROUP` (`SendToTopic`, with `Topic`). Counts and `Status` (`SENT`/`PARTIAL`/`FAILED`).
5. **`NotificationLogs` table**: every FCM message (one row per token for a broadcast, grouped by `BatchId`), with the FCM message id or error code. Tokens are masked in the file log.

The `SendOtp` table stores only an HMAC hash of the OTP code, never the code itself.

## Setup

Secrets must not go in appsettings. Use user-secrets locally, and App Service configuration or Key Vault on servers:

```powershell
cd src/t_life_new_claim_service_api
dotnet user-secrets set "ConnectionStrings:ClaimServiceDb" "Server=...;Database=...;User Id=...;Password=...;"
dotnet user-secrets set "SMSOTP:SMSUser" "..."
dotnet user-secrets set "SMSOTP:SMSPass" "..."
dotnet user-secrets set "MessageOtpKey:ClientSecret" "...(at least 16 characters)"
dotnet user-secrets set "AzureAd:TenantId" "..."   # plus ClientId / Audience
```

In Development `Authorization:Enabled=false`, so calls need no token (this setting is refused in any other environment).
`Authorization:AllowedRoles` = the app roles allowed to call the API (empty = any valid token).

## Database (EF Core migrations)

```powershell
dotnet tool restore
cd src/t_life_new_claim_service_api
dotnet ef migrations add <Name> -o Data/Migrations     # after changing an entity
dotnet ef database update                              # apply to the DB in the connection string
dotnet ef migrations script --idempotent -o ../../db/ClaimService_Migrations.sql   # script for the DBA
```

Or set `Database:ApplyMigrationsOnStartup=true` to migrate on startup.

## Build / Test

```powershell
dotnet build
dotnet test
```
