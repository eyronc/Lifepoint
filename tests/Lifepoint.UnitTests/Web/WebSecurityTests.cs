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
