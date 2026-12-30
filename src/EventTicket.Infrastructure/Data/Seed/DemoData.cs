using EventTicket.Application.Common;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;

namespace EventTicket.Infrastructure.Data.Seed;

/// <summary>Builds the demo entities. Dates are relative to today so the data never goes stale.</summary>
internal static class DemoData
{
    private const string ReservedSeatingEvent = "Chamber Music Evening";

    public static List<(AppUser User, string Role)> CreateUsers(DateTime today)
    {
        return
        [
            (NewUser("admin@eventticket.az", "Aysel Mammadova"), RoleNames.Admin),
            (NewUser("manager1@eventticket.az", "Rashad Aliyev"), RoleNames.Manager),
            (NewUser("manager2@eventticket.az", "Leyla Hasanova"), RoleNames.Manager),
            (NewUser("user1@eventticket.az", "Nigar Huseynova"), RoleNames.User),
            (NewUser("user2@eventticket.az", "Elvin Guliyev"), RoleNames.User),
            (NewUser("user3@eventticket.az", "Gunel Ismayilova"), RoleNames.User),
            (NewUser("user4@eventticket.az", "Tural Abbasov"), RoleNames.User),
            (NewUser("user5@eventticket.az", "Sevinj Karimova"), RoleNames.User),
        ];

        AppUser NewUser(string email, string fullName) => new()
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            CreatedAt = today.AddDays(-120)
        };
    }

    public static List<Event> CreateEvents(IReadOnlyList<AppUser> managers, DateTime today)
    {
        var concert = new Category { Name = "Concert" };
        var theatre = new Category { Name = "Theatre" };
        var sport = new Category { Name = "Sport" };
        var conference = new Category { Name = "Conference" };
        var exhibition = new Category { Name = "Exhibition" };
        var kids = new Category { Name = "Kids" };

        // The venues are made up, but the coordinates are real points on their streets (from OpenStreetMap).
        var seasideArena = new Venue { Name = "Baku Seaside Arena", City = "Baku", Address = "Neftchilar Avenue 120", Capacity = 8000, Latitude = 40.371640m, Longitude = 49.850005m };
        var cityTheatre = new Venue { Name = "Icherisheher Drama Theatre", City = "Baku", Address = "Istiglaliyyat Street 18", Capacity = 600, Latitude = 40.368441m, Longitude = 49.832779m };
        var ganjaHall = new Venue { Name = "Ganja Concert Hall", City = "Ganja", Address = "Heydar Aliyev Avenue 45", Capacity = 1200, Latitude = 40.685655m, Longitude = 46.363495m };
        var sumgaitSports = new Venue { Name = "Sumgait Sports Palace", City = "Sumgait", Address = "Sulh Street 7", Capacity = 3000, Latitude = 40.589854m, Longitude = 49.677094m };
        var shekiCenter = new Venue { Name = "Sheki Cultural Center", City = "Sheki", Address = "M. F. Akhundzade Avenue 32", Capacity = 400, Latitude = 41.200392m, Longitude = 47.187187m };

        // The only venue with a seating plan.
        var chamberHall = new Venue
        {
            Name = "Khazar Chamber Hall", City = "Baku", Address = "Nizami Street 95", Capacity = 120,
            SeatSections = [NewSection("Parterre", 1, rows: 6, seats: 14), NewSection("Balcony", 2, rows: 2, seats: 12)]
        };

        var (first, second) = (managers[0], managers[1]);

        return
        [
            // Past events
            NewEvent("Autumn Jazz Night", "An evening of jazz and mugham fusion with local bands.",
                concert, seasideArena, first, startsInDays: -40, hour: 20, durationHours: 3, EventStatus.Approved,
                [Type("Standard", 30, 2000), Type("Fan Zone", 55, 500), Type("VIP", 120, 100)]),
            NewEvent("Baku Developer Day", "Talks and workshops on cloud, mobile and AI for software developers.",
                conference, cityTheatre, second, startsInDays: -20, hour: 10, durationHours: 8, EventStatus.Approved,
                [Type("Standard", 40, 400), Type("Workshop Pass", 90, 80)]),
            NewEvent("Sumgait Boxing Evening", "Eight amateur bouts across four weight classes.",
                sport, sumgaitSports, first, startsInDays: -7, hour: 19, durationHours: 4, EventStatus.Approved,
                [Type("Standard", 15, 2000), Type("Ringside", 60, 150)]),

            // Upcoming, approved
            NewEvent("Caspian Rock Festival", "Six rock bands on one stage by the sea.",
                concert, seasideArena, first, startsInDays: 25, hour: 18, durationHours: 6, EventStatus.Approved,
                [Type("Standard", 45, 5000), Type("Fan Zone", 80, 1000), Type("VIP", 180, 200)]),
            NewEvent("Symphony Under the Stars", "Classical favourites and works by Azerbaijani composers.",
                concert, ganjaHall, second, startsInDays: 40, hour: 19, durationHours: 2, EventStatus.Approved,
                [Type("Standard", 25, 900), Type("VIP", 70, 100)]),
            NewEvent("The Merchant's Daughter", "A new drama set in the old city of Baku.",
                theatre, cityTheatre, first, startsInDays: 12, hour: 19, durationHours: 2, EventStatus.Approved,
                [Type("Balcony", 12, 200), Type("Standard", 20, 300), Type("VIP", 50, 40)]),
            NewEvent("Winter Futsal Cup Final", "The two best regional futsal teams play for the cup.",
                sport, sumgaitSports, second, startsInDays: 18, hour: 17, durationHours: 3, EventStatus.Approved,
                [Type("Standard", 10, 2500), Type("VIP", 40, 150)]),
            NewEvent("Startup Summit Azerbaijan", "Founders and investors meet for a day of pitches and panels.",
                conference, seasideArena, second, startsInDays: 60, hour: 9, durationHours: 9, EventStatus.Approved,
                [Type("Standard", 60, 1500), Type("Business", 150, 300), Type("VIP", 300, 50)]),
            NewEvent("Silk Road Crafts Exhibition", "Shebeke, silk and copper work by masters from Sheki.",
                exhibition, shekiCenter, first, startsInDays: 30, hour: 11, durationHours: 7, EventStatus.Approved,
                [Type("Standard", 8, 350), Type("Guided Tour", 20, 50)]),
            NewEvent("Puppet Tales for Children", "Folk tales performed with handmade puppets. Ages 4 and up.",
                kids, cityTheatre, second, startsInDays: 9, hour: 12, durationHours: 1, EventStatus.Approved,
                [Type("Child", 8, 300), Type("Adult", 12, 250)]),

            // The rows of its ticket types are in CreateSeatRows, and the quantities are the seats in these rows.
            NewEvent(ReservedSeatingEvent, "String quartets by Gara Garayev, Fikrat Amirov and Shostakovich. Choose your own seats.",
                concert, chamberHall, first, startsInDays: 21, hour: 19, durationHours: 2, EventStatus.Approved,
                [Type("Balcony", 20, 24), Type("Standard", 35, 56), Type("VIP", 60, 28)], hasReservedSeating: true),

            // Waiting for admin approval
            NewEvent("Comedy Evening in Ganja", "Two one-act comedies by a touring theatre company.",
                theatre, ganjaHall, first, startsInDays: 50, hour: 19, durationHours: 2, EventStatus.Pending,
                [Type("Standard", 15, 1000), Type("VIP", 40, 80)]),
            NewEvent("Modern Art of the Caucasus", "Paintings and installations by thirty young artists.",
                exhibition, seasideArena, second, startsInDays: 75, hour: 10, durationHours: 9, EventStatus.Pending,
                [Type("Standard", 10, 3000), Type("Student", 5, 1000)]),
            NewEvent("Little Scientists Show", "Safe and noisy science experiments for school children.",
                kids, sumgaitSports, first, startsInDays: 35, hour: 13, durationHours: 2, EventStatus.Pending,
                [Type("Standard", 10, 1500), Type("Family (4 people)", 32, 200)]),

            // Rejected and cancelled
            NewEvent("Midnight Street Race", "Night car race through the city centre.",
                sport, ganjaHall, second, startsInDays: 45, hour: 23, durationHours: 3, EventStatus.Rejected,
                [Type("Standard", 20, 800), Type("VIP", 75, 50)],
                rejectionReason: "The venue is not suitable for motorsport and no safety permit was provided."),
            NewEvent("Acoustic Evening in Sheki", "An intimate acoustic set. Cancelled because of the artist's illness.",
                concert, shekiCenter, first, startsInDays: 15, hour: 19, durationHours: 2, EventStatus.Cancelled,
                [Type("Standard", 18, 300), Type("VIP", 45, 40)]),
        ];

        static SeatSection NewSection(string name, int position, int rows, int seats) => new()
        {
            Name = name,
            Position = position,
            Rows = Enumerable.Range(1, rows)
                .Select(row => new SeatRow
                {
                    Name = $"{row}",
                    Position = row,
                    Seats = Enumerable.Range(1, seats).Select(number => new Seat { Number = number }).ToList()
                })
                .ToList()
        };

        static TicketType Type(string name, decimal price, int quantity) =>
            new() { Name = name, Price = price, Quantity = quantity };

        Event NewEvent(string title, string description, Category category, Venue venue, AppUser manager,
            int startsInDays, int hour, int durationHours, EventStatus status, List<TicketType> ticketTypes,
            string? rejectionReason = null, bool hasReservedSeating = false)
        {
            var start = today.AddDays(startsInDays).AddHours(hour - BakuTime.UtcOffsetHours);
            return new Event
            {
                Title = title,
                Description = description,
                ImageUrl = $"https://placehold.co/800x450?text={Uri.EscapeDataString(title)}",
                StartDate = start,
                EndDate = start.AddHours(durationHours),
                Status = status,
                RejectionReason = rejectionReason,
                CreatedAt = today.AddDays(Math.Min(startsInDays, 0) - 30),
                Category = category,
                Venue = venue,
                Manager = manager,
                HasReservedSeating = hasReservedSeating,
                TicketTypes = ticketTypes
            };
        }
    }

    /// <summary>VIP is in the first two rows of the parterre, Standard behind it, and the balcony has its own type.</summary>
    public static List<EventSeatRow> CreateSeatRows(IReadOnlyList<Event> events)
    {
        var ev = events.Single(e => e.Title == ReservedSeatingEvent);
        return ev.Venue.SeatSections
            .SelectMany(s => s.Rows, (section, row) => new EventSeatRow
            {
                Event = ev,
                SeatRow = row,
                TicketType = ev.TicketTypes.Single(t =>
                    t.Name == (section.Name == "Balcony" ? "Balcony" : row.Position <= 2 ? "VIP" : "Standard"))
            })
            .ToList();
    }

    public static List<Order> CreateOrders(IReadOnlyList<Event> events, IReadOnlyList<AppUser> customers, DateTime today)
    {
        return
        [
            // Past events: most tickets were checked in
            NewOrder(0, "Autumn Jazz Night", 50, OrderStatus.Paid, checkedIn: true, ("Standard", 2)),
            NewOrder(1, "Autumn Jazz Night", 48, OrderStatus.Paid, checkedIn: true, ("VIP", 1), ("Fan Zone", 1)),
            NewOrder(2, "Baku Developer Day", 30, OrderStatus.Paid, checkedIn: true, ("Workshop Pass", 1)),
            NewOrder(3, "Baku Developer Day", 28, OrderStatus.Paid, checkedIn: false, ("Standard", 1)),
            NewOrder(4, "Sumgait Boxing Evening", 12, OrderStatus.Paid, checkedIn: true, ("Ringside", 2)),

            // Upcoming events
            NewOrder(0, "Caspian Rock Festival", 10, OrderStatus.Paid, checkedIn: false, ("Fan Zone", 2)),
            NewOrder(1, "The Merchant's Daughter", 6, OrderStatus.Paid, checkedIn: false, ("Standard", 2)),
            NewOrder(2, "Puppet Tales for Children", 5, OrderStatus.Paid, checkedIn: false, ("Child", 2), ("Adult", 1)),
            NewOrder(3, "Startup Summit Azerbaijan", 3, OrderStatus.Paid, checkedIn: false, ("Business", 1)),
            WithSeats(NewOrder(2, ReservedSeatingEvent, 4, OrderStatus.Paid, checkedIn: false, ("VIP", 2)), "Parterre", row: 1, firstSeat: 7),
            WithSeats(NewOrder(3, ReservedSeatingEvent, 2, OrderStatus.Paid, checkedIn: false, ("Standard", 3)), "Parterre", row: 4, firstSeat: 5),
            NewOrder(4, "Winter Futsal Cup Final", 1, OrderStatus.Pending, checkedIn: false, ("Standard", 3)),
            NewOrder(1, "Symphony Under the Stars", 8, OrderStatus.Cancelled, checkedIn: false, ("VIP", 1)),
            NewOrder(0, "Acoustic Evening in Sheki", 14, OrderStatus.Refunded, checkedIn: false, ("Standard", 2)),
        ];

        // Gives the tickets seats next to each other. The row must be one of their ticket type.
        Order WithSeats(Order order, string sectionName, int row, int firstSeat)
        {
            foreach (var (index, ticket) in order.Tickets.Index())
            {
                var ev = events.Single(e => e.TicketTypes.Contains(ticket.TicketType));
                var seatRow = ev.Venue.SeatSections.Single(s => s.Name == sectionName).Rows.Single(r => r.Position == row);
                var seat = seatRow.Seats.Single(s => s.Number == firstSeat + index);
                (ticket.SeatSection, ticket.SeatRow, ticket.SeatNumber) = (sectionName, seatRow.Name, seat.Number);
                ticket.SoldSeat = new SoldSeat { Event = ev, Seat = seat };
            }

            return order;
        }

        Order NewOrder(int customer, string eventTitle, int daysAgo, OrderStatus status, bool checkedIn,
            params (string TypeName, int Count)[] items)
        {
            var ev = events.Single(e => e.Title == eventTitle);
            var order = new Order
            {
                User = customers[customer],
                Status = status,
                CreatedAt = today.AddDays(-daysAgo).AddHours(9)
            };

            foreach (var (typeName, count) in items)
            {
                var ticketType = ev.TicketTypes.Single(t => t.Name == typeName);
                order.TotalPrice += ticketType.Price * count;

                // Only paid tickets count as sold.
                if (status == OrderStatus.Paid)
                {
                    ticketType.SoldCount += count;
                }

                for (var i = 0; i < count; i++)
                {
                    order.Tickets.Add(new Ticket
                    {
                        TicketType = ticketType,
                        UnitPrice = ticketType.Price,
                        Code = Guid.NewGuid().ToString("N"),
                        IsCheckedIn = checkedIn,
                        CheckedInAt = checkedIn ? ev.StartDate.AddMinutes(-20) : null
                    });
                }
            }

            return order;
        }
    }

    /// <summary>Every author has a paid ticket for the event in <see cref="CreateOrders"/>.</summary>
    public static List<Review> CreateReviews(IReadOnlyList<Event> events, IReadOnlyList<AppUser> customers)
    {
        return
        [
            NewReview(0, "Autumn Jazz Night", 5, "Wonderful evening! The mugham part was the highlight for me."),
            NewReview(1, "Autumn Jazz Night", 4, "Great music and a good view from the VIP seats, but the queue at the entrance was long.",
                "Thank you, Elvin! We will open more entrances next time."),
            NewReview(2, "Baku Developer Day", 4, "The cloud workshop was very practical. I would like more time for questions."),
            NewReview(3, "Baku Developer Day", 2, "Interesting talks, but the hall was too hot and the schedule ran late.",
                "We are sorry about that. We have passed your comment on to the venue."),
            NewReview(4, "Sumgait Boxing Evening", 5, comment: null),
        ];

        Review NewReview(int customer, string eventTitle, int rating, string? comment, string? reply = null)
        {
            var ev = events.Single(e => e.Title == eventTitle);
            return new Review
            {
                Event = ev,
                User = customers[customer],
                Rating = rating,
                Comment = comment,
                CreatedAt = ev.EndDate.AddDays(1).AddHours(customer),
                ManagerReply = reply,
                RepliedAt = reply is null ? null : ev.EndDate.AddDays(2)
            };
        }
    }
}
