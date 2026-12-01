using FluentAssertions;
using Lifepoint.Web.Components.Pages;

namespace Lifepoint.UnitTests.Web;

public class SafeReturnUrlTests
{
    [Theory]
    [InlineData("/appointments", "/appointments")]
    [InlineData("/doctor/queue?day=mon", "/doctor/queue?day=mon")]
    [InlineData(null, "/dashboard")]
    [InlineData("", "/dashboard")]
    [InlineData("https://evil.example", "/dashboard")]
    [InlineData("//evil.example", "/dashboard")]
    [InlineData("/\\evil.example", "/dashboard")]
    [InlineData("javascript:alert(1)", "/dashboard")]
    [InlineData("/", "/")]
    public void Only_local_paths_are_allowed(string? input, string expected) =>
        Login.SafeReturnUrl(input).Should().Be(expected);
}
