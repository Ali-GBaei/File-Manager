using System.Diagnostics.CodeAnalysis;

namespace CloudVault.Domain.Enums;

[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "Represents file share access permission levels.")]
public enum SharePermission
{
    ReadOnly = 1,
    ReadAndDownload = 2
}
