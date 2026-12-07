using System.IO.Compression;
using System.Text;
using Ipm.Domain.Common;
using Ipm.Domain.Organization;

namespace Ipm.Application.Features.Organization.DepartmentStructure.Common;

/// <summary>
/// R12: the folder names of a zip, read from its entry list only (nothing is extracted or written to disk). A folder is a directory entry, or the
/// directory part of a file entry; files themselves are ignored. Every ancestor of a path is a folder too, so the result lists a parent before
/// its children. Names that differ only in letter case are the same folder.
/// </summary>
internal static class ZipFolderReader
{
    public const int MaxFolders = 500;
    public const long MaxZipBytes = 10 * 1024 * 1024;

    /// <summary>Zip tools add this at the top of archives made on a Mac; it holds no folders of the user.</summary>
    private const string MacMetadata = "__MACOSX";

    /// <summary>A folder of the zip as its name path from the top, for example <c>["Project Template", "Firmware", "Build"]</c>.</summary>
    public static Result<IReadOnlyList<string[]>> Read(Stream zip)
    {
        try
        {
            using var archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true, Encoding.UTF8);
            return Collect(archive);
        }
        catch (Exception ex) when (ex is InvalidDataException or NotSupportedException or IOException or ArgumentException or OverflowException)
        {
            return DepartmentFolderErrors.ImportInvalid("الملف ليس zip سليماً");
        }
    }

    private static Result<IReadOnlyList<string[]>> Collect(ZipArchive archive)
    {
        var folders = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var order = new List<string>();

        foreach (var entry in archive.Entries)
        {
            var path = entry.FullName.Replace('\\', '/');
            var parts = path.Split('/');

            // A directory entry ends with a slash (an empty last part); a file entry loses its own name.
            var segments = parts[..^1];
            if (segments.Length == 0 || segments[0] == MacMetadata)
            {
                continue;
            }

            for (var length = 1; length <= segments.Length; length++)
            {
                var prefix = segments[..length];
                var name = DepartmentFolder.ValidateName(prefix[^1]);
                if (name.IsFailure)
                {
                    return DepartmentFolderErrors.ImportInvalid($"اسم الفولدر «{Shorten(prefix[^1])}» غير صالح");
                }

                var key = string.Join('/', prefix.Select(DepartmentFolder.Normalize));
                if (folders.TryAdd(key, [.. prefix.Select(p => p.Trim())]))
                {
                    order.Add(key);
                    if (folders.Count > MaxFolders)
                    {
                        return DepartmentFolderErrors.ImportInvalid($"أكثر من {MaxFolders} فولدر");
                    }
                }
            }
        }

        // A parent was always added before its children, so the order of insertion is the order to create them in.
        return order.Select(k => folders[k]).ToList();
    }

    private static string Shorten(string name) => name.Length > 40 ? name[..40] + "…" : name;
}
