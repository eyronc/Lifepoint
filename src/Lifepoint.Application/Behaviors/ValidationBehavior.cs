using FluentValidation;
using Lifepoint.Application.Common;
using MediatR;

namespace Lifepoint.Application.Behaviors;

/// <summary>
/// Validates the DTO carried by a command (its first property that has a registered validator)
/// so API callers get the same rules the Blazor forms enforce.
/// </summary>
internal sealed class ValidationBehavior<TRequest, TResponse>(IServiceProvider services)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        foreach (var property in typeof(TRequest).GetProperties())
        {
            var value = property.GetValue(request);
            if (value is null) continue;

            var validatorType = typeof(IValidator<>).MakeGenericType(property.PropertyType);
            if (services.GetService(validatorType) is not IValidator validator) continue;

            var result = await validator.ValidateAsync(new ValidationContext<object>(value), ct);
            if (!result.IsValid)
            {
                throw new ValidationFailedException(result.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
            }
        }

        return await next(ct);
    }
}
