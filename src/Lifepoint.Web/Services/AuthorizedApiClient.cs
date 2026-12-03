using Lifepoint.Shared;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Web.Services;

/// <summary>
/// Base for clients of the signed-in parts of Lifepoint.Api. Sends the user's API token (kept in the
/// "access_token" cookie claim at login) and turns every failure into a user-facing message.
/// </summary>
public abstract class AuthorizedApiClient(HttpClient http, AuthenticationStateProvider authState, ILogger logger)
{
    public const string SessionExpired = "Your session has expired. Sign out and sign in again.";
    public const string Forbidden = "Your account isn't allowed to do that.";
    public const string NotFound = "That record no longer exists. Refresh the page.";

    protected async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (body is not null) request.Content = JsonContent.Create(body, body.GetType(), options: LifepointJson.Options);

            var token = (await authState.GetAuthenticationStateAsync()).User.FindFirst("access_token")?.Value;
            if (string.IsNullOrEmpty(token)) return new(default, SessionExpired);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
                return new(await response.Content.ReadFromJsonAsync<T>(LifepointJson.Options, ct), null);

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

    protected static string Query(params (string Key, string? Value)[] pairs) =>
        string.Join('&', pairs
            .Where(p => !string.IsNullOrWhiteSpace(p.Value))
            .Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!.Trim())}"));

    /// <summary>
    /// Downloads a file (e.g. a PDF). Pass <paramref name="token"/> when calling outside a Blazor circuit (a plain
    /// HTTP endpoint); otherwise the signed-in user's token is used. Value is null on failure.
    /// </summary>
    protected async Task<ApiResult<ApiFile>> DownloadAsync(string path, string? token, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            token ??= (await authState.GetAuthenticationStateAsync()).User.FindFirst("access_token")?.Value;
            if (string.IsNullOrEmpty(token)) return new(default, SessionExpired);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                return new(default, response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => SessionExpired,
                    HttpStatusCode.Forbidden => Forbidden,
                    HttpStatusCode.NotFound => NotFound,
                    _ => await ReadErrorAsync(response, ct),
                });

            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            var name = response.Content.Headers.ContentDisposition?.FileNameStar
                ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                ?? "download";
            return new(new ApiFile(bytes, response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream", name), null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Download of {Path} from the API failed", path);
            return new(default, LifepointApiClient.Unreachable);
        }
    }
}

public sealed record ApiFile(byte[] Content, string ContentType, string FileName);
