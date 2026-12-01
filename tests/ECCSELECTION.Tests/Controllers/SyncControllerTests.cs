using System.Text.Json;
using ECCSELECTION.Web.Controllers;
using ECCSELECTION.Web.Models;
using ECCSELECTION.Web.Models.Enums;
using ECCSELECTION.Web.Services;
using ECCSELECTION.Web.Services.Interfaces;
using ECCSELECTION.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace ECCSELECTION.Tests.Controllers;

public sealed class SyncControllerTests
{
    [Fact]
    public async Task Index_ReturnsViewWithDashboardStats()
    {
        var controller = CreateController(new SyncLog { Status = SyncStatus.Success }, localUrls: []);

        IActionResult result = await controller.Index(CancellationToken.None);

        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.IsType<SyncDashboardViewModel>(viewResult.Model);
    }

    [Fact]
    public async Task Trigger_LocalReturnUrl_RedirectsToReturnUrlAndSetsTempData()
    {
        var controller = CreateController(
            new SyncLog { Status = SyncStatus.Success, TotalFound = 10, AddedCount = 2 },
            localUrls: ["/Home/Index"]);

        IActionResult result = await controller.Trigger("/Home/Index", CancellationToken.None);

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal("/Home/Index", redirect.Url);
        Assert.Equal("Success", controller.TempData["SyncStatus"]);
        Assert.Contains("同步成功", controller.TempData["SyncMessage"]?.ToString());
    }

    [Fact]
    public async Task Trigger_ExternalReturnUrl_IgnoresOpenRedirectAndRedirectsToIndex()
    {
        var controller = CreateController(
            new SyncLog { Status = SyncStatus.PartialSuccess, ErrorMessage = "timeout" },
            localUrls: ["/Home/Index"]);

        IActionResult result = await controller.Trigger("https://evil.example.com/phish", CancellationToken.None);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(SyncController.Index), redirect.ActionName);
        Assert.Equal("PartialSuccess", controller.TempData["SyncStatus"]);
    }

    [Fact]
    public async Task Status_ReturnsJsonWithProgressSnapshotAndLatestLog()
    {
        var tracker = new SyncProgressTracker();
        tracker.Start("ProcessingItems");
        tracker.SetSyncLogId(42);
        tracker.SetPhase("ProcessingItems", 10);
        tracker.ReportItemProgress(3, 2, 1, 0, "agents/architect.md");

        var latestLog = new SyncLog
        {
            Id = 42,
            Status = SyncStatus.Running,
            StartedAt = new DateTime(2026, 12, 1, 6, 0, 0, DateTimeKind.Utc),
            TotalFound = 10,
            AddedCount = 2,
            UpdatedCount = 1,
            RemovedCount = 0
        };

        var controller = CreateController(
            latestLog,
            localUrls: [],
            dashboard: new SyncDashboardViewModel { LatestSync = latestLog },
            progressTracker: tracker);

        IActionResult result = await controller.Status(CancellationToken.None);

        var jsonResult = Assert.IsType<JsonResult>(result);
        var json = JsonSerializer.Serialize(jsonResult.Value);
        using var doc = JsonDocument.Parse(json);

        var snapshotEl = doc.RootElement.GetProperty("snapshot");
        Assert.Equal(42, snapshotEl.GetProperty("SyncLogId").GetInt32());
        Assert.True(snapshotEl.GetProperty("IsRunning").GetBoolean());
        Assert.Equal("ProcessingItems", snapshotEl.GetProperty("Phase").GetString());
        Assert.Equal(10, snapshotEl.GetProperty("TotalItems").GetInt32());
        Assert.Equal(3, snapshotEl.GetProperty("ProcessedItems").GetInt32());
        Assert.Equal("agents/architect.md", snapshotEl.GetProperty("CurrentPath").GetString());

        var latestLogEl = doc.RootElement.GetProperty("latestLog");
        Assert.Equal(42, latestLogEl.GetProperty("id").GetInt32());
        Assert.Equal("Running", latestLogEl.GetProperty("status").GetString());
        Assert.Equal(10, latestLogEl.GetProperty("totalFound").GetInt32());
        Assert.Equal(2, latestLogEl.GetProperty("addedCount").GetInt32());
        Assert.Equal(1, latestLogEl.GetProperty("updatedCount").GetInt32());
        Assert.Equal(0, latestLogEl.GetProperty("removedCount").GetInt32());
    }

    [Fact]
    public async Task Status_WhenNoLatestLog_ReturnsNullLatestLog()
    {
        var controller = CreateController(
            new SyncLog { Status = SyncStatus.Success },
            localUrls: [],
            dashboard: new SyncDashboardViewModel { LatestSync = null });

        IActionResult result = await controller.Status(CancellationToken.None);

        var jsonResult = Assert.IsType<JsonResult>(result);
        var json = JsonSerializer.Serialize(jsonResult.Value);
        using var doc = JsonDocument.Parse(json);

        Assert.True(doc.RootElement.TryGetProperty("snapshot", out _));
        Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("latestLog").ValueKind);
    }

    private static SyncController CreateController(
        SyncLog log,
        HashSet<string> localUrls,
        SyncDashboardViewModel? dashboard = null,
        ISyncProgressTracker? progressTracker = null)
    {
        var httpContext = new DefaultHttpContext();
        return new SyncController(
            new StubCatalogService(dashboard ?? new SyncDashboardViewModel()),
            new StubSyncService(log),
            progressTracker)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, new EmptyTempDataProvider()),
            Url = new StubUrlHelper(localUrls)
        };
    }

    private sealed class EmptyTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private sealed class StubUrlHelper(HashSet<string> localUrls) : IUrlHelper
    {
        public ActionContext ActionContext => new();
        public string? Action(UrlActionContext actionContext) => null;
        public string? Content(string? contentPath) => contentPath;
        public bool IsLocalUrl(string? url) => url is not null && localUrls.Contains(url);
        public string? Link(string? routeName, object? values) => null;
        public string? RouteUrl(UrlRouteContext routeContext) => null;
    }

    private sealed class StubCatalogService(SyncDashboardViewModel dashboard) : IEccCatalogService
    {
        public Task<SyncDashboardViewModel> GetDashboardStatsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(dashboard);

        public Task<EccCatalogFilterViewModel> QueryAsync(EccCatalogFilterViewModel filter, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<EccComponent?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<bool> UpdateManualAsync(EccComponentEditViewModel model, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }

    private sealed class StubSyncService(SyncLog log) : IGitHubSyncService
    {
        public Task<SyncLog> SyncAsync(CancellationToken cancellationToken = default) => Task.FromResult(log);

        public Task<int> CleanupStaleRunningLogsAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
    }
}
