namespace Lifepoint.Application.Common;

/// <summary>The signed-in user may not act on this record (e.g. another patient's visit). The API maps this to 403.</summary>
public sealed class ForbiddenException(string message) : Exception(message);
