using Lifepoint.Application.Common;
using Lifepoint.Shared.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Api.Controllers;

[ApiController]
[Authorize(Roles = Roles.Admin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public abstract class AdminControllerBase : ControllerBase
{
    /// <summary>Business-rule failures (duplicate name, inactive specialty...) come back as a 400 validation problem.</summary>
    protected IActionResult Rejected<T>(Result<T> result) =>
        ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { [""] = [.. result.Errors] }));
}
