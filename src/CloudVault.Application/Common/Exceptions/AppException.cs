namespace CloudVault.Application.Common.Exceptions;

public abstract class AppException : Exception
{
    public string Code { get; }
    public int StatusCode { get; }

    protected AppException(string code, string message, int statusCode)
        : base(message)
    {
        Code = code;
        StatusCode = statusCode;
    }
}

public sealed class UnauthorizedAppException : AppException
{
    public UnauthorizedAppException(string message = "Authentication failed.", string code = "unauthorized")
        : base(code, message, 401)
    {
    }
}

public sealed class ForbiddenAppException : AppException
{
    public ForbiddenAppException(string message = "You do not have permission to perform this action.", string code = "forbidden")
        : base(code, message, 403)
    {
    }
}

public sealed class NotFoundAppException : AppException
{
    public NotFoundAppException(string message, string code = "not_found")
        : base(code, message, 404)
    {
    }
}

public sealed class ConflictAppException : AppException
{
    public ConflictAppException(string message, string code = "conflict")
        : base(code, message, 409)
    {
    }
}

public sealed class TooManyRequestsAppException : AppException
{
    public TooManyRequestsAppException(string message, string code = "too_many_requests")
        : base(code, message, 429)
    {
    }
}

public sealed class ValidationAppException : AppException
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public ValidationAppException(IReadOnlyDictionary<string, string[]> errors, string message = "One or more validation errors occurred.")
        : base("validation_failed", message, 400)
    {
        Errors = errors;
    }

    public ValidationAppException(string field, string error)
        : this(new Dictionary<string, string[]> { [field] = [error] })
    {
    }
}
