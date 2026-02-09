namespace BankCore.Api.Domain.Errors;

public abstract class DomainException : Exception
{
    public int StatusCode { get; }
    protected DomainException(string message, int statusCode) : base(message)
        => StatusCode = statusCode;
}

public sealed class NotFoundException : DomainException
{
    public NotFoundException(string message) : base(message, 404) { }
}

public sealed class ConflictException : DomainException
{
    public ConflictException(string message) : base(message, 409) { }
}

public sealed class ValidationException : DomainException
{
    public ValidationException(string message) : base(message, 422) { }
}
