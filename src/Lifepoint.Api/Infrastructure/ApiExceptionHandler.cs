using Lifepoint.Application.Common;
using Lifepoint.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Api.Infrastructure;

/// <summary>Maps validation and domain-rule failures to 400, other people's records to 403, missing records to 404 and taken slots to 409; everything else stays a 500.</summary>
internal sealed class ApiExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        ProblemDetails? problem = exception switch
        {
            ValidationFailedException v => new ValidationProblemDetails(v.Errors.ToDictionary(e => e.Key, e => e.Value)),
            DomainException d => new ProblemDetails { Title = "Request rejected", Detail = d.Message },
            NotFoundException n => new ProblemDetails { Title = "Not found", Detail = n.Message, Status = StatusCodes.Status404NotFound },
            SlotTakenException t => new ProblemDetails { Title = "Time not available", Detail = t.Message, Status = StatusCodes.Status409Conflict },
            ForbiddenException f => new ProblemDetails { Title = "Not allowed", Detail = f.Message, Status = StatusCodes.Status403Forbidden },
            _ => null,
        };
        if (problem is null) return false;

        problem.Status ??= StatusCodes.Status400BadRequest;
        context.Response.StatusCode = problem.Status.Value;
        return await problemDetails.TryWriteAsync(new() { HttpContext = context, ProblemDetails = problem, Exception = exception });
    }
}
