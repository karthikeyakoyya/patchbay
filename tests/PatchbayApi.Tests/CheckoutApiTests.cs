using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using PatchbayApi.Dtos;
using PatchbayApi.Models;
using Xunit;

namespace PatchbayApi.Tests;

/// <summary>
/// Integration tests through real HTTP: routing, model binding, JSON enums, status codes and
/// the database together. Each test uses its own equipment, member and a distinct future
/// window so the tests do not depend on run order.
/// </summary>
public class CheckoutApiTests : IClassFixture<ApiTestFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client;

    public CheckoutApiTests(ApiTestFactory factory)
    {
        _client = factory.CreateClient();
    }

    private static DateTime Day(int daysAhead, int hour) =>
        DateTime.UtcNow.Date.AddDays(daysAhead).AddHours(hour);

    private Task<HttpResponseMessage> Book(int equipmentId, int memberId, DateTime from, DateTime to) =>
        _client.PostAsJsonAsync("/api/checkouts", new CheckoutCreateDto(equipmentId, memberId, from, to), Json);

    [Fact]
    public async Task Post_Returns201_ThenOverlappingBooking_Returns409WithReason()
    {
        var first = await Book(1, 3, Day(10, 9), Day(10, 11));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var overlap = await Book(1, 3, Day(10, 10), Day(10, 12));
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);

        var error = await overlap.Content.ReadFromJsonAsync<ErrorResponseDto>(Json);
        Assert.Contains("already booked", error!.Message);
    }

    [Fact]
    public async Task Post_AllowsBackToBackBookings()
    {
        var first = await Book(2, 3, Day(11, 9), Day(11, 11));
        var second = await Book(2, 3, Day(11, 11), Day(11, 13));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    }

    [Fact]
    public async Task Post_Returns409_WhenMemberRoleCapIsReached()
    {
        // Member 2 is a plain Member with a cap of 2 active checkouts.
        Assert.Equal(HttpStatusCode.Created, (await Book(3, 2, Day(30, 9), Day(30, 10))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Book(4, 2, Day(30, 9), Day(30, 10))).StatusCode);

        var third = await Book(5, 2, Day(30, 9), Day(30, 10));

        Assert.Equal(HttpStatusCode.Conflict, third.StatusCode);
        var error = await third.Content.ReadFromJsonAsync<ErrorResponseDto>(Json);
        Assert.Contains("cap", error!.Message);
    }

    [Fact]
    public async Task Return_FreesTheSlot_ForRebooking()
    {
        var created = await Book(5, 3, Day(40, 9), Day(40, 11));
        var checkout = await created.Content.ReadFromJsonAsync<CheckoutResponseDto>(Json);

        var returned = await _client.PostAsync($"/api/checkouts/{checkout!.Id}/return", null);
        Assert.Equal(HttpStatusCode.OK, returned.StatusCode);
        var body = await returned.Content.ReadFromJsonAsync<CheckoutResponseDto>(Json);
        Assert.Equal(CheckoutStatus.Returned, body!.Status);

        var again = await Book(5, 3, Day(40, 9), Day(40, 11));
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task Availability_FlagsOnlyTheBookedItem_ForTheRequestedWindow()
    {
        await Book(2, 1, Day(20, 9), Day(20, 11));

        var from = Day(20, 10).ToString("O");
        var to = Day(20, 12).ToString("O");
        var items = await _client.GetFromJsonAsync<List<EquipmentAvailabilityDto>>(
            $"/api/equipment/availability?fromUtc={Uri.EscapeDataString(from)}&toUtc={Uri.EscapeDataString(to)}", Json);

        Assert.False(items!.Single(i => i.Id == 2).IsAvailable);
        Assert.True(items.Single(i => i.Id == 3).IsAvailable);
    }

    [Fact]
    public async Task Availability_Returns400_WhenWindowEndsBeforeItStarts()
    {
        var from = Day(21, 12).ToString("O");
        var to = Day(21, 9).ToString("O");

        var response = await _client.GetAsync(
            $"/api/equipment/availability?fromUtc={Uri.EscapeDataString(from)}&toUtc={Uri.EscapeDataString(to)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
