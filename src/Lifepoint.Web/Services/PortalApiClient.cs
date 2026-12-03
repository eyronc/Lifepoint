using Lifepoint.Shared.Admin;
using Lifepoint.Shared.Booking;
using Lifepoint.Shared.Clinical;
using Lifepoint.Shared.FrontDesk;
using Lifepoint.Shared.Scheduling;
using Microsoft.AspNetCore.Components.Authorization;

namespace Lifepoint.Web.Services;

/// <summary>Typed client for the Patient, Doctor and Staff portals of Lifepoint.Api.</summary>
public sealed class PortalApiClient(HttpClient http, AuthenticationStateProvider authState, ILogger<PortalApiClient> logger)
    : AuthorizedApiClient(http, authState, logger)
{
    public Task<ApiResult<DoctorScheduleDto>> GetMyScheduleAsync(CancellationToken ct = default) =>
        SendAsync<DoctorScheduleDto>(HttpMethod.Get, "api/doctor/schedule", null, ct);

    public Task<ApiResult<AvailabilityDto>> GetAvailabilityAsync(Guid doctorId, DateOnly? from, int days, CancellationToken ct = default) =>
        SendAsync<AvailabilityDto>(HttpMethod.Get,
            $"api/doctors/{doctorId}/availability?" + Query(("from", from?.ToString("yyyy-MM-dd")), ("days", days.ToString())), null, ct);

    public Task<ApiResult<IReadOnlyList<SpecialtyOption>>> ListBookableSpecialtiesAsync(CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<SpecialtyOption>>(HttpMethod.Get, "api/catalog/specialties", null, ct);

    public Task<ApiResult<IReadOnlyList<DoctorOption>>> ListBookableDoctorsAsync(Guid? specialtyId, string? search, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<DoctorOption>>(HttpMethod.Get,
            "api/catalog/doctors?" + Query(("specialtyId", specialtyId?.ToString()), ("search", search)), null, ct);

    public Task<ApiResult<PatientProfileDto>> GetMyProfileAsync(CancellationToken ct = default) =>
        SendAsync<PatientProfileDto>(HttpMethod.Get, "api/patient/profile", null, ct);

    public Task<ApiResult<PatientProfileDto>> UpdateMyProfileAsync(UpdatePatientProfileRequest request, CancellationToken ct = default) =>
        SendAsync<PatientProfileDto>(HttpMethod.Put, "api/patient/profile", request, ct);

    public Task<ApiResult<IReadOnlyList<AppointmentDto>>> ListMyAppointmentsAsync(AppointmentScope scope, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<AppointmentDto>>(HttpMethod.Get, $"api/patient/appointments?scope={scope}", null, ct);

    public Task<ApiResult<AppointmentDto>> GetMyAppointmentAsync(Guid id, CancellationToken ct = default) =>
        SendAsync<AppointmentDto>(HttpMethod.Get, $"api/patient/appointments/{id}", null, ct);

    public Task<ApiResult<AppointmentDto>> BookAsync(BookAppointmentRequest request, CancellationToken ct = default) =>
        SendAsync<AppointmentDto>(HttpMethod.Post, "api/patient/appointments", request, ct);

    public Task<ApiResult<AppointmentDto>> CancelMyAppointmentAsync(Guid id, CancellationToken ct = default) =>
        SendAsync<AppointmentDto>(HttpMethod.Post, $"api/patient/appointments/{id}/cancel", null, ct);

    public Task<ApiResult<AppointmentDto>> JoinWaitingRoomAsync(Guid id, CancellationToken ct = default) =>
        SendAsync<AppointmentDto>(HttpMethod.Post, $"api/patient/appointments/{id}/ready", null, ct);

    public Task<ApiResult<DayCalendarDto>> GetDayCalendarAsync(DateOnly? date, CancellationToken ct = default) =>
        SendAsync<DayCalendarDto>(HttpMethod.Get, "api/frontdesk/calendar?" + Query(("date", date?.ToString("yyyy-MM-dd"))), null, ct);

    public Task<ApiResult<PagedResult<PatientSummaryDto>>> SearchPatientsAsync(string? search, int page, CancellationToken ct = default) =>
        SendAsync<PagedResult<PatientSummaryDto>>(HttpMethod.Get,
            "api/frontdesk/patients?" + Query(("search", search), ("page", page.ToString())), null, ct);

    public Task<ApiResult<PatientRecordDto>> GetPatientRecordAsync(Guid id, CancellationToken ct = default) =>
        SendAsync<PatientRecordDto>(HttpMethod.Get, $"api/frontdesk/patients/{id}", null, ct);

    public Task<ApiResult<PatientSummaryDto>> RegisterWalkInAsync(SavePatientRequest request, CancellationToken ct = default) =>
        SendAsync<PatientSummaryDto>(HttpMethod.Post, "api/frontdesk/patients", request, ct);

    public Task<ApiResult<PatientRecordDto>> UpdatePatientAsync(Guid id, SavePatientRequest request, CancellationToken ct = default) =>
        SendAsync<PatientRecordDto>(HttpMethod.Put, $"api/frontdesk/patients/{id}", request, ct);

    public Task<ApiResult<AppointmentDto>> DeskBookAsync(DeskBookingRequest request, CancellationToken ct = default) =>
        SendAsync<AppointmentDto>(HttpMethod.Post, "api/frontdesk/appointments", request, ct);

    public Task<ApiResult<AppointmentDto>> UrgentWalkInAsync(UrgentWalkInRequest request, CancellationToken ct = default) =>
        SendAsync<AppointmentDto>(HttpMethod.Post, "api/frontdesk/appointments/urgent", request, ct);

    /// <summary><paramref name="action"/> is "check-in", "cancel" or "no-show".</summary>
    public Task<ApiResult<AppointmentDto>> DeskActionAsync(Guid appointmentId, string action, CancellationToken ct = default) =>
        SendAsync<AppointmentDto>(HttpMethod.Post, $"api/frontdesk/appointments/{appointmentId}/{action}", null, ct);

    public Task<ApiResult<IReadOnlyList<AppointmentDto>>> GetMyDayAsync(DateOnly? date, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<AppointmentDto>>(HttpMethod.Get, "api/doctor/day?" + Query(("date", date?.ToString("yyyy-MM-dd"))), null, ct);

    public Task<ApiResult<ConsultationDto>> GetConsultationAsync(Guid appointmentId, CancellationToken ct = default) =>
        SendAsync<ConsultationDto>(HttpMethod.Get, $"api/doctor/appointments/{appointmentId}", null, ct);

    public Task<ApiResult<ConsultationDto>> StartVisitAsync(Guid appointmentId, CancellationToken ct = default) =>
        SendAsync<ConsultationDto>(HttpMethod.Post, $"api/doctor/appointments/{appointmentId}/start", null, ct);

    public Task<ApiResult<ConsultationDto>> SaveNoteAsync(Guid appointmentId, SaveSoapNoteRequest request, CancellationToken ct = default) =>
        SendAsync<ConsultationDto>(HttpMethod.Put, $"api/doctor/appointments/{appointmentId}/note", request, ct);

    public Task<ApiResult<ConsultationDto>> SavePrescriptionAsync(Guid appointmentId, SavePrescriptionRequest request, CancellationToken ct = default) =>
        SendAsync<ConsultationDto>(HttpMethod.Put, $"api/doctor/appointments/{appointmentId}/prescription", request, ct);

    public Task<ApiResult<ConsultationDto>> CompleteVisitAsync(Guid appointmentId, CancellationToken ct = default) =>
        SendAsync<ConsultationDto>(HttpMethod.Post, $"api/doctor/appointments/{appointmentId}/complete", null, ct);

    public Task<ApiResult<VisitSummaryDto>> GetMyVisitSummaryAsync(Guid appointmentId, CancellationToken ct = default) =>
        SendAsync<VisitSummaryDto>(HttpMethod.Get, $"api/patient/appointments/{appointmentId}/summary", null, ct);

    /// <summary>The official prescription PDF, through the patient or the doctor route of the API.</summary>
    public Task<ApiResult<ApiFile>> DownloadPrescriptionAsync(Guid appointmentId, bool asDoctor, string token, CancellationToken ct = default) =>
        DownloadAsync($"api/{(asDoctor ? "doctor" : "patient")}/appointments/{appointmentId}/prescription.pdf", token, ct);
}
