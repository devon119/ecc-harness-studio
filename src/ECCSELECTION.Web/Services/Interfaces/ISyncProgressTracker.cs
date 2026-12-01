namespace ECCSELECTION.Web.Services.Interfaces;

public sealed record SyncProgressSnapshot(
    int? SyncLogId,
    bool IsRunning,
    string Phase,
    int TotalItems,
    int ProcessedItems,
    int AddedCount,
    int UpdatedCount,
    int SkippedCount,
    string? CurrentPath,
    DateTime? StartedAtUtc,
    DateTime? LastUpdatedAtUtc);

public interface ISyncProgressTracker
{
    SyncProgressSnapshot GetSnapshot();

    void Start(string phase = "CleaningStale", int? syncLogId = null);

    void SetSyncLogId(int syncLogId);

    void SetPhase(string phase, int? totalItems = null);

    void ReportItemProgress(
        int processedItems,
        int addedCount,
        int updatedCount,
        int skippedCount,
        string? currentPath);

    void Complete(bool success);
}
