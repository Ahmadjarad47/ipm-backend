using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Amazon.S3;
using Amazon.S3.Model;
using Ipm.IntegrationTests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static Ipm.IntegrationTests.Identity.IdentityApi;

namespace Ipm.IntegrationTests.Organization;

/// <summary>A file of an upload in a test: its name, bytes and type.</summary>
internal sealed record Upload(string Name, byte[] Content, string ContentType = "application/octet-stream");

/// <summary>Helpers that wrap the part 13 HTTP calls (the department structure) so the scenarios read like the spec.</summary>
internal static class StructureApi
{
    public static Uri Url(string path) => new(path, UriKind.Relative);

    public static Task<HttpResponseMessage> PostFolderAsync(HttpClient client, Guid departmentId, string name, Guid? parentId = null) =>
        client.PostAsJsonAsync(Url($"/api/v1/departments/{departmentId}/folders"), new { parentId, name });

    /// <summary>A folder created (201), its body with the ETag it came with.</summary>
    public static async Task<(Guid Id, EntityTagHeaderValue ETag, JsonElement Body)> CreateFolderAsync(
        HttpClient client, Guid departmentId, string name, Guid? parentId = null)
    {
        var response = await PostFolderAsync(client, departmentId, name, parentId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.Equal($"\"{body.GetProperty("version").GetUInt32()}\"", response.Headers.ETag!.Tag);
        return (body.GetProperty("id").GetGuid(), response.Headers.ETag!, body);
    }

    public static async Task<List<JsonElement>> FoldersAsync(HttpClient client, Guid departmentId)
    {
        var response = await client.GetAsync(Url($"/api/v1/departments/{departmentId}/folders"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return [.. (await ReadAsync(response)).EnumerateArray()];
    }

    public static async Task<List<JsonElement>> FilesAsync(HttpClient client, Guid folderId)
    {
        var response = await client.GetAsync(Url($"/api/v1/department-folders/{folderId}/files"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return [.. (await ReadAsync(response)).EnumerateArray()];
    }

    /// <summary>The slash separated names from the root to each folder of the list, to compare a tree without caring about ids.</summary>
    public static List<string> Paths(IReadOnlyList<JsonElement> folders)
    {
        var byId = folders.ToDictionary(f => f.GetProperty("id").GetGuid());
        string PathOf(JsonElement f) =>
            f.GetProperty("parentId").ValueKind == JsonValueKind.Null
                ? f.GetProperty("name").GetString()!
                : PathOf(byId[f.GetProperty("parentId").GetGuid()]) + "/" + f.GetProperty("name").GetString();
        return [.. folders.Select(PathOf).Order(StringComparer.Ordinal)];
    }

    public static Task<HttpResponseMessage> UploadAsync(HttpClient client, Guid folderId, params Upload[] files)
    {
        var form = new MultipartFormDataContent();
        foreach (var file in files)
        {
            var content = new ByteArrayContent(file.Content);
            content.Headers.ContentType = MediaTypeHeaderValue.Parse(file.ContentType);
            form.Add(content, "files", file.Name);
        }

        return client.PostAsync(Url($"/api/v1/department-folders/{folderId}/files"), form);
    }

    /// <summary>An upload that succeeded (201): the files of the answer.</summary>
    public static async Task<List<JsonElement>> UploadedAsync(HttpClient client, Guid folderId, params Upload[] files)
    {
        var response = await UploadAsync(client, folderId, files);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return [.. (await ReadAsync(response)).EnumerateArray()];
    }

    public static Task<HttpResponseMessage> ImportAsync(HttpClient client, Guid departmentId, byte[] zip, Guid? parentId = null)
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(zip), "file", "structure.zip" } };
        if (parentId is { } parent)
        {
            form.Add(new StringContent(parent.ToString()), "parentId");
        }

        return client.PostAsync(Url($"/api/v1/departments/{departmentId}/folders/import"), form);
    }

    /// <summary>A zip with these entries: a name ending in <c>/</c> is a directory entry, any other a small file.</summary>
    public static byte[] Zip(params string[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var name in entries)
            {
                var entry = archive.CreateEntry(name);
                if (!name.EndsWith('/'))
                {
                    using var writer = new StreamWriter(entry.Open());
                    writer.Write("ignored");
                }
            }
        }

        return stream.ToArray();
    }

    /// <summary>The 20 folders of the sample <c>Project Template.zip</c> of the project owner, as directory entries (the root included).</summary>
    public static readonly string[] TemplateFolders =
    [
        "Project Template/",
        "Project Template/Circuit Design/",
        "Project Template/Circuit Design/Connection Board/",
        "Project Template/Circuit Design/Main Board/",
        "Project Template/Fabrication Requirments/",
        "Project Template/Firmware/",
        "Project Template/Firmware/BootSector FW/",
        "Project Template/Firmware/BootSector FW/Build/",
        "Project Template/Firmware/BootSector FW/Source Code/",
        "Project Template/Firmware/Main FW/",
        "Project Template/Firmware/Main FW/Build/",
        "Project Template/Firmware/Main FW/Source Code/",
        "Project Template/Firmware/Testing FW/",
        "Project Template/Firmware/Testing FW/Build/",
        "Project Template/Firmware/Testing FW/Source Code/",
        "Project Template/Manuals/",
        "Project Template/Memory Structure/",
        "Project Template/Refrences/",
        "Project Template/Release Documentation/",
        "Project Template/Software Utility/",
    ];

    /// <summary>The keys the file store really holds under a prefix (what is stored, not what the database says).</summary>
    public static async Task<List<string>> StoredKeysAsync(ApiFactory factory, string prefix)
    {
        var settings = factory.Services.GetRequiredService<IConfiguration>().GetSection("Storage");
        using var client = new AmazonS3Client(
            new Amazon.Runtime.BasicAWSCredentials(settings["AccessKey"], settings["SecretKey"]),
            new AmazonS3Config
            {
                ServiceURL = settings["Endpoint"],
                ForcePathStyle = true,
                RequestChecksumCalculation = Amazon.Runtime.RequestChecksumCalculation.WHEN_REQUIRED,
            });
        var keys = new List<string>();
        string? token = null;
        do
        {
            var page = await client.ListObjectsV2Async(new ListObjectsV2Request { BucketName = settings["Bucket"], Prefix = prefix, ContinuationToken = token });
            keys.AddRange((page.S3Objects ?? []).Select(o => o.Key));
            token = page.IsTruncated == true ? page.NextContinuationToken : null;
        }
        while (token is not null);

        return keys;
    }

    public static string KeyOf(Guid departmentId, JsonElement file) => $"departments/{departmentId}/{file.GetProperty("id").GetGuid()}";

    /// <summary>A copy of the client's sign-in on another host of the same API (a host with other settings): tokens are valid across them.</summary>
    public static HttpClient SameUserOn(HttpClient signedIn, HttpClient other)
    {
        other.DefaultRequestHeaders.Authorization = signedIn.DefaultRequestHeaders.Authorization;
        return other;
    }
}
