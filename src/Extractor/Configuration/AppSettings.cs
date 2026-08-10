namespace Extractor.Configuration;

public class DynamicsApiSettings
{
    public const string SectionName = "DynamicsApi";

    public string BaseUrl { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
}

public class AdlsStorageSettings
{
    public const string SectionName = "AdlsStorage";

    public string AccountUrl { get; set; } = string.Empty;
    public string FileSystemName { get; set; } = string.Empty;

    /// <summary>
    /// Full storage connection string, used for local/dev targets (e.g. Azurite) instead of
    /// <see cref="AccountUrl"/> + DefaultAzureCredential. Takes precedence when set.
    /// </summary>
    public string? ConnectionString { get; set; }
}

public class WatermarkDbSettings
{
    public const string SectionName = "WatermarkDb";

    public string ConnectionString { get; set; } = string.Empty;
}
