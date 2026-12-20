namespace TimeManager.Domain.Exceptions;

public class AppException : Exception
{
    public int StatusCode { get; }
    public string Title { get; }
    public string ErrorCode { get; }
    public IDictionary<string, string[]>? Errors { get; }

    public AppException(
        int statusCode,
        string title,
        string detail,
        string errorCode,
        IDictionary<string, string[]>? errors = null)
        : base(detail)
    {
        StatusCode = statusCode;
        Title = title;
        ErrorCode = errorCode;
        Errors = errors;
    }
}

public sealed class ValidationAppException : AppException
{
    public ValidationAppException(string detail, IDictionary<string, string[]>? errors = null)
        : base(400, "Validation failed", detail, "validation_error", errors)
    {
    }
}

public sealed class UnauthorizedAppException : AppException
{
    public UnauthorizedAppException(string detail = "Authentication failed.")
        : base(401, "Unauthorized", detail, "unauthorized")
    {
    }
}

public sealed class ForbiddenAppException : AppException
{
    public ForbiddenAppException(string detail = "Access denied.")
        : base(403, "Forbidden", detail, "forbidden")
    {
    }
}

public sealed class NotFoundAppException : AppException
{
    public NotFoundAppException(string detail = "Resource was not found.")
        : base(404, "Not found", detail, "not_found")
    {
    }
}

public sealed class ConflictAppException : AppException
{
    public ConflictAppException(string detail)
        : base(409, "Conflict", detail, "conflict")
    {
    }
}
