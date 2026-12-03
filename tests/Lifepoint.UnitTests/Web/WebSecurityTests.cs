using FluentAssertions;
using Lifepoint.Web.Services;

namespace Lifepoint.UnitTests.Web;

public class WebSecurityTests
{
    [Theory]
    [InlineData("POST", "/login", true)]
    [InlineData("POST", "/Login/", true)]
    [InlineData("POST", "/register", true)]
    [InlineData("POST", "/forgot-password", true)]
    [InlineData("GET", "/login", false)]          // just viewing the page
    [InlineData("POST", "/account/logout", false)]
    [InlineData("POST", "/_blazor", false)]       // the interactive circuit
    public void Only_password_and_sign_up_posts_are_rate_limited(string method, string path, bool limited) =>
        WebSecurity.IsLimited(method, path).Should().Be(limited);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Csp_forbids_inline_and_foreign_scripts_and_framing(bool isDevelopment)
    {
        var directives = WebSecurity.ContentSecurityPolicy(isDevelopment).Split("; ").ToDictionary(d => d.Split(' ')[0], d => d);

        directives["script-src"].Should().Be("script-src 'self'");
        directives["object-src"].Should().Be("object-src 'none'");
        directives["frame-ancestors"].Should().Be("frame-ancestors 'none'");
        directives["form-action"].Should().Be("form-action 'self'");
        directives["connect-src"].Contains("localhost").Should().Be(isDevelopment, "the dev-only hot reload socket stays out of production");
    }

    [Fact]
    public void Only_this_site_may_use_the_camera_and_microphone() =>
        WebSecurity.PermissionsPolicy.Should().Contain("camera=(self)").And.Contain("microphone=(self)").And.Contain("geolocation=()");
}

public class ForwardClientIpHandlerTests
{
    private sealed class Capture : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK));
        }
    }

    private static async Task<HttpRequestMessage> SendAsync(Microsoft.AspNetCore.Http.HttpContext? context, string? spoofed = null)
    {
        var capture = new Capture();
        var accessor = new Microsoft.AspNetCore.Http.HttpContextAccessor { HttpContext = context };
        using var client = new HttpClient(new ForwardClientIpHandler(accessor) { InnerHandler = capture });
        var request = new HttpRequestMessage(HttpMethod.Post, "http://api/api/auth/login");
        if (spoofed is not null) request.Headers.TryAddWithoutValidation(ForwardClientIpHandler.HeaderName, spoofed);
        await client.SendAsync(request);
        return capture.Request!;
    }

    [Fact]
    public async Task Sends_the_browsers_ip_and_replaces_any_value_already_on_the_request()
    {
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("::ffff:203.0.113.7");

        var sent = await SendAsync(context, spoofed: "1.2.3.4");

        sent.Headers.GetValues(ForwardClientIpHandler.HeaderName).Should().Equal("203.0.113.7");
    }

    [Fact]
    public async Task Sends_nothing_without_a_browser_request() =>
        (await SendAsync(null, spoofed: "1.2.3.4")).Headers.Contains(ForwardClientIpHandler.HeaderName).Should().BeFalse();
}
