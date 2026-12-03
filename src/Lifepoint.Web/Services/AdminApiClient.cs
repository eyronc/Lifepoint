using Lifepoint.Shared.Admin;
using Lifepoint.Shared.Scheduling;
using Microsoft.AspNetCore.Components.Authorization;

namespace Lifepoint.Web.Services;

/// <summary>Typed client for the Admin endpoints of Lifepoint.Api.</summary>
public sealed class AdminApiClient(HttpClient http, AuthenticationStateProvider authState, ILogger<AdminApiClient> logger)
    : AuthorizedApiClient(http, authState, logger)
{

    public Task<ApiResult<IReadOnlyList<SpecialtyDto>>> ListSpecialtiesAsync(string? search, bool includeInactive, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<SpecialtyDto>>(HttpMethod.Get,
            $"api/admin/specialties?{Query(("search", search), ("includeInactive", includeInactive ? "true" : null))}", null, ct);

    public Task<ApiResult<SpecialtyDto>> CreateSpecialtyAsync(SaveSpecialtyRequest request, CancellationToken ct = default) =>
        SendAsync<SpecialtyDto>(HttpMethod.Post, "api/admin/specialties", request, ct);

    public Task<ApiResult<SpecialtyDto>> RenameSpecialtyAsync(Guid id, SaveSpecialtyRequest request, CancellationToken ct = default) =>
        SendAsync<SpecialtyDto>(HttpMethod.Put, $"api/admin/specialties/{id}", request, ct);

    public Task<ApiResult<SpecialtyDto>> SetSpecialtyActiveAsync(Guid id, bool active, CancellationToken ct = default) =>
        SendAsync<SpecialtyDto>(HttpMethod.Post, $"api/admin/specialties/{id}/{(active ? "reactivate" : "deactivate")}", null, ct);

    public Task<ApiResult<PagedResult<DoctorDto>>> ListDoctorsAsync(
        string? search, Guid? specialtyId, bool includeInactive, int page, int pageSize = AdminPaging.DefaultPageSize, CancellationToken ct = default) =>
        SendAsync<PagedResult<DoctorDto>>(HttpMethod.Get, "api/admin/doctors?" + Query(
            ("search", search),
            ("specialtyId", specialtyId?.ToString()),
            ("includeInactive", includeInactive ? "true" : null),
            ("page", page.ToString()),
            ("pageSize", pageSize.ToString())), null, ct);

    public Task<ApiResult<DoctorDto>> CreateDoctorAsync(CreateDoctorRequest request, CancellationToken ct = default) =>
        SendAsync<DoctorDto>(HttpMethod.Post, "api/admin/doctors", request, ct);

    public Task<ApiResult<DoctorDto>> UpdateDoctorAsync(Guid id, UpdateDoctorRequest request, CancellationToken ct = default) =>
        SendAsync<DoctorDto>(HttpMethod.Put, $"api/admin/doctors/{id}", request, ct);

    public Task<ApiResult<DoctorDto>> SetDoctorActiveAsync(Guid id, bool active, CancellationToken ct = default) =>
        SendAsync<DoctorDto>(HttpMethod.Post, $"api/admin/doctors/{id}/{(active ? "reactivate" : "deactivate")}", null, ct);

    public Task<ApiResult<PagedResult<StaffDto>>> ListStaffAsync(
        string? search, bool includeInactive, int page, int pageSize = AdminPaging.DefaultPageSize, CancellationToken ct = default) =>
        SendAsync<PagedResult<StaffDto>>(HttpMethod.Get, "api/admin/staff?" + Query(
            ("search", search),
            ("includeInactive", includeInactive ? "true" : null),
            ("page", page.ToString()),
            ("pageSize", pageSize.ToString())), null, ct);

    public Task<ApiResult<StaffDto>> CreateStaffAsync(CreateStaffRequest request, CancellationToken ct = default) =>
        SendAsync<StaffDto>(HttpMethod.Post, "api/admin/staff", request, ct);

    public Task<ApiResult<StaffDto>> UpdateStaffAsync(Guid id, UpdateStaffRequest request, CancellationToken ct = default) =>
        SendAsync<StaffDto>(HttpMethod.Put, $"api/admin/staff/{id}", request, ct);

    public Task<ApiResult<StaffDto>> SetStaffActiveAsync(Guid id, bool active, CancellationToken ct = default) =>
        SendAsync<StaffDto>(HttpMethod.Post, $"api/admin/staff/{id}/{(active ? "reactivate" : "deactivate")}", null, ct);

    public Task<ApiResult<DoctorScheduleDto>> GetDoctorScheduleAsync(Guid doctorId, CancellationToken ct = default) =>
        SendAsync<DoctorScheduleDto>(HttpMethod.Get, $"api/admin/doctors/{doctorId}/schedule", null, ct);

    public Task<ApiResult<DoctorScheduleDto>> SaveWeeklyHoursAsync(Guid doctorId, SaveWeeklyHoursRequest request, CancellationToken ct = default) =>
        SendAsync<DoctorScheduleDto>(HttpMethod.Put, $"api/admin/doctors/{doctorId}/schedule/weekly", request, ct);

    public Task<ApiResult<AddLeaveResult>> AddLeaveAsync(Guid doctorId, AddLeaveRequest request, CancellationToken ct = default) =>
        SendAsync<AddLeaveResult>(HttpMethod.Post, $"api/admin/doctors/{doctorId}/leave", request, ct);

    public Task<ApiResult<DoctorScheduleDto>> RemoveLeaveAsync(Guid doctorId, Guid leaveId, CancellationToken ct = default) =>
        SendAsync<DoctorScheduleDto>(HttpMethod.Delete, $"api/admin/doctors/{doctorId}/leave/{leaveId}", null, ct);
}
