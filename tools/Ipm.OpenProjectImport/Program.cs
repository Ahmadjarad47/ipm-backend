using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Ipm.OpenProjectImport;
using Npgsql;

// Moves OpenProject into IPM: wipes IPM's data, writes the OpenProject data, and puts the files in IPM's store.
// Settings come from the environment, the same names the API uses, so on the server it runs with the API's own settings:
//   ConnectionStrings__Database   IPM database (the target, wiped)
//   OPENPROJECT_DATABASE          OpenProject database (the source, only read), or OPENPROJECT_DATABASE_NAME: a database on the IPM server
//   OPENPROJECT_FILES             folder holding OpenProject's "attachment/file/<id>/<name>" tree
//   Storage__Endpoint, Storage__AccessKey, Storage__SecretKey, Storage__Bucket
// Arguments: --dry-run  writes everything inside a transaction that is rolled back, and uploads nothing.
var dryRun = args.Contains("--dry-run");
var target = Env("ConnectionStrings__Database");
var source = Environment.GetEnvironmentVariable("OPENPROJECT_DATABASE") is { Length: > 0 } given
    ? given
    : new NpgsqlConnectionStringBuilder(target) { Database = Env("OPENPROJECT_DATABASE_NAME") }.ConnectionString; // same server, another database
var files = Env("OPENPROJECT_FILES");
using var cancel = new CancellationTokenSource();
var ct = cancel.Token;

void Log(string line) => Console.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] {line}");

Log($"reading OpenProject ({(dryRun ? "dry run" : "for real")})");
var op = await Source.LoadAsync(source, ct);
Log($"read {op.Users.Count} users, {op.Projects.Count} projects, {op.WorkPackages.Count} work packages, {op.Journals.Count} journals, {op.Attachments.Count} files");

await using var db = new NpgsqlConnection(target);
await db.OpenAsync(ct);
await using (var check = new NpgsqlCommand("select to_regclass('projects.versions') is not null and to_regclass('work.work_item_watchers') is not null", db))
{
    if (await check.ExecuteScalarAsync(ct) is not true)
    {
        throw new InvalidOperationException("The IPM database is not migrated to part 14 yet: start the new API once first.");
    }
}

await using var tx = await db.BeginTransactionAsync(ct);
var writer = new Writer(db, tx);

// Phase 3 (spec 16): meetings, documents, saved views, favourites, field roles, old notifications, deletions; corrects the project types.
if (args.Contains("--phase3"))
{
    await using (var check3 = new NpgsqlCommand("select to_regclass('work.meetings') is not null and to_regclass('work.saved_views') is not null", db, tx))
    {
        if (await check3.ExecuteScalarAsync(ct) is not true)
        {
            throw new InvalidOperationException("The IPM database is not migrated to part 16 yet: start the new API once first.");
        }
    }

    var op3 = await Source3.LoadAsync(source, ct);
    Log($"read {op3.Meetings.Count} meetings, {op3.Documents.Count} documents, {op3.Queries.Count} saved queries, {op3.Notifications.Count} notifications, {op3.Favorites.Count} favourites");
    var phase3 = new Phase3Importer(op, op3, writer);
    await phase3.RunAsync(ct);
    foreach (var (table, count) in writer.Counts)
    {
        Log($"  {table,-48} {count,6}");
    }

    if (dryRun)
    {
        await tx.RollbackAsync(ct);
        Log("dry run: rolled back");
    }
    else
    {
        await tx.CommitAsync(ct);
        Log("committed");
    }

    Console.WriteLine("== notes");
    foreach (var note in phase3.Notes)
    {
        Console.WriteLine($"  - {note}");
    }

    return;
}

// Phase 2 (spec 15): only adds what IPM can now hold, on top of phase 1. Nothing is wiped, no file is stored.
if (args.Contains("--phase2"))
{
    await using (var check2 = new NpgsqlCommand("select to_regclass('work.time_entries') is not null and to_regclass('projects.project_departments') is not null", db, tx))
    {
        if (await check2.ExecuteScalarAsync(ct) is not true)
        {
            throw new InvalidOperationException("The IPM database is not migrated to part 15 yet: start the new API once first.");
        }
    }

    var op2 = await Source2.LoadAsync(source, ct);
    Log($"read {op2.TimeEntries.Count} time entries, {op2.Reactions.Count} reactions, {op2.WorkPackageVersions.Count} work package versions, {op2.ProjectVersions.Count} project versions");
    var phase2 = new Phase2Importer(op, op2, writer);
    await phase2.RunAsync(ct);
    foreach (var (table, count) in writer.Counts)
    {
        Log($"  {table,-48} {count,6}");
    }

    if (dryRun)
    {
        await tx.RollbackAsync(ct);
        Log("dry run: rolled back");
    }
    else
    {
        await tx.CommitAsync(ct);
        Log("committed");
    }

    Console.WriteLine("== notes");
    foreach (var note in phase2.Notes)
    {
        Console.WriteLine($"  - {note}");
    }

    return;
}

// 1. Wipe every IPM table (the owner's decision: IPM starts again from OpenProject), except the migration history and the two security
//    trails: audit_log is append-only and hash-chained (the database refuses to erase it, on purpose) and security_events goes with it; both
//    stay as the history of the data that was there before.
var tables = new List<string>();
await using (var list = new NpgsqlCommand(
    """
    select format('%I.%I', schemaname, tablename) from pg_tables
    where schemaname in ('activity','approvals','config','git','identity','org','projects','work')
      and not (schemaname = 'identity' and tablename = 'security_events')
    order by 1
    """, db, tx))
await using (var reader = await list.ExecuteReaderAsync(ct))
{
    while (await reader.ReadAsync(ct))
    {
        tables.Add(reader.GetString(0));
    }
}

await writer.ExecuteAsync($"truncate {string.Join(", ", tables)} restart identity cascade", ct);
Log($"wiped {tables.Count} IPM tables");

// 2. Write OpenProject's data.
var importer = new Importer(op, files);
await importer.WriteAsync(writer, ct);
foreach (var (table, count) in writer.Counts)
{
    Log($"  {table,-36} {count,6}");
}

if (dryRun)
{
    await tx.RollbackAsync(ct);
    Log($"dry run: rolled back; {importer.Files.Count} files would be stored");
    Report(importer);
    return;
}

// 3. The files go to the store before the rows that point at them are committed; keys are fixed per OpenProject file, so a rerun overwrites.
var store = Store();
var bucket = Env("Storage__Bucket");
await EnsureBucketAsync(store, bucket, ct);
var stored = 0;
foreach (var file in importer.Files)
{
    await store.PutObjectAsync(new PutObjectRequest { BucketName = bucket, Key = file.Key, FilePath = file.Path, ContentType = file.ContentType }, ct);
    if (++stored % 25 == 0)
    {
        Log($"  stored {stored}/{importer.Files.Count} files");
    }
}

Log($"stored {stored} files in bucket {bucket}");
await tx.CommitAsync(ct);
Log("committed");

// 4. The files of the wiped IPM data are removed from the store (only after the commit).
var keep = importer.Files.Select(f => f.Key).ToHashSet(StringComparer.Ordinal);
var removed = 0;
string? token = null;
do
{
    var page = await store.ListObjectsV2Async(new ListObjectsV2Request { BucketName = bucket, ContinuationToken = token }, ct);
    foreach (var o in page.S3Objects ?? [])
    {
        if (!keep.Contains(o.Key))
        {
            await store.DeleteObjectAsync(bucket, o.Key, ct);
            removed++;
        }
    }

    token = page.IsTruncated == true ? page.NextContinuationToken : null;
}
while (token is not null);

Log($"removed {removed} files of the old IPM data from the store");
Report(importer);

static string Env(string name) =>
    Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : throw new InvalidOperationException($"{name} is not set");

static AmazonS3Client Store() =>
    new(new BasicAWSCredentials(Env("Storage__AccessKey"), Env("Storage__SecretKey")),
        new AmazonS3Config { ServiceURL = Env("Storage__Endpoint"), ForcePathStyle = true });

static async Task EnsureBucketAsync(AmazonS3Client store, string bucket, CancellationToken ct)
{
    var buckets = await store.ListBucketsAsync(ct);
    if (buckets.Buckets?.Any(b => b.BucketName == bucket) != true)
    {
        await store.PutBucketAsync(new PutBucketRequest { BucketName = bucket }, ct);
    }
}

static void Report(Importer importer)
{
    Console.WriteLine();
    Console.WriteLine("== users (OpenProject login -> IPM user name)");
    foreach (var (id, user) in importer.Users.OrderBy(u => u.Key))
    {
        Console.WriteLine($"  {id,4}  {user.UserName}");
    }

    Console.WriteLine("== projects (OpenProject id -> IPM code)");
    foreach (var (id, code) in importer.ProjectCodes.OrderBy(p => p.Key))
    {
        Console.WriteLine($"  {id,4}  {code}");
    }

    Console.WriteLine("== notes");
    foreach (var note in importer.Notes)
    {
        Console.WriteLine($"  - {note}");
    }
}
