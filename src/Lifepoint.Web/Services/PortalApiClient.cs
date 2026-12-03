using Lifepoint.Shared.Booking;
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
}
