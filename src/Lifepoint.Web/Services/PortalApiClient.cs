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
}
