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
dotnet user-secrets init --project src/EventTicket.Web
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.\SQLEXPRESS;Database=EventTicket;Trusted_Connection=True;TrustServerCertificate=True" --project src/EventTicket.Web
```

Install the EF Core tool if it is missing (`dotnet tool install --global dotnet-ef`), then apply the migrations:

```
dotnet ef database update --project src/EventTicket.Infrastructure --startup-project src/EventTicket.Web
```
