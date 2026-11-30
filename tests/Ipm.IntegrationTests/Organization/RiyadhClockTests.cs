using Ipm.Application.Common;
using Ipm.IntegrationTests.Infrastructure;

namespace Ipm.IntegrationTests.Organization;

/// <summary>
/// Spec 12 R12: the bounds of a calendar day in the organization time zone. Pure rules, but the zone is shared by the whole application, so
/// they run in the API collection (never beside a test that changes it) and put it back.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class RiyadhClockTests
{
    private static void InZone(string zone, Action test)
    {
        var before = RiyadhClock.ZoneId;
        try
        {
            RiyadhClock.Use(zone);
            Assert.Equal(zone, RiyadhClock.ZoneId);
            test();
        }
        finally
        {
            RiyadhClock.Use(before);
        }
    }

    [Fact]
    public void R12_a_day_in_Riyadh_runs_from_21_00_UTC_of_the_day_before() => InZone("Asia/Riyadh", () =>
    {
        var day = new DateOnly(2026, 5, 1);

        var start = RiyadhClock.StartOfDay(day);
        var end = RiyadhClock.EndOfDay(day);

        Assert.Equal(new DateTimeOffset(2026, 4, 30, 21, 0, 0, TimeSpan.Zero), start);
        Assert.Equal(TimeSpan.Zero, start.Offset);
        Assert.Equal(new DateTimeOffset(2026, 5, 1, 21, 0, 0, TimeSpan.Zero), end);
        Assert.Equal(TimeSpan.Zero, end.Offset);
        Assert.Equal(day, RiyadhClock.DayOf(start));
        Assert.Equal(day.AddDays(-1), RiyadhClock.DayOf(start.AddTicks(-1)));
        Assert.Equal(day, RiyadhClock.DayOf(end.AddTicks(-1)));
        Assert.Equal(day.AddDays(1), RiyadhClock.DayOf(end));
    });

    [Fact]
    public void R12_the_first_and_last_possible_days_do_not_overflow() => InZone("Asia/Riyadh", () =>
    {
        Assert.Equal(DateTimeOffset.MinValue, RiyadhClock.StartOfDay(DateOnly.MinValue));
        Assert.Equal(DateTimeOffset.MaxValue, RiyadhClock.EndOfDay(DateOnly.MaxValue));
    });

    /// <summary>Zones whose daylight saving changes at midnight, so a day can start late or midnight can happen twice.</summary>
    [Theory]
    [InlineData("America/Santiago")]
    [InlineData("America/Havana")]
    [InlineData("Asia/Beirut")]
    [InlineData("Europe/London")]
    public void R12_every_day_of_a_zone_with_daylight_saving_starts_where_the_previous_one_ends(string zone) => InZone(zone, () =>
    {
        for (var day = new DateOnly(2026, 1, 1); day.Year == 2026; day = day.AddDays(1))
        {
            var start = RiyadhClock.StartOfDay(day);

            Assert.Equal(day, RiyadhClock.DayOf(start));
            Assert.Equal(day.AddDays(-1), RiyadhClock.DayOf(start.AddMinutes(-1)));
            Assert.Equal(RiyadhClock.StartOfDay(day.AddDays(1)), RiyadhClock.EndOfDay(day));
        }
    });
}
