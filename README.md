# EventTicket

Event and ticket platform: users browse events and buy tickets with QR codes, managers run their own events, and admins approve events and manage the platform.

## Stack

- ASP.NET Core MVC on .NET 10 (C#)
- Entity Framework Core + SQL Server
- ASP.NET Core Identity
- OpenAPI + Scalar
- SignalR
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

## Public address

Links that are used outside the website (shared links, their preview images and calendar files) start with the `App:BaseUrl` setting. In Development it is `http://localhost:5227`. Everywhere else it is required, for example as an environment variable:

```
App__BaseUrl=https://example.com
```

## Languages

The website, emails, ticket PDFs and API messages are in Azerbaijani (default), English and Russian. Visitors choose a language in the navigation bar; for users who are logged in, the choice is also saved on their profile and used for their emails and PDFs. The API follows the `Accept-Language` header.

The texts are in `src/EventTicket.Application/Resources/Texts.<language>.resx`. A new text needs an entry in all three files, otherwise a test fails.

## Email

The app sends emails for registration, forgotten passwords, orders, refunds, cancelled events and event approvals. New users have to confirm their email address before they can buy tickets. The demo users are already confirmed.

In Development, emails go to [smtp4dev](https://github.com/rnwood/smtp4dev) on `localhost:25`, so nothing is really sent. Read them in its web page, for example at `http://localhost:5000`. Everywhere else, set the SMTP server with environment variables:

```
Email__Host=smtp.example.com
Email__Port=587
Email__User=<user>
Email__Password=<password>
Email__FromAddress=no-reply@example.com
```

The connection must be encrypted unless `Email__UseSsl=false` is set. Leave out the user and password for a server without a login.

Emails wait in memory and are sent in the background. A failed email is tried again after 10 seconds, 1 minute and 5 minutes; after that it is logged as an error and given up. When the app stops, it first sends the emails that are waiting (for up to 30 seconds), but emails that are waiting for another try are lost.

Ticket PDFs are made with QuestPDF under its Community license, which is free for individuals and companies with a yearly revenue under 1 million USD. Others need a [paid license](https://www.questpdf.com/pricing).

## Live updates

Open pages are updated through SignalR:

- `/hubs/events`: the remaining tickets on event pages, and the sold and checked-in tickets on the sales and check-in pages of the event's manager.
- `/hubs/notifications`: messages for admins (new and changed events) and managers (their event was approved, rejected or cancelled by an admin).

Pages reconnect on their own and then read the current numbers again. Messages are not stored, so someone without an open page does not get them later. A reverse proxy has to allow WebSockets. The app has to run as a single instance; several instances would need a SignalR backplane such as Redis.

## Reserved seating

A venue can have a seating plan with sections, rows and seats (Admin → Venues). For an event at such a venue, the manager can choose reserved seating and set the ticket type of every row. All other events have general admission.

- Buyers choose their seats on a live map. A seat is held for 10 minutes, and one user can hold up to 10 seats.
- The primary key of the table `SoldSeats` (event and seat) guarantees that a seat is sold only once per event. A refund frees it.
- Seats that are sold for an event that has not ended cannot be renamed or removed from the plan.
- The API shows the seats of tickets, but seats can only be bought on the website.

The demo data has one such event, "Chamber Music Evening". It is only added to an empty database, so an existing development database does not get it.

## API

The REST API is under `/api`. In Development its documentation is at `/scalar`, and the OpenAPI document at `/openapi/v1.json`.

API tokens are signed with a secret key. Set one before the first run (at least 32 characters):

```
dotnet user-secrets set "Jwt:Key" "<secret>" --project src/EventTicket.Web
```

`POST /api/auth/login` returns a token that is valid for 60 minutes. Send it as `Authorization: Bearer <token>`.

## Tests

```
dotnet test
```

The tests run the real application on their own SQL Server database, `EventTicket_Tests`. It is created at the start and deleted at the end, so your development data is not touched. They use LocalDB by default. To use another server, set `EVENTTICKET_TEST_CONNECTION` to a connection string whose database name ends in `_Tests`.

GitHub Actions builds the project and runs the tests on every pull request and every push to main.

## Logs

The app logs to the console and to `logs/eventticket-<date>.log` in the folder it runs in (`src/EventTicket.Web` with `dotnet run`). A new file starts every day and the last 14 are kept. Levels are set in the `Serilog` section of `appsettings.json`.

## Uploads

Event images uploaded by managers are saved in `src/EventTicket.Web/wwwroot/uploads`. The folder is not committed or published, so a deployment has to keep it on permanent storage.
