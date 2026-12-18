using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
namespace OpsPilot.Api.Models;
public sealed class IssueItem
{
    public int Id { get; set; }
    public int ProjectItemId { get; set; }
    public ProjectItem Project { get; set; } = null!;
    public int? WorkTaskId { get; set; }
    public WorkTask? WorkTask { get; set; }
    [Required, MaxLength(160)] public string Title { get; set; } = string.Empty;
    [MaxLength(1000)] public string Description { get; set; } = string.Empty;
    [Required, MaxLength(20)] public string Category { get; set; } = "Bug";
    [Required, MaxLength(20)] public string Severity { get; set; } = "Medium";
    [Required, MaxLength(20)] public string Priority { get; set; } = "Medium";
    [Required, MaxLength(20)] public string Status { get; set; } = "Open";
    public string? AssigneeId { get; set; }
    public IdentityUser? Assignee { get; set; }
    public string ReporterId { get; set; } = string.Empty;
    public IdentityUser Reporter { get; set; } = null!;
    public DateOnly? TargetResolutionDate { get; set; }
    [MaxLength(2000)] public string ResolutionNotes { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}
public sealed class RiskItem
{
    public int Id { get; set; }
    public int ProjectItemId { get; set; }
    public ProjectItem Project { get; set; } = null!;
    public int? WorkTaskId { get; set; }
    public WorkTask? WorkTask { get; set; }
    [Required, MaxLength(160)] public string Title { get; set; } = string.Empty;
    [MaxLength(1000)] public string Description { get; set; } = string.Empty;
    [Range(1, 5)] public int Probability { get; set; } = 1;
    [Range(1, 5)] public int Impact { get; set; } = 1;
    public int Score { get; private set; }
    public string OwnerId { get; set; } = string.Empty;
    public IdentityUser Owner { get; set; } = null!;
    public string CreatedByUserId { get; set; } = string.Empty;
    public IdentityUser CreatedByUser { get; set; } = null!;
    [MaxLength(2000)] public string MitigationPlan { get; set; } = string.Empty;
    [MaxLength(2000)] public string ContingencyPlan { get; set; } = string.Empty;
    [MaxLength(2000)] public string ClosureNotes { get; set; } = string.Empty;
    [Required, MaxLength(20)] public string Status { get; set; } = "Open";
    public DateOnly? ReviewDate { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAtUtc { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}
