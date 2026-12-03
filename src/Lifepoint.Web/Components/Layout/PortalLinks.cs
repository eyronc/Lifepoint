using System.Security.Claims;
using Lifepoint.Shared.Auth;

namespace Lifepoint.Web.Components.Layout;

public sealed record PortalLink(string Href, string Label, string Description);

/// <summary>
/// The one list of what each role can open. The top bar and the dashboard both read it, so a new screen only
/// needs adding here to appear in both places.
/// </summary>
public static class PortalLinks
{
    private static readonly (string Role, PortalLink Link)[] All =
    [
        (Roles.Admin, new("admin/doctors", "Doctors", "Add doctors, edit their details and deactivate them.")),
        (Roles.Admin, new("admin/specialties", "Specialties", "The specialties patients choose from when booking.")),
        (Roles.Admin, new("admin/staff", "Staff", "Front-desk accounts.")),
        (Roles.Patient, new("book", "Book a visit", "Choose a doctor and a time, at the clinic or by video.")),
        (Roles.Patient, new("appointments", "My appointments", "Upcoming and past visits.")),
        (Roles.Patient, new("profile", "My profile", "Your details and medical history.")),
        (Roles.Staff, new("frontdesk", "Front desk", "The live calendar: check-in, walk-ins, bookings.")),
        (Roles.Staff, new("frontdesk/patients", "Patient records", "Find, register and update patients.")),
        (Roles.Admin, new("frontdesk", "Front desk", "Stand in at the front desk.")),
        (Roles.Doctor, new("doctor", "My day", "Your visits today: who is waiting, notes and prescriptions.")),
        (Roles.Doctor, new("doctor/schedule", "My schedule", "Your weekly hours, leave and open slots.")),
    ];

    /// <summary>Links for every role the user holds, in list order, without duplicates.</summary>
    public static IReadOnlyList<PortalLink> For(ClaimsPrincipal user) =>
        All.Where(x => user.IsInRole(x.Role)).Select(x => x.Link).DistinctBy(l => l.Href).ToList();
}
