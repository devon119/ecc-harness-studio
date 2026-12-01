namespace ECCSELECTION.Web.ViewModels;

public class LlmRuntimeStatusViewModel
{
    public bool IsConfigured { get; set; }
    public string Mode { get; set; } = "DeterministicFallback";
    public string ModeDisplayName { get; set; } = "確定性規則降級模式（未設定 Key）";
    public string EndpointHost { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
}

public class LlmConnectionTestResult
{
    public bool Success { get; set; }
    public string Mode { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public long LatencyMs { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? ErrorDetail { get; set; }
}
