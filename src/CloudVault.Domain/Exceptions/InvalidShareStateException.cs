namespace CloudVault.Domain.Exceptions;

public sealed class InvalidShareStateException : DomainException
{
    public InvalidShareStateException(string message, string code = "invalid_share_state")
        : base(code, message)
    {
    }
}
