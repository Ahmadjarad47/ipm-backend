using System.Security.Cryptography;
using System.Text;

namespace Ipm.OpenProjectImport;

/// <summary>
/// Deterministic ids: the same OpenProject row always becomes the same IPM id (a name based UUID (SHA-256, version 8 layout)), so the import can be
/// run again and later phases can add rows that point at what an earlier run created.
/// </summary>
internal static class Ids
{
    public static Guid Of(string kind, long openProjectId) => Of($"{kind}/{openProjectId}");

    public static Guid Of(string name)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("ipm.openproject/" + name));
        var bytes = hash[..16];
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x80); // version 8 (custom, name based)
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80); // RFC 4122 variant
        return new Guid(bytes, bigEndian: true);
    }

    // The fixed ids of the IPM seeders (so they find the rows and add nothing twice).
    public static readonly Guid SystemAdmin = new("01970000-0000-7000-8000-000000000001");
    public static readonly Guid Pmo = new("01970000-0000-7000-8000-000000000002");
    public static readonly Guid Staff = new("01970000-0000-7000-8000-000000000003");
    public static readonly Guid ProjectManager = new("01970000-0000-7000-8000-000000000004");
    public static readonly Guid Approver = new("01970000-0000-7000-8000-000000000005");
    public static readonly Guid TeamMember = new("01970000-0000-7000-8000-000000000006");
    public static readonly Guid Viewer = new("01970000-0000-7000-8000-000000000007");
    public static readonly Guid Settings = new("01970000-0000-7000-8000-000000000001");
    public static readonly Guid DefaultDepartment = new("01970000-0000-7000-8020-000000000001");

    public static Guid Status(int number) => new($"01970000-0000-7000-8005-{number:D12}");

    public static Guid Type(int number) => new($"01970000-0000-7000-8003-{number:D12}");

    public static Guid Workflow(int number) => new($"01970000-0000-7000-8006-{number:D12}");

    public static Guid RelationType(int number) => new($"01970000-0000-7000-8004-{number:D12}");
}
