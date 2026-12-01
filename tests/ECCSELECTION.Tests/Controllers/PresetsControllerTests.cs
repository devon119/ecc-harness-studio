using ECCSELECTION.Web.Controllers;
using ECCSELECTION.Web.Services.Interfaces;
using ECCSELECTION.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace ECCSELECTION.Tests.Controllers;

public sealed class PresetsControllerTests
{
    [Fact]
    public async Task Index_ReturnsViewWithPresetList()
    {
        var controller = CreateController(new StubPresetService
        {
            Presets = [new PresetSummaryViewModel { Id = 1, Name = "MVC Preset" }]
        });

        IActionResult result = await controller.Index(CancellationToken.None);

        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<IReadOnlyList<PresetSummaryViewModel>>(viewResult.Model);
        Assert.Single(model);
    }

    [Fact]
    public async Task Save_ValidRequest_RedirectsToIndexWithSuccessMessage()
    {
        var controller = CreateController(new StubPresetService());

        IActionResult result = await controller.Save(new SavePresetRequest
        {
            Name = "Android Preset",
            WizardRequest = new WizardRequestViewModel(),
            SelectedComponentPaths = ["builtin/android-kotlin/agents/android-kotlin-architect.md"]
        }, CancellationToken.None);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(PresetsController.Index), redirect.ActionName);
        Assert.True(controller.TempData.ContainsKey("SuccessMessage"));
    }

    [Fact]
    public async Task Save_InvalidModelState_RedirectsToIndexWithErrorMessage()
    {
        var controller = CreateController(new StubPresetService());
        controller.ModelState.AddModelError("Name", "請輸入 Preset 名稱");

        IActionResult result = await controller.Save(new SavePresetRequest(), CancellationToken.None);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(PresetsController.Index), redirect.ActionName);
        Assert.Equal("請輸入 Preset 名稱", controller.TempData["ErrorMessage"]);
    }

    [Fact]
    public async Task Diff_WhenPresetNotFound_ReturnsNotFoundResult()
    {
        var controller = CreateController(new StubPresetService { DiffResult = null });

        IActionResult result = await controller.Diff(999, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Diff_WhenPresetExists_ReturnsViewWithPresetDiffViewModel()
    {
        var controller = CreateController(new StubPresetService
        {
            DiffResult = new PresetDiffViewModel
            {
                Preset = new PresetSummaryViewModel { Id = 5, Name = "Existing" }
            }
        });

        IActionResult result = await controller.Diff(5, CancellationToken.None);

        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<PresetDiffViewModel>(viewResult.Model);
        Assert.Equal(5, model.Preset.Id);
    }

    [Fact]
    public async Task Delete_WhenFound_RedirectsToIndexWithSuccessMessage()
    {
        var controller = CreateController(new StubPresetService { DeleteResult = true });

        IActionResult result = await controller.Delete(1, CancellationToken.None);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(PresetsController.Index), redirect.ActionName);
        Assert.True(controller.TempData.ContainsKey("SuccessMessage"));
    }

    [Fact]
    public async Task Delete_WhenNotFound_RedirectsToIndexWithErrorMessage()
    {
        var controller = CreateController(new StubPresetService { DeleteResult = false });

        IActionResult result = await controller.Delete(999, CancellationToken.None);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(PresetsController.Index), redirect.ActionName);
        Assert.True(controller.TempData.ContainsKey("ErrorMessage"));
    }

    private static PresetsController CreateController(IPresetService presetService)
    {
        var httpContext = new DefaultHttpContext();
        return new PresetsController(presetService)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, new EmptyTempDataProvider())
        };
    }

    private sealed class EmptyTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private sealed class StubPresetService : IPresetService
    {
        public IReadOnlyList<PresetSummaryViewModel> Presets { get; set; } = [];
        public PresetDiffViewModel? DiffResult { get; set; }
        public bool DeleteResult { get; set; } = true;

        public Task<PresetSummaryViewModel> SavePresetAsync(SavePresetRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PresetSummaryViewModel
            {
                Id = 1,
                Name = request.Name,
                SelectedComponentPaths = request.SelectedComponentPaths
            });

        public Task<IReadOnlyList<PresetSummaryViewModel>> GetPresetsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Presets);

        public Task<PresetSummaryViewModel?> GetPresetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Presets.FirstOrDefault(p => p.Id == id));

        public Task<bool> DeletePresetAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(DeleteResult);

        public Task<PresetDiffViewModel?> CompareWithRecommendationAsync(int presetId, WizardRequestViewModel? overrideRequest = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(DiffResult);
    }
}
