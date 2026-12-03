using System.Security.Claims;
using FluentAssertions;
using Lifepoint.Shared.Auth;
using Lifepoint.Web.Components.Layout;

namespace Lifepoint.UnitTests.Web;

public class PortalLinksTests
{
    private static ClaimsPrincipal User(params string[] roles) =>
        new(new ClaimsIdentity(roles.Select(r => new Claim(ClaimTypes.Role, r)), "test"));

    [Fact]
    public void Admin_sees_admin_tools() =>
        PortalLinks.For(User(Roles.Admin)).Select(l => l.Href)
            .Should().Contain(["admin/doctors", "admin/specialties", "admin/staff"]);

    [Theory]
    [InlineData(Roles.Patient)]
    [InlineData(Roles.Doctor)]
    [InlineData(Roles.Staff)]
    public void Other_roles_never_see_admin_tools(string role) =>
        PortalLinks.For(User(role)).Should().NotContain(l => l.Href.StartsWith("admin/"));

    [Fact]
    public void Staff_see_the_front_desk_and_patient_records() =>
        PortalLinks.For(User(Roles.Staff)).Select(l => l.Href).Should().Equal("frontdesk", "frontdesk/patients");

    [Fact]
    public void Patients_see_booking_appointments_and_profile() =>
        PortalLinks.For(User(Roles.Patient)).Select(l => l.Href).Should().Equal("book", "appointments", "profile");

    [Fact]
    public void Signed_out_user_sees_nothing() =>
        PortalLinks.For(new ClaimsPrincipal(new ClaimsIdentity())).Should().BeEmpty();

    [Fact]
    public void Links_are_never_duplicated_for_users_with_several_roles() =>
        PortalLinks.For(User(Roles.Admin, Roles.Staff, Roles.Doctor, Roles.Patient))
            .Select(l => l.Href).Should().OnlyHaveUniqueItems();
}
