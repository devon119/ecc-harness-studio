using System.ComponentModel.DataAnnotations;

namespace ECCSELECTION.Web.Models;

public class ProjectPreset
{
    public int Id { get; set; }

    [Required]
    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [Required]
    [MaxLength(32)]
    public string ProjectType { get; set; } = "Web";

    [Required]
    [MaxLength(32)]
    public string ProjectLifecycle { get; set; } = "Greenfield";

    [Required]
    [MaxLength(32)]
    public string ArchStyle { get; set; } = "MVC";

    [Required]
    public string TechStacksJson { get; set; } = "[]";

    [Required]
    public string SdlcRolesJson { get; set; } = "[]";

    [Required]
    public string SelectedComponentPathsJson { get; set; } = "[]";

    public string? AssemblyOptionsJson { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
