using Lifepoint.Domain.Common;

namespace Lifepoint.Domain.Entities;

public sealed class DoctorProfile : Entity
{
    private readonly List<WeeklyScheduleRule> _schedule = [];
    private readonly List<LeaveBlock> _leave = [];

    private DoctorProfile() { }

    public DoctorProfile(Guid userId, string fullName, Guid specialtyId, string licenseNumber)
    {
        UserId = userId;
        UpdateDetails(fullName, specialtyId, licenseNumber);
    }

    public Guid UserId { get; private set; }
    public string FullName { get; private set; } = null!;
    public Guid SpecialtyId { get; private set; }
    public Specialty? Specialty { get; private set; }
    public string LicenseNumber { get; private set; } = null!;

    /// <summary>Inactive doctors keep their history but can't sign in or take new bookings.</summary>
    public bool IsActive { get; private set; } = true;

    public void UpdateDetails(string fullName, Guid specialtyId, string licenseNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(licenseNumber);
        if (specialtyId == Guid.Empty)
            throw new DomainException("A doctor needs a specialty.");
        FullName = fullName.Trim();
        SpecialtyId = specialtyId;
        LicenseNumber = licenseNumber.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;

    public IReadOnlyCollection<WeeklyScheduleRule> Schedule => _schedule.AsReadOnly();
    public IReadOnlyCollection<LeaveBlock> Leave => _leave.AsReadOnly();

    public WeeklyScheduleRule AddWeeklyRule(DayOfWeek day, TimeOnly start, TimeOnly end, int slotMinutes)
    {
        var rule = new WeeklyScheduleRule(Id, day, start, end, slotMinutes);
        if (_schedule.Any(r => r.Day == day && r.Start < end && start < r.End))
            throw new DomainException($"The schedule already has hours overlapping {day} {start}-{end}.");
        _schedule.Add(rule);
        return rule;
    }

    /// <summary>Replaces every weekly rule at once, so the saved schedule is always one consistent set.</summary>
    public void ReplaceWeeklySchedule(IEnumerable<(DayOfWeek Day, TimeOnly Start, TimeOnly End, int SlotMinutes)> hours)
    {
        var previous = _schedule.ToList();
        _schedule.Clear();
        try
        {
            foreach (var h in hours)
                AddWeeklyRule(h.Day, h.Start, h.End, h.SlotMinutes);
        }
        catch
        {
            _schedule.Clear();
            _schedule.AddRange(previous);
            throw;
        }
    }

    public LeaveBlock AddLeave(DateTimeOffset startsAt, DateTimeOffset endsAt, string? reason)
    {
        var block = new LeaveBlock(Id, startsAt, endsAt, reason);
        _leave.Add(block);
        return block;
    }

    public void RemoveLeave(Guid leaveId)
    {
        var block = _leave.FirstOrDefault(l => l.Id == leaveId)
            ?? throw new DomainException("That leave period doesn't exist.");
        _leave.Remove(block);
    }
}
