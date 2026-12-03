using System.Globalization;
using Lifepoint.Shared.Scheduling;

namespace Lifepoint.Web.Services;

/// <summary>Every date and time on screen is shown in clinic local time, in one format.</summary>
public static class ClinicFormat
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("en-US");

    public static string Time(this ClinicTime clinic, DateTimeOffset instant) => clinic.ToLocal(instant).ToString("h:mm tt", Culture);

    public static string Time(TimeOnly time) => time.ToString("h:mm tt", Culture);

    public static string Date(DateOnly date) => date.ToString("ddd, MMM d", Culture);

    public static string LongDate(DateOnly date) => date.ToString("dddd, MMMM d, yyyy", Culture);

    public static string Date(this ClinicTime clinic, DateTimeOffset instant) => clinic.ToLocal(instant).ToString("ddd, MMM d", Culture);

    public static string DateTime(this ClinicTime clinic, DateTimeOffset instant) =>
        clinic.ToLocal(instant).ToString("ddd, MMM d · h:mm tt", Culture);

    /// <summary>A leave block stored as [first day 00:00, day after last 00:00) shown as its inclusive days.</summary>
    public static string LeaveDays(this ClinicTime clinic, LeaveDto leave)
    {
        var first = DateOnly.FromDateTime(clinic.ToLocal(leave.StartsAt).DateTime);
        var last = DateOnly.FromDateTime(clinic.ToLocal(leave.EndsAt.AddTicks(-1)).DateTime);
        return first == last ? Date(first) : $"{Date(first)} – {Date(last)}";
    }

    public static string DayName(DayOfWeek day) => Culture.DateTimeFormat.GetDayName(day);
}
