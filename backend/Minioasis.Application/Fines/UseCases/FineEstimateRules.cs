using Minioasis.Application.Fines.Models;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// The estimate of a late book's fine, as Koha's <c>C4::Overdues::CalcFine</c> at <c>v26.11.00</c> calculates it
/// when <c>finesCalendar</c> is <c>noFinesWhenClosed</c> (brief 022, part 3, rule 7).
/// </summary>
internal static class FineEstimateRules
{
    /// <summary>Koha's <c>closed_dates</c> answers for at most this many days after the first day of the range.</summary>
    public const int ClosedDaysRange = 365;

    /// <summary>The calendar date of a due date-time at its own offset from UTC, which is Koha's time zone.</summary>
    public static DateOnly DueDate(DateTimeOffset dueAt) => DateOnly.FromDateTime(dueAt.DateTime);

    /// <summary>Today, taken at the offset from UTC of the due date-time.</summary>
    public static DateOnly Today(DateTimeOffset dueAt, DateTimeOffset now) =>
        DateOnly.FromDateTime(now.ToOffset(dueAt.Offset).DateTime);

    /// <summary>A loan is late when its due date is before today, both at the due date-time's offset.</summary>
    public static bool IsLate(DateTimeOffset dueAt, DateTimeOffset now) => DueDate(dueAt) < Today(dueAt, now);

    /// <summary>
    /// The calendar days from the due date to today, less each closed day from the due date to today, both included.
    /// Only the closed days that the library system was asked for count. Never below 0.
    /// </summary>
    public static int DaysLate(DateOnly dueDate, DateOnly today, IReadOnlySet<DateOnly> closedDays)
    {
        ArgumentNullException.ThrowIfNull(closedDays);
        var closed = closedDays.Count(day => day >= dueDate && day <= today);
        return Math.Max(0, today.DayNumber - dueDate.DayNumber - closed);
    }

    /// <summary>
    /// The estimate for <paramref name="daysLate"/>: 0 within the grace period or without a charge period; otherwise
    /// the charge periods, rounded up when a started period counts and down when it does not, times the fine, at most
    /// the cap. Rounded to two decimal places.
    /// </summary>
    public static decimal Estimate(int daysLate, OverdueFineRules rules, bool finesIncludeGracePeriod)
    {
        ArgumentNullException.ThrowIfNull(rules);

        var daysAfterGrace = daysLate - rules.GraceDays;
        if (rules.ChargePeriod is not (> 0 and var chargePeriod) || daysAfterGrace <= 0)
        {
            return 0m;
        }

        var units = finesIncludeGracePeriod ? daysLate : daysAfterGrace;
        var periods = rules.ChargeAtStart ? (units + chargePeriod - 1) / chargePeriod : units / chargePeriod;
        var amount = periods * rules.Fine;
        if (rules.Cap > 0 && amount > rules.Cap)
        {
            amount = rules.Cap;
        }

        return FinesRules.Round(amount);
    }
}
