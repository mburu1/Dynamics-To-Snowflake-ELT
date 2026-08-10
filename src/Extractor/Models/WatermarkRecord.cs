namespace Extractor.Models;

public class WatermarkRecord
{
    public string EntityName { get; set; } = string.Empty;
    public DateTime LastWatermarkUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
