using FluentAssertions;
using Lifepoint.Application;
using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Admin;
using Lifepoint.Application.Common;
using Lifepoint.Shared.Admin;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Lifepoint.UnitTests.Application;

public class AdminPipelineTests
{
    private readonly IIdentityService _identity = Substitute.For<IIdentityService>();
    private readonly IApplicationDbContext _db = Substitute.For<IApplicationDbContext>();
    private readonly ISender _sender;

    public AdminPipelineTests()
    {
        var services = new ServiceCollection().AddApplication();
        services.AddSingleton(_identity);
        services.AddSingleton(_db);
        _sender = services.BuildServiceProvider().GetRequiredService<ISender>();
    }

    [Fact]
    public async Task Invalid_doctor_is_rejected_before_any_account_is_created()
    {
        var act = () => _sender.Send(new CreateDoctorCommand(new CreateDoctorRequest()));

        (await act.Should().ThrowAsync<ValidationFailedException>())
            .Which.Errors.Keys.Should().Contain(["FullName", "Username", "SpecialtyId", "Password"]);
        await _identity.DidNotReceiveWithAnyArgs().CreateDoctorAsync(default!, default);
    }

    [Fact]
    public async Task Invalid_doctor_update_is_rejected_by_the_pipeline()
    {
        var act = () => _sender.Send(new UpdateDoctorCommand(Guid.NewGuid(), new UpdateDoctorRequest()));

        await act.Should().ThrowAsync<ValidationFailedException>();
        await _identity.DidNotReceiveWithAnyArgs().UpdateAccountAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task Blank_specialty_name_is_rejected_by_the_pipeline()
    {
        var act = () => _sender.Send(new CreateSpecialtyCommand(new SaveSpecialtyRequest { Name = " " }));

        (await act.Should().ThrowAsync<ValidationFailedException>()).Which.Errors.Keys.Should().Equal("Name");
    }
}
