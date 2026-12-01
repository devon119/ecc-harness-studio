using System.Text.Json;
using ECCSELECTION.Web.Data;
using ECCSELECTION.Web.Models;
using ECCSELECTION.Web.Models.Enums;
using ECCSELECTION.Web.Services.Interfaces;
using ECCSELECTION.Web.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ECCSELECTION.Web.Services;

public class PresetService : IPresetService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly AppDbContext _dbContext;
    private readonly IRecommendationService _recommendationService;
    private readonly ILogger<PresetService> _logger;

    public PresetService(
        AppDbContext dbContext,
        IRecommendationService recommendationService,
        ILogger<PresetService> logger)
    {
        _dbContext = dbContext;
        _recommendationService = recommendationService;
        _logger = logger;
    }

    public async Task<PresetSummaryViewModel> SavePresetAsync(
        SavePresetRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new ArgumentException("Preset 名稱不可為空。", nameof(request));
        }

        var wizardRequest = request.WizardRequest ?? new WizardRequestViewModel();
        var cleanPaths = (request.SelectedComponentPaths ?? [])
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var cleanStacks = (wizardRequest.TechStacks ?? [])
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var cleanRoles = (wizardRequest.SdlcRoles ?? [])
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var now = DateTime.UtcNow;
        var entity = new ProjectPreset
        {
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            ProjectType = string.IsNullOrWhiteSpace(wizardRequest.ProjectType) ? "Web" : wizardRequest.ProjectType.Trim(),
            ProjectLifecycle = string.IsNullOrWhiteSpace(wizardRequest.ProjectLifecycle) ? "Greenfield" : wizardRequest.ProjectLifecycle.Trim(),
            ArchStyle = string.IsNullOrWhiteSpace(wizardRequest.ArchStyle) ? "MVC" : wizardRequest.ArchStyle.Trim(),
            TechStacksJson = JsonSerializer.Serialize(cleanStacks, JsonOptions),
            SdlcRolesJson = JsonSerializer.Serialize(cleanRoles, JsonOptions),
            SelectedComponentPathsJson = JsonSerializer.Serialize(cleanPaths, JsonOptions),
            AssemblyOptionsJson = wizardRequest.AssemblyOptions is null
                ? null
                : JsonSerializer.Serialize(wizardRequest.AssemblyOptions, JsonOptions),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _dbContext.ProjectPresets.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapToSummary(entity);
    }

    public async Task<IReadOnlyList<PresetSummaryViewModel>> GetPresetsAsync(
        CancellationToken cancellationToken = default)
    {
        var entities = await _dbContext.ProjectPresets
            .AsNoTracking()
            .OrderByDescending(p => p.UpdatedAtUtc)
            .ThenByDescending(p => p.Id)
            .ToListAsync(cancellationToken);

        return entities.Select(MapToSummary).ToList();
    }

    public async Task<PresetSummaryViewModel?> GetPresetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.ProjectPresets
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        return entity is null ? null : MapToSummary(entity);
    }

    public async Task<bool> DeletePresetAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.ProjectPresets
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (entity is null)
        {
            return false;
        }

        _dbContext.ProjectPresets.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<PresetDiffViewModel?> CompareWithRecommendationAsync(
        int presetId,
        WizardRequestViewModel? overrideRequest = null,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.ProjectPresets
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == presetId, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        var summary = MapToSummary(entity);
        var effectiveRequest = overrideRequest ?? BuildWizardRequest(summary);
        var recommendation = await _recommendationService.RecommendAsync(effectiveRequest, cancellationToken);

        var latestByPath = recommendation.Suites
            .SelectMany(s => s.AllItems)
            .GroupBy(i => i.Path, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Score).First(), StringComparer.OrdinalIgnoreCase);

        var presetPaths = summary.SelectedComponentPaths
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var presetPathSet = presetPaths.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var dbPresetComponents = presetPaths.Count == 0
            ? new Dictionary<string, EccComponent>(StringComparer.OrdinalIgnoreCase)
            : await _dbContext.EccComponents
                .AsNoTracking()
                .Where(c => presetPaths.Contains(c.Path))
                .ToDictionaryAsync(c => c.Path, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var onlyInPreset = new List<PresetDiffItemViewModel>();
        var inBoth = new List<PresetDiffItemViewModel>();

        foreach (var path in presetPaths)
        {
            if (latestByPath.TryGetValue(path, out var latestItem))
            {
                inBoth.Add(new PresetDiffItemViewModel
                {
                    Path = latestItem.Path,
                    Name = latestItem.Name,
                    ComponentType = latestItem.ComponentType,
                    IsActive = true,
                    PresetStatusNote = "歷史與最新推薦皆包含",
                    LatestScore = latestItem.Score,
                    SummaryZh = latestItem.SummaryZh
                });
            }
            else if (dbPresetComponents.TryGetValue(path, out var dbComp))
            {
                onlyInPreset.Add(new PresetDiffItemViewModel
                {
                    Path = dbComp.Path,
                    Name = dbComp.Name,
                    ComponentType = dbComp.ComponentType,
                    IsActive = dbComp.IsActive,
                    PresetStatusNote = dbComp.IsActive ? "最新推薦未包含" : "已下架 (IsActive = false)",
                    LatestScore = null,
                    SummaryZh = dbComp.SummaryZh
                });
            }
            else
            {
                onlyInPreset.Add(new PresetDiffItemViewModel
                {
                    Path = path,
                    Name = Path.GetFileNameWithoutExtension(path),
                    ComponentType = ComponentType.Skill,
                    IsActive = false,
                    PresetStatusNote = "知識庫中已移除",
                    LatestScore = null,
                    SummaryZh = string.Empty
                });
            }
        }

        var onlyInLatest = latestByPath.Values
            .Where(item => !presetPathSet.Contains(item.Path))
            .OrderByDescending(item => item.Score)
            .Select(item => new PresetDiffItemViewModel
            {
                Path = item.Path,
                Name = item.Name,
                ComponentType = item.ComponentType,
                IsActive = true,
                PresetStatusNote = "最新知識庫新增推薦",
                LatestScore = item.Score,
                SummaryZh = item.SummaryZh
            })
            .ToList();

        return new PresetDiffViewModel
        {
            Preset = summary,
            LatestRequest = effectiveRequest,
            OnlyInPreset = onlyInPreset,
            OnlyInLatest = onlyInLatest,
            InBoth = inBoth.OrderByDescending(i => i.LatestScore ?? 0).ToList(),
            ComparedAtUtc = DateTime.UtcNow
        };
    }

    private PresetSummaryViewModel MapToSummary(ProjectPreset entity) => new()
    {
        Id = entity.Id,
        Name = entity.Name,
        Description = entity.Description,
        ProjectType = entity.ProjectType,
        ProjectLifecycle = entity.ProjectLifecycle,
        ArchStyle = entity.ArchStyle,
        TechStacks = DeserializeOrDefault(entity.TechStacksJson, () => new List<string>()),
        SdlcRoles = DeserializeOrDefault(entity.SdlcRolesJson, () => new List<string>()),
        SelectedComponentPaths = DeserializeOrDefault(entity.SelectedComponentPathsJson, () => new List<string>()),
        AssemblyOptions = string.IsNullOrWhiteSpace(entity.AssemblyOptionsJson)
            ? null
            : DeserializeOrDefault<HarnessAssemblyOptionsViewModel?>(entity.AssemblyOptionsJson, () => null),
        CreatedAtUtc = entity.CreatedAtUtc,
        UpdatedAtUtc = entity.UpdatedAtUtc
    };

    private static WizardRequestViewModel BuildWizardRequest(PresetSummaryViewModel summary) => new()
    {
        ProjectType = summary.ProjectType,
        ProjectLifecycle = summary.ProjectLifecycle,
        ArchStyle = summary.ArchStyle,
        TechStacks = summary.TechStacks.ToList(),
        SdlcRoles = summary.SdlcRoles.ToList(),
        AssemblyOptions = summary.AssemblyOptions ?? new HarnessAssemblyOptionsViewModel()
    };

    private T DeserializeOrDefault<T>(string json, Func<T> fallbackFactory)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return fallbackFactory();
        }

        try
        {
            var result = JsonSerializer.Deserialize<T>(json, JsonOptions);
            return result is null ? fallbackFactory() : result;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to deserialize stored ProjectPreset JSON payload.");
            return fallbackFactory();
        }
    }
}
