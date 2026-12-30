using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Tests.Setup;

namespace EventTicket.Tests.Services;

public class SeatingPlanTests(TestApp app) : AppTest(app)
{
    [Fact]
    public async Task A_plan_consists_of_sections_with_rows_that_can_have_different_lengths()
    {
        var venueId = (await CreateEventAsync(capacity: 100)).VenueId;

        AssertSucceeded(await AddSectionAsync(venueId, " Parterre ", rows: 2, seats: 10));
        AssertSucceeded(await AddSectionAsync(venueId, "Balcony", rows: 1, seats: 4));
        var parterre = (await GetAsync(venueId)).Sections[0];
        AssertSucceeded(await Call((ISeatingPlanService s) => s.AddRowAsync(venueId, parterre.Id, Row("VIP", 3))));
        AssertSucceeded(await Call((ISeatingPlanService s) => s.UpdateRowAsync(venueId, parterre.Rows[0].Id, Row("1", 12))));
        AssertSucceeded(await Call((ISeatingPlanService s) => s.UpdateRowAsync(venueId, parterre.Rows[1].Id, Row("2a", 8))));

        var plan = await GetAsync(venueId);
        Assert.Equal(["Parterre", "Balcony"], plan.Sections.Select(s => s.Name));
        Assert.Equal([("1", 12), ("2a", 8), ("VIP", 3)], plan.Sections[0].Rows.Select(r => (r.Name, r.SeatCount)));
        Assert.Equal(27, plan.SeatCount);

        AssertSucceeded(await Call((ISeatingPlanService s) => s.DeleteRowAsync(venueId, parterre.Rows[0].Id)));
        AssertSucceeded(await Call((ISeatingPlanService s) => s.DeleteSectionAsync(venueId, plan.Sections[1].Id)));
        Assert.Equal(11, (await GetAsync(venueId)).SeatCount);
    }

    [Fact]
    public async Task Names_are_unique_and_the_plan_fits_into_the_venue()
    {
        var venueId = (await CreateEventAsync(capacity: 20)).VenueId;
        AssertSucceeded(await AddSectionAsync(venueId, "Parterre", rows: 2, seats: 5));
        var section = (await GetAsync(venueId)).Sections[0];

        Assert.False((await AddSectionAsync(venueId, "Parterre", rows: 1, seats: 1)).Succeeded);
        Assert.False((await Call((ISeatingPlanService s) => s.AddRowAsync(venueId, section.Id, Row("2", 1)))).Succeeded);
        Assert.False((await AddSectionAsync(venueId, "Balcony", rows: 1, seats: 11)).Succeeded);
        Assert.False((await Call((ISeatingPlanService s) => s.UpdateRowAsync(venueId, section.Rows[0].Id, Row("1", 16)))).Succeeded);
        Assert.Equal(10, (await GetAsync(venueId)).SeatCount); // Nothing was saved.

        var form = (await Call((IVenueService s) => s.GetForEditAsync(venueId)))!;
        form.Capacity = 9;
        Assert.False((await Call((IVenueService s) => s.UpdateAsync(venueId, form))).Succeeded);
    }

    [Fact]
    public async Task Sections_and_rows_are_only_found_at_their_own_venue()
    {
        var venueId = (await CreateEventAsync()).VenueId;
        var otherId = (await CreateEventAsync()).VenueId;
        await AddSectionAsync(venueId, "Parterre", rows: 1, seats: 5);
        var section = (await GetAsync(venueId)).Sections[0];

        Assert.True((await Call((ISeatingPlanService s) => s.DeleteSectionAsync(otherId, section.Id))).IsNotFound);
        Assert.True((await Call((ISeatingPlanService s) => s.DeleteRowAsync(otherId, section.Rows[0].Id))).IsNotFound);
        Assert.True((await AddSectionAsync(int.MaxValue, "Parterre", rows: 1, seats: 1)).IsNotFound);
    }

    private Task<OperationResult> AddSectionAsync(int venueId, string name, int rows, int seats) =>
        Call((ISeatingPlanService s) => s.AddSectionAsync(
            venueId, new SeatSectionFormViewModel { Name = name, RowCount = rows, SeatsPerRow = seats }));

    private async Task<SeatingPlanViewModel> GetAsync(int venueId) =>
        (await Call((ISeatingPlanService s) => s.GetAsync(venueId)))!;

    private static SeatRowFormViewModel Row(string name, int seats) => new() { Name = name, SeatCount = seats };

    private static void AssertSucceeded(OperationResult result) =>
        Assert.True(result.Succeeded, string.Join(" ", result.Errors));
}
