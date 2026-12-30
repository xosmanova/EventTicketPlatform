# EventTicket — Event & Ticket Platform

## Stack
- ASP.NET Core MVC on .NET 10, C#
- Entity Framework Core + SQL Server
- ASP.NET Core Identity with roles: User, Manager, Admin
- OpenAPI + Scalar for API docs
- SignalR for live updates, with the @microsoft/signalr client in wwwroot/lib/signalr
- Local development uses SQL Server LocalDB or SQL Server Express (no Docker yet)
- Docker + docker-compose will be added later (part 9), then deployed to a Linux VPS

## Architecture (Clean Architecture)
- EventTicket.Domain: entities, enums. No project dependencies; the only allowed NuGet package is Microsoft.Extensions.Identity.Stores, so AppUser can inherit from IdentityUser.
- EventTicket.Application: services, interfaces, DTOs, ViewModels, validators. Depends on Domain.
- EventTicket.Infrastructure: AppDbContext, EF configurations, migrations, seed data, email, QR, PDF, repositories. Depends on Application.
- EventTicket.Web: MVC controllers, Views, Areas (Admin, Manager), API controllers under Controllers/Api. Depends on Application and Infrastructure (only for DI registration).

## Roles
- User: browses events, buys tickets, sees "My Tickets" with QR codes and a PDF per order, reviews past events they had a paid ticket for.
- Manager: creates/edits own events and ticket types, chooses general admission or reserved seating and the rows of every ticket type, sees sales stats, checks tickets in by QR code, replies to reviews.
- Admin: approves/rejects events, manages users, roles, categories, venues and their seating plans, sees all orders and a dashboard, hides reviews.

## Entities
- AppUser : IdentityUser (FullName, CreatedAt, PreferredLanguage [az, en, ru])
- Category (Id, Name)
- Venue (Id, Name, City, Address, Capacity, Latitude, Longitude; the coordinates are both set or both null)
- SeatSection (Id, VenueId, Name, Position), SeatRow (Id, SectionId, Name, Position), Seat (Id, RowId, Number): the optional seating plan of a venue
- Event (Id, Title, Description, ImageUrl, StartDate, EndDate, Status [Pending, Approved, Rejected, Cancelled], RejectionReason, HasReservedSeating, CategoryId, VenueId, ManagerId, CreatedAt)
- TicketType (Id, EventId, Name, Price, Quantity, SoldCount). With reserved seating, Quantity is the number of seats in its rows (UpdateSeatQuantitiesAsync).
- EventSeatRow (EventId, SeatRowId, TicketTypeId; the key is EventId + SeatRowId). Rows without one are not on sale.
- SeatHold (EventId, SeatId, UserId, ExpiresAt; the key is EventId + SeatId)
- SoldSeat (EventId, SeatId, TicketId; the key is EventId + SeatId, so the database refuses to sell a seat twice). A refund deletes it.
- DiscountCode (Id, EventId, Code (upper case, unique per event), Type [Percentage, FixedAmount], Value, MaxUses, UsedCount, ValidFrom, ValidUntil, IsActive, TicketTypeId (null = all types)). A use is one paid order; a fixed amount is taken off the whole order.
- Order (Id, UserId, TotalPrice (paid, after the discount), DiscountCodeId, Status [Pending, Paid, Cancelled, Refunded], CreatedAt)
- Ticket (Id, OrderId, TicketTypeId, UnitPrice, DiscountAmount, Code (unique, used for QR), IsCheckedIn, CheckedInAt, SeatSection, SeatRow, SeatNumber (a copy of the names, null with general admission))
- Favorite (UserId, EventId, CreatedAt; the key is UserId + EventId)
- Review (Id, EventId, UserId, Rating (1-5), Comment, CreatedAt, IsHidden, ManagerReply, RepliedAt; unique per EventId + UserId). Hidden reviews are never public and do not count in the average.

## Conventions
- Use async/await everywhere for DB calls.
- Controllers stay thin; business logic lives in Application services.
- Use ViewModels for views, DTOs for API. Never expose entities directly.
- Use Fluent API configurations (IEntityTypeConfiguration), not data annotations, for DB mapping.
- Money uses decimal(18,2). Currency is AZN.
- Revenue is the sum of UnitPrice - DiscountAmount over tickets of paid orders, never TicketType.Price.
- Emails: services call EmailNotifications after the transaction is committed; it never throws. Texts are in Application/Emails/EmailTemplates and are built from EmailBlocks, which create the HTML and the plain text and do the encoding. Links come from IAppLinks. Never call IEmailSender directly; emails go through the queue.
- Seats: a hold lasts 10 minutes and a user can hold 10 seats (SeatRules). Every query must ignore expired holds itself; SeatHoldCleanupService only tidies up. Holding, buying, refunding and changing rows lock the event first (RowLocks). Seats that are sold for an event that has not ended cannot be renamed or removed. Show a seat with texts.Seat(label).
- Live updates (SignalR): services call IRealtimeNotifier after the transaction is committed; it only queues and never throws. Web/Realtime sends the messages in the background with data read at that moment. EventHub has the tickets (public) and sales (the event's manager) of single events, NotificationHub the toasts of admins and managers. Hub methods check roles and ownership themselves. Toasts are in the PreferredLanguage of the person who gets them.
- Only users with a confirmed email address can buy tickets. OrderService checks this for the website and the API.
- Languages: Azerbaijani (default), English, Russian. The website uses the culture cookie, the API the Accept-Language header. Every text users see comes from Application/Resources/Texts.{az,en,ru}.resx through IStringLocalizer<Texts>, named `L` in views and panel controllers and `texts` elsewhere. The key is the English text, written as a literal inside the brackets; ResourceTests fails if one is missing in any language. Content that users enter is not translated.
- Emails and ticket PDFs are in the PreferredLanguage of the person who gets them (CurrentLanguage.Use), not of the current request.
- Show money with ToAzn(). Use CultureInfo.InvariantCulture for numbers and dates that a machine reads (attributes, scripts, files).
- Exports go through ExportTable, whose CSV and Excel writers escape text that a spreadsheet would run as a formula.
- UI uses Bootstrap 5, clean and modern, responsive.
- Secrets never go in committed appsettings files; use dotnet user-secrets locally and environment variables in Docker/production.
- After each task: make sure `dotnet build` succeeds with no errors, then commit on the feature branch with a clear message.
- LocalDB on this machine crashes under heavy parallel load. Run test suites and temporary app instances one at a time, never in parallel.
