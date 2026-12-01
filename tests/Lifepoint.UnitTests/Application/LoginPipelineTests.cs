using FluentAssertions;
using Lifepoint.Application;
using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Auth;
using Lifepoint.Application.Common;
using Lifepoint.Shared.Auth;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Lifepoint.UnitTests.Application;

public class LoginPipelineTests
{
    private readonly IIdentityService _identity = Substitute.For<IIdentityService>();
    private readonly ISender _sender;

    public LoginPipelineTests()
    {
        var services = new ServiceCollection().AddApplication();
        services.AddSingleton(_identity);
        _sender = services.BuildServiceProvider().GetRequiredService<ISender>();
    }

    [Fact]
    public async Task Invalid_request_is_rejected_before_reaching_identity()
    {
        var act = () => _sender.Send(new LoginCommand(new LoginRequest()));

        (await act.Should().ThrowAsync<ValidationFailedException>())
            .Which.Errors.Keys.Should().BeEquivalentTo(["Username", "Password"]);
        await _identity.DidNotReceiveWithAnyArgs().LoginAsync(default!, default!, default);
    }

    [Fact]
    public async Task Valid_request_is_forwarded_with_trimmed_username()
    {
        var expected = Result<LoginResponse>.Failure("Invalid username or password.");
        _identity.LoginAsync("jdoe", "secret", Arg.Any<CancellationToken>()).Returns(expected);

        var result = await _sender.Send(new LoginCommand(new LoginRequest { Username = "  jdoe ", Password = "secret" }));

        result.Should().BeSameAs(expected);
    }
}
