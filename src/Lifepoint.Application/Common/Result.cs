namespace Lifepoint.Application.Common;

public sealed record Result<T>
{
    private Result(T? value, IReadOnlyList<string> errors) { Value = value; Errors = errors; }

    public T? Value { get; }
    public IReadOnlyList<string> Errors { get; }
    public bool Succeeded => Errors.Count == 0;

    public static Result<T> Success(T value) => new(value, []);
    public static Result<T> Failure(params string[] errors) => new(default, errors);
}
