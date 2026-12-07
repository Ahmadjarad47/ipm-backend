using System.Net.Http.Headers;
using System.Net.Http.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Ipm.Api.Endpoints;
using Ipm.Infrastructure;
using Ipm.Infrastructure.Persistence;
using Ipm.IntegrationTests.Probe;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace Ipm.IntegrationTests.Infrastructure;

/// <summary>
/// Starts PostgreSQL, Redis and an S3 file store (SeaweedFS) once per test run and hosts the real API against them,
/// The foundation part adds a test-only "probe" table and
/// endpoints (see <see cref="ProbeItem"/>) to exercise audit, ETag and error handling.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminUsername = "admin";
    public const string AdminPassword = "Admin12345";
    public const string DemoPassword = "Demo12345";

    // Same images as docker-compose.yml.
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17")
        .WithDatabase("ipm_tests")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7").Build();

    // The file store of spec 05d: SeaweedFS with its S3 API (same image as docker-compose.yml). MinIO's free image is no longer published.
    private const string StorageUser = "ipm-tests";
    private const string StoragePassword = "ipm-tests-secret";
    public const string StorageBucket = "ipm-tests";

    private readonly IContainer _storage = new ContainerBuilder("chrislusf/seaweedfs:4.55@sha256:7ca46aeae2f223b37e5d91593c17ab37738eec6df6ab69b48a0487f7643342b9")
        .WithCommand("server", "-s3", "-dir=/data", "-master.volumeSizeLimitMB=64", "-volume.max=20")
        .WithEnvironment("AWS_ACCESS_KEY_ID", StorageUser)
        .WithEnvironment("AWS_SECRET_ACCESS_KEY", StoragePassword)
        .WithPortBinding(8333, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(8333))
        .Build();

    public string StorageEndpoint => $"http://{_storage.Hostname}:{_storage.GetMappedPublicPort(8333)}";

    /// <summary>The fake Git server every sync talks to.</summary>
    public FakeGitRemote GitRemote { get; } = new();

    /// <summary>The fake Telegram Bot API (spec 11): what the dispatcher sent, and the answers the next sends get.</summary>
    public FakeTelegramBot TelegramBot { get; } = new();

    public const string TelegramWebhookSecret = "test-webhook-secret";

    public string DatabaseConnectionString => _postgres.GetConnectionString();

    /// <summary>A second, empty database on the same server, for migration tests.</summary>
    public string EmptyDatabaseConnectionString =>
        new Npgsql.NpgsqlConnectionStringBuilder(DatabaseConnectionString) { Database = "ipm_migrations" }.ConnectionString;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync(), _storage.StartAsync());
        await _postgres.ExecScriptAsync("CREATE DATABASE ipm_migrations;");

        // The probe table is not part of the migrations, so the test database is created from the model.
        await using (var scope = Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreatedAsync();
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.ExecuteSqlRawAsync(Ipm.Infrastructure.Persistence.Auditing.AuditChainSql.Install);
        }

        await WaitForStorageAsync();
        await Services.SeedDatabaseAsync(Services.GetRequiredService<IConfiguration>());
    }

    /// <summary>The store's S3 port opens before its volume server has registered; the first writes fail until it has.</summary>
    private async Task WaitForStorageAsync()
    {
        var storage = Services.GetRequiredService<Ipm.Application.Abstractions.Storage.IFileStorage>();
        const string probe = "probe/ready";
        for (var attempt = 0; attempt < 60; attempt++)
        {
            using var content = new MemoryStream([1, 2, 3]);
            if ((await storage.PutAsync(probe, content, "application/octet-stream", CancellationToken.None)).IsSuccess)
            {
                await storage.DeleteAsync(probe, CancellationToken.None);
                return;
            }

            await Task.Delay(1000);
        }

        throw new InvalidOperationException("The file store did not become ready.");
    }

    /// <summary>The keys of the stored comment files (what the store really holds, not what the database says).</summary>
    public async Task<IReadOnlyList<string>> StoredCommentFileKeysAsync()
    {
        using var client = new Amazon.S3.AmazonS3Client(
            new Amazon.Runtime.BasicAWSCredentials(StorageUser, StoragePassword),
            new Amazon.S3.AmazonS3Config { ServiceURL = StorageEndpoint, ForcePathStyle = true, RequestChecksumCalculation = Amazon.Runtime.RequestChecksumCalculation.WHEN_REQUIRED });
        var keys = new List<string>();
        string? token = null;
        do
        {
            var page = await client.ListObjectsV2Async(new Amazon.S3.Model.ListObjectsV2Request { BucketName = StorageBucket, Prefix = "comments/", ContinuationToken = token });
            keys.AddRange((page.S3Objects ?? []).Select(o => o.Key));
            token = page.IsTruncated == true ? page.NextContinuationToken : null;
        }
        while (token is not null);

        return keys;
    }

    /// <summary>
    /// The same API and database, but a file store that is not configured (<paramref name="endpoint"/> empty) or cannot be reached
    /// (for example <c>http://127.0.0.1:1</c>), to see what 05d R13 promises. Tokens issued by this factory are valid on it.
    /// </summary>
    public WebApplicationFactory<Program> WithStorageEndpoint(string endpoint) =>
        WithWebHostBuilder(builder => builder.UseSetting("Storage:Endpoint", endpoint));

    /// <summary>A client signed in as the given user (Bearer access token). The response of the sign-in is kept for cookie tests.</summary>
    public async Task<HttpClient> SignedInClientAsync(string username, string password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync(new Uri("/api/v1/auth/login", UriKind.Relative), new { username, password });
        response.EnsureSuccessStatusCode();

        var session = await response.Content.ReadFromJsonAsync<SessionDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.AccessToken);
        return client;
    }

    public Task<HttpClient> AdminClientAsync() => SignedInClientAsync(AdminUsername, AdminPassword);

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask(), _storage.DisposeAsync().AsTask());
    }

    /// <summary>Empties the probe and audit tables so a test starts from a known state.</summary>
    public async Task ResetDatabaseAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE public.audit_log DISABLE TRIGGER audit_log_no_truncate; TRUNCATE test.probe_items, public.audit_log; ALTER TABLE public.audit_log ENABLE TRIGGER audit_log_no_truncate;");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", DatabaseConnectionString);
        builder.UseSetting("ConnectionStrings:Cache", _redis.GetConnectionString());
        builder.UseSetting("Storage:Endpoint", StorageEndpoint);
        builder.UseSetting("Storage:AccessKey", StorageUser);
        builder.UseSetting("Storage:SecretKey", StoragePassword);
        builder.UseSetting("Storage:Bucket", StorageBucket);
        builder.UseSetting("OpenApi:Enabled", "true");
        builder.UseSetting("Database:MigrateOnStartup", "false");
        builder.UseSetting("Serilog:WriteTo:1:Args:serverUrl", "http://localhost:1");
        builder.UseSetting("Seed:OnStartup", "false");
        builder.UseSetting("Seed:Demo", "true");
        builder.UseSetting("Seed:AdminUsername", AdminUsername);
        builder.UseSetting("Seed:AdminEmail", "admin@factory.example");
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Seed:DemoPassword", DemoPassword);
        builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789-abcdef");
        builder.UseSetting("RateLimiting:AuthPerMinute", "1000");
        builder.UseSetting("Git:SecretKey", "dGVzdHMtZ2l0LXNlY3JldC1rZXktMDEyMzQ1Njc4OWE=");
        builder.UseSetting("Telegram:Enabled", "true");
        builder.UseSetting("Telegram:BotToken", "123456:integration-test-token");
        builder.UseSetting("Telegram:BotUsername", "ipm_test_bot");
        builder.UseSetting("Telegram:Mode", "Webhook");
        builder.UseSetting("Telegram:WebhookUrl", "https://ipm.example/api/v1/telegram/webhook");
        builder.UseSetting("Telegram:WebhookSecret", TelegramWebhookSecret);
        builder.UseSetting("Telegram:AppBaseUrl", "https://ipm.example");
        // The tests run the dispatcher by hand, so nothing sends in the background.
        builder.UseSetting("Telegram:BackgroundServices", "false");

        builder.ConfigureServices(services =>
        {
            services.ConfigureDbContext<ApplicationDbContext>(options =>
                options.ReplaceService<IModelCustomizer, ProbeModelCustomizer>());
            services.AddTransient<IEndpoint, ProbeEndpoints>();
            services.RemoveAll<Ipm.Application.Abstractions.Git.IGitRemote>();
            services.AddScoped<Ipm.Application.Abstractions.Events.IDomainEventHandler<Ipm.Domain.Activity.Events.WorkItemStatusChanged>, FailingStatusHandler>();
            services.AddSingleton(GitRemote);
            services.AddSingleton<Ipm.Application.Abstractions.Git.IGitRemote>(GitRemote);
            services.RemoveAll<Ipm.Application.Abstractions.Telegram.ITelegramBot>();
            services.AddSingleton<Ipm.Application.Abstractions.Telegram.ITelegramBot>(TelegramBot);
        });
    }
}

public sealed record SessionDto(string AccessToken, DateTimeOffset ExpiresAt, bool MustChangePassword);

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
