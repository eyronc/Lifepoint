using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Lifepoint.Infrastructure.Persistence;

/// <summary>Encrypts a string column at rest with ASP.NET Core Data Protection.</summary>
internal sealed class ProtectedStringConverter(IDataProtector protector) : ValueConverter<string?, string?>(
    plain => plain == null ? null : protector.Protect(plain),
    cipher => cipher == null ? null : protector.Unprotect(cipher));
