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
`checksum` = HMAC-SHA256(`MessageOtpKey:ClientSecret`, message_id + ref + otp + success), the same format as web_site_api

OTP rules: expires after `SMSExpire` minutes. `SMSReject` wrong attempts lock the number for `SMSDown` minutes. Sending a new OTP revokes the previous one.

## Logs (3 places, correlated by the same TraceId)

1. **File**: `Logs/t_life_claim_api-yyyyMMdd.txt` (rolls daily, kept 30 days; configured under `Serilog` in appsettings). Mobile numbers are masked (081***5678).
2. **`ApiLogs` table**: every request/response (LoggingMiddleware → queue → background batch insert). The `Authorization`/`Cookie` headers and the `otp`/`password` fields are masked.
3. **`SmsLogs` table**: every call to the SMS provider (status, provider message id, duration). OTP codes are stored as `******`.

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
