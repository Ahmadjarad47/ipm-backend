namespace Ipm.Domain.Config;

/// <summary>
/// Spec 16 R13: the working days of the organization as ISO day numbers (1 Monday … 7 Sunday), and the length of work in working days.
/// The default is Sunday to Thursday (Friday and Saturday off).
/// </summary>
public static class WorkCalendar
{
    public static readonly IReadOnlyList<int> DefaultDays = [1, 2, 3, 4, 7];

    /// <summary>R13: at least one day, each from 1 to 7, none repeated.</summary>
    public static bool IsValid(IReadOnlyCollection<int>? days) =>
        days is { Count: > 0 } && days.All(d => d is >= 1 and <= 7) && days.Distinct().Count() == days.Count;

    /// <summary>The ISO number of a day of the week (Monday 1 … Sunday 7).</summary>
    public static int IsoDay(DayOfWeek day) => day == DayOfWeek.Sunday ? 7 : (int)day;

    /// <summary>
    /// R13: the working days from <paramref name="start"/> to <paramref name="due"/>, both included; null when either is missing or the
    /// due date comes first.
    /// </summary>
    public static int? Count(DateOnly? start, DateOnly? due, IReadOnlyCollection<int> days)
    {
        if (start is not { } from || due is not { } to || to < from)
        {
            return null;
        }

        var working = days.ToHashSet();
        var total = to.DayNumber - from.DayNumber + 1;
        var count = total / 7 * working.Count;
        for (var i = 0; i < total % 7; i++)
        {
            if (working.Contains(IsoDay(from.AddDays(i).DayOfWeek)))
            {
                count++;
            }
        }

        return count;
    }
}
