namespace Extractor.Services;

public interface IStorageService
{
    Task UploadParquetAsync(string path, Stream content, CancellationToken cancellationToken = default);
}
