using System.Net;
using System.Net.Http.Json;
using Lifepoint.Shared.Auth;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Web.Services;

public sealed record ApiResult<T>(T? Value, string? Error)
{
    public bool Succeeded => Error is null;
}

/// <summary>Typed client for Lifepoint.Api. Turns transport and HTTP failures into user-facing messages.</summary>
public sealed class LifepointApiClient(HttpClient http, ILogger<LifepointApiClient> logger)
{
    public const string Unreachable = "We can't reach the Lifepoint server right now. Please try again shortly.";

    public async Task<ApiResult<LoginResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.PostAsJsonAsync("api/auth/login", request, ct);
            if (response.IsSuccessStatusCode)
                return new(await response.Content.ReadFromJsonAsync<LoginResponse>(ct), null);

            var problem = await TryReadProblem(response, ct);
            return new(default, response.StatusCode == HttpStatusCode.Unauthorized
                ? problem?.Detail ?? "Invalid username or password."
                : problem?.Detail ?? problem?.Title ?? "Sign-in failed. Please try again.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Login request to the API failed");
            return new(default, Unreachable);
        }
    }

    /// <summary>Creates a patient account. On failure, Error holds every message the API returned, one per line.</summary>
    public async Task<ApiResult<bool>> RegisterAsync(RegisterPatientRequest request, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.PostAsJsonAsync("api/auth/register", request, ct);
            if (response.IsSuccessStatusCode)
                return new(true, null);

            var problem = await TryReadValidationProblem(response, ct);
            var messages = problem?.Errors.SelectMany(e => e.Value).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct().ToArray() ?? [];
            return new(false, messages.Length > 0
                ? string.Join("\n", messages)
                : problem?.Detail ?? problem?.Title ?? "We couldn't create your account. Please try again.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Register request to the API failed");
            return new(false, Unreachable);
        }
    }

    private static async Task<ValidationProblemDetails?> TryReadValidationProblem(HttpResponseMessage response, CancellationToken ct)
    {
        try { return await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(ct); }
        catch { return null; }
    }

    private static async Task<ProblemDetails?> TryReadProblem(HttpResponseMessage response, CancellationToken ct)
    {
        try { return await response.Content.ReadFromJsonAsync<ProblemDetails>(ct); }
        catch { return null; }
    }
}
