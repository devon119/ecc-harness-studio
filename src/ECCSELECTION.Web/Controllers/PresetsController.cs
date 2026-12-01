using ECCSELECTION.Web.Services.Interfaces;
using ECCSELECTION.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace ECCSELECTION.Web.Controllers;

public class PresetsController : Controller
{
    private readonly IPresetService _presetService;

    public PresetsController(IPresetService presetService)
    {
        _presetService = presetService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var presets = await _presetService.GetPresetsAsync(cancellationToken);
        return View(presets);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(SavePresetRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));
            TempData["ErrorMessage"] = firstError ?? "儲存 Preset 失敗，請確認名稱與欄位格式。";
            return RedirectToAction(nameof(Index));
        }

        var saved = await _presetService.SavePresetAsync(request, cancellationToken);
        TempData["SuccessMessage"] = $"已儲存專案配置「{saved.Name}」（共 {saved.SelectedComponentPaths.Count} 個元件）。";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Diff(int id, CancellationToken cancellationToken)
    {
        var diff = await _presetService.CompareWithRecommendationAsync(id, null, cancellationToken);
        if (diff is null)
        {
            return NotFound();
        }

        return View(diff);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await _presetService.DeletePresetAsync(id, cancellationToken);
        if (deleted)
        {
            TempData["SuccessMessage"] = "已刪除專案配置。";
        }
        else
        {
            TempData["ErrorMessage"] = "找不到指定的專案配置。";
        }

        return RedirectToAction(nameof(Index));
    }
}
