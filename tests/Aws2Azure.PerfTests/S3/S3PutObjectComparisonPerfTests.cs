using Amazon.S3.Model;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Aws2Azure.IntegrationTests.Fixtures;
using Xunit;

namespace Aws2Azure.PerfTests.S3;

/// <summary>
/// Each side of the S3 comparison gets a fresh Azurite and proxy instance.
/// Other scenarios can substantially change emulator performance between measurements.
/// </summary>
public sealed class S3PutObjectComparisonPerfTests : IAsyncLifetime
{
    private readonly S3PerfFixture fixture = new();

    public Task InitializeAsync() => fixture.InitializeAsync();
    public Task DisposeAsync() => fixture.DisposeAsync();

    [SkippableFact]
    public async Task PutObject_throughput()
    {
        Skip.IfNot(fixture.Ready, fixture.SkipReason);

        using var client = fixture.CreateClient();
        var payload = new byte[4 * 1024];
        Random.Shared.NextBytes(payload);

        using var memProbe = fixture.CreateMemoryProbe();
        var result = await PerfRunner.RunAsync(
            scenario: "s3.PutObject (4 KiB)",
            concurrency: 16,
            duration: TimeSpan.FromSeconds(20),
            warmup: TimeSpan.FromSeconds(3),
            memoryProbe: memProbe,
            action: async (workerId, ct) =>
            {
                using var ms = new MemoryStream(payload, writable: false);
                await client.PutObjectAsync(new PutObjectRequest
                {
                    BucketName = fixture.Bucket,
                    Key = $"perf/w{workerId:D2}/{Guid.NewGuid():N}",
                    InputStream = ms,
                    UseChunkEncoding = false,
                }, ct).ConfigureAwait(false);
            });

        PerfReport.Append(result, notes: "S3→Azurite (blob REST)");
        result.AssertHealthy(proxyOutput: fixture.ProxyOutput);
        result.AssertNoRegression();
    }

    [SkippableFact]
    public async Task UploadAsync_throughput_AzureSdk()
    {
        Skip.IfNot(fixture.Ready, fixture.SkipReason);

        var connStr =
            $"DefaultEndpointsProtocol=http;AccountName={AzuriteFixture.AccountName};"
            + $"AccountKey={AzuriteFixture.AccountKey};BlobEndpoint={fixture.BlobEndpoint};";

        var service = new BlobServiceClient(connStr);
        var containerName = "sdk-baseline-" + Guid.NewGuid().ToString("N")[..8];
        var container = service.GetBlobContainerClient(containerName);
        await container.CreateIfNotExistsAsync().ConfigureAwait(false);

        var payload = new byte[4 * 1024];
        Random.Shared.NextBytes(payload);

        var result = await PerfRunner.RunAsync(
            scenario: "azure-sdk.Blob.UploadAsync (4 KiB)",
            concurrency: 16,
            duration: TimeSpan.FromSeconds(20),
            warmup: TimeSpan.FromSeconds(3),
            action: async (workerId, ct) =>
            {
                var blob = container.GetBlobClient($"perf/w{workerId:D2}/{Guid.NewGuid():N}");
                using var ms = new MemoryStream(payload, writable: false);
                await blob.UploadAsync(ms, overwrite: true, ct).ConfigureAwait(false);
            });

        PerfReport.Append(result, notes: "Azure SDK baseline — direct BlobClient.UploadAsync against Azurite (no proxy)");
        result.AssertHealthy(proxyOutput: fixture.ProxyOutput);
        result.AssertNoRegression();
    }
}
