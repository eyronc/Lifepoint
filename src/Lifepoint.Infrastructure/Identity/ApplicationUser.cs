using Microsoft.AspNetCore.Identity;

namespace Lifepoint.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = "";
}
