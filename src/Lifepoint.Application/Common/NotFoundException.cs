namespace Lifepoint.Application.Common;

/// <summary>The requested record doesn't exist. The API maps this to 404.</summary>
public sealed class NotFoundException(string entity, Guid id) : Exception($"{entity} '{id}' was not found.");
