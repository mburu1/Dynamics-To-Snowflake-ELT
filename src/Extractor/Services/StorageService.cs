using Azure.Identity;
using Azure.Storage.Blobs;
using Extractor.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Extractor.Services;

/// <summary>
/// Uploads staged Parquet files to Azure Data Lake Storage Gen2 via the Blob API. Microsoft
/// documents the Blob and Data Lake Gen2 REST surfaces as interoperable against the same storage
/// account, and the Blob API is far more consistently supported across local emulators, so it's
/// used here for the actual write. Uses a connection string when configured (local/dev targets
/// such as Azurite); otherwise authenticates via <see cref="DefaultAzureCredential"/> against
/// <see cref="AdlsStorageSettings.AccountUrl"/>.
/// </summary>
public class StorageService : IStorageService
{
    private readonly AdlsStorageSettings _settings;
    private readonly ILogger<StorageService> _logger;
    private readonly Lazy<BlobContainerClient> _containerClient;

    public StorageService(IOptions<AdlsStorageSettings> options, ILogger<StorageService> logger)
    {
        _settings = options.Value;
        _logger = logger;
        _containerClient = new Lazy<BlobContainerClient>(CreateContainerClient);
    }

    public async Task UploadParquetAsync(string path, Stream content, CancellationToken cancellationToken = default)
    {
        var containerClient = _containerClient.Value;

        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

        var blobClient = containerClient.GetBlobClient(path);

        content.Position = 0;
        await blobClient.UploadAsync(content, overwrite: true, cancellationToken: cancellationToken);

        _logger.LogInformation(
            "Uploaded '{Path}' ({SizeBytes} bytes) to ADLS container '{FileSystem}'",
            path, content.Length, _settings.FileSystemName);
    }

    private BlobContainerClient CreateContainerClient()
    {
        var serviceClient = !string.IsNullOrWhiteSpace(_settings.ConnectionString)
            ? new BlobServiceClient(_settings.ConnectionString)
            : new BlobServiceClient(new Uri(_settings.AccountUrl), new DefaultAzureCredential());

        return serviceClient.GetBlobContainerClient(_settings.FileSystemName);
    }
}
