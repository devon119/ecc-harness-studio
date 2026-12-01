namespace ECCSELECTION.Web.Services.Interfaces;

public class BundleLintReport
{
    public bool Passed { get; set; }
    public int CheckedEntries { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public DateTime CheckedAtUtc { get; set; }
}

public interface IBundleLintService
{
    BundleLintReport ValidateBundleEntries(IReadOnlyDictionary<string, string> entries);
}
