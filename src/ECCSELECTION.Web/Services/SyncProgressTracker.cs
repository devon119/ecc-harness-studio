using ECCSELECTION.Web.Services.Interfaces;

namespace ECCSELECTION.Web.Services;

public sealed class SyncProgressTracker : ISyncProgressTracker
{
    private readonly object _gate = new();

    private SyncProgressSnapshot _snapshot = new(
        SyncLogId: null,
        IsRunning: false,
        Phase: "Idle",
        TotalItems: 0,
        ProcessedItems: 0,
        AddedCount: 0,
        UpdatedCount: 0,
        SkippedCount: 0,
        CurrentPath: null,
        StartedAtUtc: null,
        LastUpdatedAtUtc: null);

    public SyncProgressSnapshot GetSnapshot()
    {
        lock (_gate)
        {
            return _snapshot;
        }
    }

    public void Start(string phase = "CleaningStale", int? syncLogId = null)
    {
        var now = DateTime.UtcNow;
        lock (_gate)
        {
            _snapshot = new SyncProgressSnapshot(
                SyncLogId: syncLogId,
                IsRunning: true,
                Phase: phase,
                TotalItems: 0,
                ProcessedItems: 0,
                AddedCount: 0,
                UpdatedCount: 0,
                SkippedCount: 0,
                CurrentPath: null,
                StartedAtUtc: now,
                LastUpdatedAtUtc: now);
        }
    }

    public void SetSyncLogId(int syncLogId)
    {
        var now = DateTime.UtcNow;
        lock (_gate)
        {
            _snapshot = _snapshot with
            {
                SyncLogId = syncLogId,
                LastUpdatedAtUtc = now
            };
        }
    }

    public void SetPhase(string phase, int? totalItems = null)
    {
        var now = DateTime.UtcNow;
        lock (_gate)
        {
            _snapshot = _snapshot with
            {
                Phase = phase,
                TotalItems = totalItems ?? _snapshot.TotalItems,
                LastUpdatedAtUtc = now
            };
        }
    }

    public void ReportItemProgress(
        int processedItems,
        int addedCount,
        int updatedCount,
        int skippedCount,
        string? currentPath)
    {
        var now = DateTime.UtcNow;
        lock (_gate)
        {
            _snapshot = _snapshot with
            {
                ProcessedItems = processedItems,
                AddedCount = addedCount,
                UpdatedCount = updatedCount,
                SkippedCount = skippedCount,
                CurrentPath = currentPath,
                LastUpdatedAtUtc = now
            };
        }
    }

    public void Complete(bool success)
    {
        var now = DateTime.UtcNow;
        lock (_gate)
        {
            _snapshot = _snapshot with
            {
                IsRunning = false,
                Phase = success ? "Completed" : "Failed",
                CurrentPath = null,
                LastUpdatedAtUtc = now
            };
        }
    }
}

internal sealed class NullSyncProgressTracker : ISyncProgressTracker
{
    public static readonly NullSyncProgressTracker Instance = new();

    private static readonly SyncProgressSnapshot IdleSnapshot = new(
        SyncLogId: null,
        IsRunning: false,
        Phase: "Idle",
        TotalItems: 0,
        ProcessedItems: 0,
        AddedCount: 0,
        UpdatedCount: 0,
        SkippedCount: 0,
        CurrentPath: null,
        StartedAtUtc: null,
        LastUpdatedAtUtc: null);

    private NullSyncProgressTracker()
    {
    }

    public SyncProgressSnapshot GetSnapshot() => IdleSnapshot;

    public void Start(string phase = "CleaningStale", int? syncLogId = null)
    {
    }

    public void SetSyncLogId(int syncLogId)
    {
    }

    public void SetPhase(string phase, int? totalItems = null)
    {
    }

    public void ReportItemProgress(
        int processedItems,
        int addedCount,
        int updatedCount,
        int skippedCount,
        string? currentPath)
    {
    }

    public void Complete(bool success)
    {
    }
}
