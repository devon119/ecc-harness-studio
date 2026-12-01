using ECCSELECTION.Web.ViewModels;

namespace ECCSELECTION.Web.Services.Interfaces;

public interface IPresetService
{
    Task<PresetSummaryViewModel> SavePresetAsync(
        SavePresetRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PresetSummaryViewModel>> GetPresetsAsync(
        CancellationToken cancellationToken = default);

    Task<PresetSummaryViewModel?> GetPresetByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<bool> DeletePresetAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<PresetDiffViewModel?> CompareWithRecommendationAsync(
        int presetId,
        WizardRequestViewModel? overrideRequest = null,
        CancellationToken cancellationToken = default);
}
