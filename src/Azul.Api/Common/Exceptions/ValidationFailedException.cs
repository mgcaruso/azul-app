namespace Azul.Api.Common.Exceptions;

public class ValidationFailedException : AppException
{
    public Dictionary<string, string[]> Errors { get; }

    // The default code is the generic one; a feature can pass its own so the front knows the exact reason.
    public ValidationFailedException(Dictionary<string, string[]> errors, string code = "validation.failed")
        : base(code, "Hay datos inválidos.")
    {
        Errors = errors;
    }

    public static ValidationFailedException ForField(string field, string message, string code = "validation.failed")
        => new(new Dictionary<string, string[]> { [field] = [message] }, code);
}
