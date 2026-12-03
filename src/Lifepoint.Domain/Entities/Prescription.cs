using Lifepoint.Domain.Common;

namespace Lifepoint.Domain.Entities;

public sealed class Prescription : Entity, IAuditable
{
    private readonly List<PrescriptionItem> _items = [];

    private Prescription() { }

    public Prescription(Guid appointmentId, DateTimeOffset issuedAt)
    {
        AppointmentId = appointmentId;
        IssuedAt = issuedAt;
    }

    public Guid AppointmentId { get; private set; }
    public DateTimeOffset IssuedAt { get; private set; }
    public IReadOnlyCollection<PrescriptionItem> Items => _items.AsReadOnly();

    public PrescriptionItem AddItem(string drug, string dosage, string frequency, string duration, string? instructions)
    {
        var item = new PrescriptionItem(Id, _items.Count + 1, drug, dosage, frequency, duration, instructions);
        _items.Add(item);
        return item;
    }

    /// <summary>Replaces every item at once; on a bad item the old list is kept.</summary>
    public void ReplaceItems(IEnumerable<(string Drug, string Dosage, string Frequency, string Duration, string? Instructions)> items)
    {
        var replacement = items.Select((i, index) => new PrescriptionItem(Id, index + 1, i.Drug, i.Dosage, i.Frequency, i.Duration, i.Instructions)).ToList();
        _items.Clear();
        _items.AddRange(replacement);
    }

    /// <summary>The prescription's official date: when the visit was completed.</summary>
    public void Issue(DateTimeOffset at) => IssuedAt = at;
}

public sealed class PrescriptionItem : Entity
{
    private PrescriptionItem() { }

    internal PrescriptionItem(
        Guid prescriptionId, int line, string drug, string dosage, string frequency, string duration, string? instructions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(drug);
        ArgumentException.ThrowIfNullOrWhiteSpace(dosage);
        PrescriptionId = prescriptionId;
        Line = line;
        Drug = drug.Trim();
        Dosage = dosage.Trim();
        Frequency = frequency.Trim();
        Duration = duration.Trim();
        Instructions = instructions?.Trim();
    }

    public Guid PrescriptionId { get; private set; }

    /// <summary>1-based position, so medicines print in the order the doctor entered them.</summary>
    public int Line { get; private set; }

    public string Drug { get; private set; } = null!;
    public string Dosage { get; private set; } = null!;
    public string Frequency { get; private set; } = null!;
    public string Duration { get; private set; } = null!;
    public string? Instructions { get; private set; }
}
