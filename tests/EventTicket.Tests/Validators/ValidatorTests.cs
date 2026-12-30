using EventTicket.Application.Dtos;
using EventTicket.Application.Validators;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;

namespace EventTicket.Tests.Validators;

public class ValidatorTests
{
    [Theory]
    [InlineData("name@example.com", true)]
    [InlineData(" first.last@mail.example.az ", true)]
    [InlineData("name@host", false)]
    [InlineData("name@example.", false)]
    [InlineData("na me@example.com", false)]
    public void Registration_needs_a_complete_email(string email, bool valid) =>
        Assert.Equal(valid, new RegisterViewModelValidator(TestTexts.Localizer).Validate(new RegisterViewModel { Email = email }).IsValid);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void An_event_must_end_after_it_starts(int hours, bool valid)
    {
        var start = new DateTime(2030, 1, 1, 18, 0, 0);
        var form = new EventFormViewModel { StartDate = start, EndDate = start.AddHours(hours) };

        Assert.Equal(valid, new EventFormViewModelValidator(TestTexts.Localizer).Validate(form).IsValid);
    }

    [Theory]
    [InlineData("10", true)]
    [InlineData("10.50", true)]
    [InlineData("10.500", true)]
    [InlineData("0.001", false)]
    public void A_price_has_at_most_2_decimals(string price, bool valid)
    {
        var form = new TicketTypeFormViewModel
        {
            Price = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture)
        };

        Assert.Equal(valid, new TicketTypeFormViewModelValidator(TestTexts.Localizer).Validate(form).IsValid);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData(40.4, 49.8, true)]
    [InlineData(0.0, 0.0, true)]
    [InlineData(40.4, null, false)]
    [InlineData(null, 49.8, false)]
    public void A_venue_has_both_coordinates_or_none(double? latitude, double? longitude, bool valid)
    {
        var form = new VenueFormViewModel { Latitude = (decimal?)latitude, Longitude = (decimal?)longitude };

        Assert.Equal(valid, new VenueFormViewModelValidator(TestTexts.Localizer).Validate(form).IsValid);
    }

    [Theory]
    [InlineData("SUMMER-25", DiscountType.Percentage, 100, 1, true)]
    [InlineData(" summer_25 ", DiscountType.FixedAmount, 500, 1, true)]
    [InlineData("SUMMER 25", DiscountType.Percentage, 10, 1, false)]
    [InlineData("YAZ\u0130", DiscountType.Percentage, 10, 1, false)]
    [InlineData("SUMMER", DiscountType.Percentage, 100.01, 1, false)]
    [InlineData("SUMMER", DiscountType.FixedAmount, 0.001, 1, false)]
    [InlineData("SUMMER", DiscountType.Percentage, 10, 0, false)]
    [InlineData("SUMMER", (DiscountType)9, 10, 1, false)]
    public void Discount_codes_have_valid_values(string code, DiscountType type, double value, int days, bool valid)
    {
        var start = new DateTime(2030, 1, 1);
        var form = new DiscountCodeFormViewModel
        {
            Code = code, Type = type, Value = (decimal)value, ValidFrom = start, ValidUntil = start.AddDays(days)
        };

        Assert.Equal(valid, new DiscountCodeFormViewModelValidator(TestTexts.Localizer).Validate(form).IsValid);
    }

    [Fact]
    public void Event_queries_have_length_limits()
    {
        var validator = new EventQueryDtoValidator();

        Assert.True(validator.Validate(new EventQueryDto()).IsValid);
        Assert.False(validator.Validate(new EventQueryDto { Search = new string('a', 201) }).IsValid);
        Assert.False(validator.Validate(new EventQueryDto { City = new string('a', 101) }).IsValid);
        Assert.False(validator.Validate(new EventQueryDto { CategoryId = 0 }).IsValid);
    }

    [Fact]
    public void Login_requests_have_length_limits()
    {
        var validator = new LoginRequestDtoValidator();

        Assert.True(validator.Validate(new LoginRequestDto { Email = "a@example.com", Password = "x" }).IsValid);
        Assert.False(validator.Validate(new LoginRequestDto { Password = new string('a', 101) }).IsValid);
    }
}
