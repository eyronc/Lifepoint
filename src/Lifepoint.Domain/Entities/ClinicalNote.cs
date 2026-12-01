using Lifepoint.Domain.Common;

namespace Lifepoint.Domain.Entities;

/// <summary>SOAP note recorded by the doctor for one appointment.</summary>
public sealed class ClinicalNote : Entity, IAuditable
{
    private ClinicalNote() { }

    public ClinicalNote(Guid appointmentId, string subjective, string objective, string assessment, string plan)
    {
        AppointmentId = appointmentId;
        Update(subjective, objective, assessment, plan);
    }

    public Guid AppointmentId { get; private set; }
    public string Subjective { get; private set; } = "";
    public string Objective { get; private set; } = "";
    public string Assessment { get; private set; } = "";
    public string Plan { get; private set; } = "";

    public void Update(string subjective, string objective, string assessment, string plan)
    {
        Subjective = subjective.Trim();
        Objective = objective.Trim();
        Assessment = assessment.Trim();
        Plan = plan.Trim();
    }
}
