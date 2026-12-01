using Lifepoint.Application.Common;
using Lifepoint.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Api.Infrastructure;

/// <summary>Maps validation and domain-rule failures to 400 responses; everything else stays a 500.</summary>
internal sealed class ApiExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        ProblemDetails? problem = exception switch
        {
            ValidationFailedException v => new ValidationProblemDetails(v.Errors.ToDictionary(e => e.Key, e => e.Value)),
            DomainException d => new ProblemDetails { Title = "Request rejected", Detail = d.Message },
            _ => null,
        };
        if (problem is null) return false;

        problem.Status = StatusCodes.Status400BadRequest;
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return await problemDetails.TryWriteAsync(new() { HttpContext = context, ProblemDetails = problem, Exception = exception });
    }
}
