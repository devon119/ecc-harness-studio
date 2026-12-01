using System.ComponentModel.DataAnnotations;
using ECCSELECTION.Web.Models.Enums;

namespace ECCSELECTION.Web.ViewModels;

public class PresetSummaryViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string ProjectType { get; set; } = "Web";
    public string ProjectLifecycle { get; set; } = "Greenfield";
    public string ArchStyle { get; set; } = "MVC";
    public List<string> TechStacks { get; set; } = new();
    public List<string> SdlcRoles { get; set; } = new();
    public List<string> SelectedComponentPaths { get; set; } = new();
    public HarnessAssemblyOptionsViewModel? AssemblyOptions { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public class SavePresetRequest
{
    [Required(ErrorMessage = "請輸入 Preset 名稱")]
    [StringLength(120, ErrorMessage = "Preset 名稱最多 120 字元")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "說明最多 500 字元")]
    public string? Description { get; set; }

    [Required]
    public WizardRequestViewModel WizardRequest { get; set; } = new();

    public List<string> SelectedComponentPaths { get; set; } = new();
}

public class PresetDiffViewModel
{
    public PresetSummaryViewModel Preset { get; set; } = new();
    public WizardRequestViewModel LatestRequest { get; set; } = new();
    public List<PresetDiffItemViewModel> OnlyInPreset { get; set; } = new();
    public List<PresetDiffItemViewModel> OnlyInLatest { get; set; } = new();
    public List<PresetDiffItemViewModel> InBoth { get; set; } = new();
    public DateTime ComparedAtUtc { get; set; }
}

public class PresetDiffItemViewModel
{
    public string Path { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public ComponentType ComponentType { get; set; }
    public bool IsActive { get; set; } = true;
    public string PresetStatusNote { get; set; } = string.Empty;
    public int? LatestScore { get; set; }
    public string SummaryZh { get; set; } = string.Empty;
}
