using System.Net;
using System.Text;
using FluentAssertions;
using Lifepoint.Shared.Auth;
using Lifepoint.Web.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Lifepoint.UnitTests.Web;

public class RegisterClientTests
{
    private static readonly RegisterPatientRequest Request = new()
    {
        FullName = "Test Patient",
        Username = "patient1",
        Email = "p1@example.com",
        DateOfBirth = new DateOnly(1990, 1, 1),
        Password = "Str0ngPassword",
        ConfirmPassword = "Str0ngPassword",
    };

    [Fact]
    public async Task Created_response_succeeds()
    {
        var (client, handler) = Create(_ => new HttpResponseMessage(HttpStatusCode.Created)
        {
            Content = Json("""{"userId":"6f1c0a52-0000-0000-0000-000000000001"}"""),
        });

        var result = await client.RegisterAsync(Request);

        result.Succeeded.Should().BeTrue();
        handler.LastRequest!.RequestUri!.AbsolutePath.Should().Be("/api/auth/register");
        handler.LastRequest.Method.Should().Be(HttpMethod.Post);
    }

    [Fact]
    public async Task Validation_problem_returns_every_message_once()
    {
        var (client, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = Json("""
                {"title":"One or more validation errors occurred.","status":400,
                 "errors":{"":["Username 'patient1' is already taken."],"Email":["Email is already registered.","Email is already registered."]}}
                """),
        });

        var result = await client.RegisterAsync(Request);

        result.Succeeded.Should().BeFalse();
        result.Error!.Split('\n').Should().BeEquivalentTo("Username 'patient1' is already taken.", "Email is already registered.");
    }

    [Fact]
    public async Task Problem_without_field_errors_falls_back_to_detail()
    {
        var (client, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = Json("""{"title":"Request rejected","detail":"Registration is closed.","status":400}"""),
        });

        var result = await client.RegisterAsync(Request);

        result.Error.Should().Be("Registration is closed.");
    }

    [Fact]
    public async Task Unreadable_error_body_gets_a_generic_message()
    {
        var (client, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("<html>oops</html>", Encoding.UTF8, "text/html"),
        });

        var result = await client.RegisterAsync(Request);

        result.Error.Should().Be("We couldn't create your account. Please try again.");
    }

    [Fact]
    public async Task Unreachable_api_gets_the_unreachable_message()
    {
        var (client, _) = Create(_ => throw new HttpRequestException("connection refused"));

        var result = await client.RegisterAsync(Request);

        result.Error.Should().Be(LifepointApiClient.Unreachable);
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/problem+json");

    private static (LifepointApiClient Client, StubHandler Handler) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHandler(respond);
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") };
        return (new LifepointApiClient(http, NullLogger<LifepointApiClient>.Instance), handler);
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
