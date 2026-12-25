namespace CloudVault.Domain.Exceptions;

public sealed class ValidationDomainException : DomainException
{
    public ValidationDomainException(string message, string code = "validation_error")
        : base(code, message)
    {
    }
}
