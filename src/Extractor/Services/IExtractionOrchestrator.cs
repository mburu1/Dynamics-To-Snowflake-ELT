namespace Extractor.Services;

public interface IExtractionOrchestrator
{
    /// <summary>Runs a single incremental extraction pass for all configured Dynamics entities.</summary>
    Task RunAsync(CancellationToken cancellationToken = default);
}
