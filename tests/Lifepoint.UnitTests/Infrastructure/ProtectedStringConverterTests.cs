using FluentAssertions;
using Lifepoint.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;

namespace Lifepoint.UnitTests.Infrastructure;

public class ProtectedStringConverterTests
{
    private readonly ProtectedStringConverter _converter =
        new(new EphemeralDataProtectionProvider().CreateProtector(LifepointDbContext.PhiProtectionPurpose));

    [Fact]
    public void Stores_ciphertext_and_round_trips()
    {
        const string history = "Type 2 diabetes; penicillin allergy";

        var stored = (string)_converter.ConvertToProvider(history)!;
        stored.Should().NotContain("diabetes");
        _converter.ConvertFromProvider(stored).Should().Be(history);
    }

    [Fact]
    public void Null_stays_null()
    {
        _converter.ConvertToProvider(null).Should().BeNull();
        _converter.ConvertFromProvider(null).Should().BeNull();
    }
}
