namespace Lifepoint.Shared.Scheduling;

/// <summary>
/// The clinic's wall clock. Working hours and leave days are entered in clinic local time; the database stores UTC.
/// Configured with <c>Clinic:TimeZone</c> (an IANA id, default Asia/Manila) in both the API and the Web app.
/// </summary>
public sealed class ClinicTime
{
    public const string ConfigKey = "Clinic:TimeZone";
    public const string DefaultTimeZone = "Asia/Manila";

    public ClinicTime(string? timeZoneId = null)
    {
        TimeZoneId = string.IsNullOrWhiteSpace(timeZoneId) ? DefaultTimeZone : timeZoneId;
        Zone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
    }

    public string TimeZoneId { get; }
    public TimeZoneInfo Zone { get; }

    public DateTimeOffset ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone);

    public DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(ToLocal(now).DateTime);

    /// <summary>
    /// The instant a clinic-local date and time happens. A time skipped by a daylight-saving jump moves forward
    /// to the first valid minute.
    /// </summary>
    public DateTimeOffset ToInstant(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        while (Zone.IsInvalidTime(local))
            local = local.AddMinutes(1);
        return new DateTimeOffset(local, Zone.GetUtcOffset(local)).ToUniversalTime();
    }

    /// <summary>The instant a clinic-local day starts.</summary>
    public DateTimeOffset StartOfDay(DateOnly date) => ToInstant(date, TimeOnly.MinValue);
}
