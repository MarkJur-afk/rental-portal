# Üürikorterite portaal

ASP.NET Core 10 · Razor Pages + Web API · SQLite · JWT · WebSocket · Worker

```
Controllers/     Web API controllers (JWT)
Pages/           Razor Pages (site UI)
Services/        business logic (+ Services/Background = hourly worker)
Data/            AppDbContext, DbSeeder
Domain/          entities
Dtos/            request/response models
Infrastructure/  WebSocket hub, localization, error middleware
Migrations/      EF Core migrations
SeedData/        demo apartments + images
wwwroot/         static files, uploads
```

## Run

No Docker, no database server: the SQLite file `App_Data/rentalportal.db`
is created, migrated (EF Core migrations) and seeded by code on the first start.

```bash
dotnet restore
dotnet run
```

Site + API + Swagger + the background worker all start in one process -> http://localhost:5080

Reset the data: stop the API and delete `App_Data/`.

Swagger: http://localhost:5080/swagger (Authorize → paste token from `POST /api/auth/login`).

Dev accounts (seeded, change in `appsettings.json` → `Seed`; override secrets with env vars in production, e.g. `Jwt__Key`):

| Role     | E-mail                | Password    |
|----------|-----------------------|-------------|
| Admin    | admin@portal.local    | Admin123!   |
| Service  | service@portal.local  | Service123! |
| Landlord | landlord@portal.local | Demo123!    |
| Seeker   | seeker@portal.local   | Demo123!    |

## API

| Endpoint | Roles |
|---|---|
| `POST /api/auth/register`, `POST /api/auth/login` | anonymous |
| `GET /api/listings?minPrice&maxPrice&rooms&district&createdAfter` | anonymous |
| `POST/PUT/DELETE /api/listings[/{id}]` | Landlord, Admin (owner) |
| `POST /api/listings/{id}/images` (multipart, field `files`) | Landlord, Admin (owner) |
| `POST /api/listings/{id}/inquiries` | Seeker |
| `GET/POST/DELETE /api/favorites[/{listingId}]` | Seeker |
| `CRUD /api/saved-searches`, `PATCH /api/saved-searches/{id}/notified` | Seeker (own); Service reads all + PATCH |
| `POST /api/listings/expire`, `POST /api/notifications` | Service (expire also Admin) |
| `GET /api/stats/price-per-m2` | anonymous |

## WebSocket

`ws://localhost:5080/ws/inquiries?access_token=<JWT>` – Landlord only, group `landlord-{userId}`.
Message: `{"type":"InquiryReceived","data":{...}}`, sent from `InquiryService` after the inquiry is saved.
Browser client: `Pages/Listings/My.cshtml` (“Minu kuulutused”).

## Worker (every hour, runs inside the app as a hosted service)

1. `POST /api/listings/expire` (soft delete) 2. `GET /api/saved-searches`
3. `GET /api/listings?…&createdAfter={LastNotifiedAt}` 4. `POST /api/notifications` + `PATCH /api/saved-searches/{id}/notified`

Config: `appsettings.json` → `Worker` (`Enabled`, `ApiBaseUrl`, `IntervalMinutes`). Still talks to the API only over HTTP, no DbContext.

## Роли, оплата и чеки
Кто что может, как арендатор снимает квартиру, платит и получает чек (новому пользователю скидка на первую аренду): см. [ROLES.md](ROLES.md).
