using Microsoft.AspNetCore.Identity;

namespace CloudVault.Infrastructure.Identity;

public sealed class ApplicationRole : IdentityRole<Guid>
{
    public string? Description { get; set; }
}
