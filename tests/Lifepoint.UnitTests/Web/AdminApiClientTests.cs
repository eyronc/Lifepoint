using System.Net;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using Lifepoint.Shared.Admin;
using Lifepoint.Web.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Logging.Abstractions;

namespace Lifepoint.UnitTests.Web;

public class AdminApiClientTests
{
    [Fact]
    public async Task Sends_the_signed_in_users_api_token()
    {
        var (client, handler) = Create(_ => Ok("[]"));

        await client.ListSpecialtiesAsync(null, includeInactive: false);

        handler.LastRequest!.Headers.Authorization!.Scheme.Should().Be("Bearer");
        handler.LastRequest.Headers.Authorization.Parameter.Should().Be("token-123");
    }

    [Fact]
    public async Task Without_a_token_nothing_is_sent()
    {
        var (client, handler) = Create(_ => Ok("[]"), token: null);

        var result = await client.ListSpecialtiesAsync(null, false);

        result.Error.Should().Be(AdminApiClient.SessionExpired);
        handler.LastRequest.Should().BeNull();
    }

    [Fact]
    public async Task Doctor_list_query_carries_every_filter_and_escapes_search()
    {
        var specialty = Guid.NewGuid();
        var (client, handler) = Create(_ => Ok("""{"items":[],"total":0,"page":2,"pageSize":10}"""));

        var result = await client.ListDoctorsAsync(" dr & co ", specialty, includeInactive: true, page: 2);

        result.Succeeded.Should().BeTrue();
        result.Value!.Page.Should().Be(2);
        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be(
            $"/api/admin/doctors?search=dr%20%26%20co&specialtyId={specialty}&includeInactive=true&page=2&pageSize=10");
    }

    [Fact]
    public async Task Empty_filters_are_left_out_of_the_query()
    {
        var (client, handler) = Create(_ => Ok("[]"));

        await client.ListSpecialtiesAsync("  ", includeInactive: false);

        handler.LastRequest!.RequestUri!.PathAndQuery.Should().Be("/api/admin/specialties?");
    }

    [Theory]
    [InlineData(true, "/api/admin/doctors/{0}/reactivate")]
    [InlineData(false, "/api/admin/doctors/{0}/deactivate")]
    public async Task Activation_posts_to_the_matching_endpoint(bool active, string path)
    {
        var id = Guid.NewGuid();
        var (client, handler) = Create(_ => Ok(
            $$"""{"id":"{{id}}","fullName":"Dr. A","username":"a","email":"a@x.com","specialtyId":"{{Guid.NewGuid()}}","specialtyName":"C","licenseNumber":"L","isActive":{{(active ? "true" : "false")}}}"""));

        var result = await client.SetDoctorActiveAsync(id, active);

        result.Value!.IsActive.Should().Be(active);
        handler.LastRequest!.Method.Should().Be(HttpMethod.Post);
        handler.LastRequest.RequestUri!.AbsolutePath.Should().Be(string.Format(path, id));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, AdminApiClient.SessionExpired)]
    [InlineData(HttpStatusCode.Forbidden, AdminApiClient.Forbidden)]
    [InlineData(HttpStatusCode.NotFound, AdminApiClient.NotFound)]
    public async Task Status_codes_map_to_friendly_messages(HttpStatusCode status, string expected)
    {
        var (client, _) = Create(_ => new HttpResponseMessage(status));

        var result = await client.RenameSpecialtyAsync(Guid.NewGuid(), new SaveSpecialtyRequest { Name = "X" });

        result.Error.Should().Be(expected);
    }

    [Fact]
    public async Task Validation_problem_lists_each_message_once()
    {
        var (client, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = Json("""{"status":400,"errors":{"":["Another doctor already has license number 'L1'.","Another doctor already has license number 'L1'."],"Email":["Email 'a@x.com' is already taken."]}}"""),
        });

        var result = await client.CreateDoctorAsync(new CreateDoctorRequest());

        result.Error!.Split('\n').Should().Equal("Another doctor already has license number 'L1'.", "Email 'a@x.com' is already taken.");
    }

    [Fact]
    public async Task Unreachable_api_gets_the_unreachable_message()
    {
        var (client, _) = Create(_ => throw new HttpRequestException("connection refused"));

        var result = await client.CreateSpecialtyAsync(new SaveSpecialtyRequest { Name = "X" });

        result.Error.Should().Be(LifepointApiClient.Unreachable);
    }

    private static HttpResponseMessage Ok(string json) => new(HttpStatusCode.OK) { Content = Json(json) };

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static (AdminApiClient Client, StubHandler Handler) Create(
        Func<HttpRequestMessage, HttpResponseMessage> respond, string? token = "token-123")
    {
        var handler = new StubHandler(respond);
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") };
        return (new AdminApiClient(http, new FixedAuthState(token), NullLogger<AdminApiClient>.Instance), handler);
    }

    private sealed class FixedAuthState(string? token) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
        {
            var claims = token is null ? [] : new[] { new Claim("access_token", token) };
            return Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))));
        }
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(respond(request));
        }
    }
}
