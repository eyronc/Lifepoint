using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Lifepoint.Shared.Admin;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Web.Services;

/// <summary>
/// Typed client for the Admin endpoints of Lifepoint.Api. Sends the signed-in user's API token (kept in the
/// "access_token" cookie claim at login) and turns every failure into a user-facing message.
/// </summary>
public sealed class AdminApiClient(HttpClient http, AuthenticationStateProvider authState, ILogger<AdminApiClient> logger)
{
    public const string SessionExpired = "Your session has expired. Sign out and sign in again.";
    public const string Forbidden = "Your account doesn't have admin access.";
    public const string NotFound = "That record no longer exists. Refresh the list.";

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

    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (body is not null) request.Content = JsonContent.Create(body, body.GetType());

            var token = (await authState.GetAuthenticationStateAsync()).User.FindFirst("access_token")?.Value;
            if (string.IsNullOrEmpty(token)) return new(default, SessionExpired);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
                return new(await response.Content.ReadFromJsonAsync<T>(ct), null);

            return new(default, response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => SessionExpired,
                HttpStatusCode.Forbidden => Forbidden,
                HttpStatusCode.NotFound => NotFound,
                _ => await ReadErrorAsync(response, ct),
            });
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "{Method} {Path} to the API failed", method, path);
            return new(default, LifepointApiClient.Unreachable);
        }
    }

    /// <summary>Every distinct validation message, one per line; else the problem's detail or title.</summary>
    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        ValidationProblemDetails? problem;
        try { problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(ct); }
        catch { problem = null; }

        var messages = problem?.Errors.SelectMany(e => e.Value).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct().ToArray() ?? [];
        return messages.Length > 0
            ? string.Join("\n", messages)
            : problem?.Detail ?? problem?.Title ?? "Something went wrong. Please try again.";
    }

    private static string Query(params (string Key, string? Value)[] pairs) =>
        string.Join('&', pairs
            .Where(p => !string.IsNullOrWhiteSpace(p.Value))
            .Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!.Trim())}"));
}
