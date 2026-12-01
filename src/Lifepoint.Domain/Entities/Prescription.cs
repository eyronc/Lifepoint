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
        var item = new PrescriptionItem(Id, drug, dosage, frequency, duration, instructions);
        _items.Add(item);
        return item;
    }
}

public sealed class PrescriptionItem : Entity
{
    private PrescriptionItem() { }

    internal PrescriptionItem(
        Guid prescriptionId, string drug, string dosage, string frequency, string duration, string? instructions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(drug);
        ArgumentException.ThrowIfNullOrWhiteSpace(dosage);
        PrescriptionId = prescriptionId;
        Drug = drug.Trim();
        Dosage = dosage.Trim();
        Frequency = frequency.Trim();
        Duration = duration.Trim();
        Instructions = instructions?.Trim();
    }

    public Guid PrescriptionId { get; private set; }
    public string Drug { get; private set; } = null!;
    public string Dosage { get; private set; } = null!;
    public string Frequency { get; private set; } = null!;
    public string Duration { get; private set; } = null!;
    public string? Instructions { get; private set; }
}
