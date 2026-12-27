# EventTicket

Event and ticket platform: users browse events and buy tickets with QR codes, managers run their own events, and admins approve events and manage the platform.

## Stack

- ASP.NET Core MVC on .NET 10 (C#)
- Entity Framework Core + SQL Server
- ASP.NET Core Identity
- OpenAPI + Scalar
- Bootstrap 5
- xUnit

## Build

```
dotnet build
```

## Run

```
dotnet run --project src/EventTicket.Web
```

## Database

The connection string is in `src/EventTicket.Web/appsettings.Development.json` and uses SQL Server LocalDB. To use SQL Server Express instead, override it locally:

```
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.\SQLEXPRESS;Database=EventTicket;Trusted_Connection=True;TrustServerCertificate=True" --project src/EventTicket.Web
```

On startup the app applies pending migrations and creates the Admin, Manager and User roles. In Development it also adds demo data if the database is empty. The demo users need a password, so set one before the first run:

```
dotnet user-secrets set "Seed:DefaultPassword" "<password>" --project src/EventTicket.Web
```

Demo logins: `admin@eventticket.az`, `manager1@eventticket.az` to `manager2@eventticket.az`, and `user1@eventticket.az` to `user5@eventticket.az`.

To start again with fresh demo data, drop the database and run the app:

```
dotnet ef database drop --project src/EventTicket.Infrastructure --startup-project src/EventTicket.Web
```

The `dotnet ef` commands need the EF Core tool: `dotnet tool install --global dotnet-ef --version 10.0.16`.

## API

The REST API is under `/api`. In Development its documentation is at `/scalar`, and the OpenAPI document at `/openapi/v1.json`.

API tokens are signed with a secret key. Set one before the first run (at least 32 characters):

```
dotnet user-secrets set "Jwt:Key" "<secret>" --project src/EventTicket.Web
```

`POST /api/auth/login` returns a token that is valid for 60 minutes. Send it as `Authorization: Bearer <token>`.

## Uploads

Event images uploaded by managers are saved in `src/EventTicket.Web/wwwroot/uploads`. The folder is not committed or published, so a deployment has to keep it on permanent storage.
