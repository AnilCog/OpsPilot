using System.ComponentModel.DataAnnotations;
namespace OpsPilot.Api.Models;
public class GovernanceReviewRequest
{
    [Range(1,int.MaxValue)] public int ProjectItemId { get; set; }
    [Required, MaxLength(160)] public string Title { get; set; } = "";
    [MaxLength(2000)] public string? Description { get; set; }
    public DateOnly? ScheduledDate { get; set; }
    public DateOnly? ReviewDate { get; set; }
    [Required, MaxLength(450)] public string OwnerId { get; set; } = "";
    [Required, MaxLength(50)] public string[] ParticipantIds { get; set; } = [];
    [Required, RegularExpression("^(Draft|Scheduled|In Progress|Completed|Cancelled)$")] public string Status { get; set; } = "Draft";
}
public sealed class GovernanceReviewUpdate : GovernanceReviewRequest
{
    [Required, MinLength(8), MaxLength(8)] public byte[] RowVersion { get; set; } = [];
}
public class GovernanceLinks
{
    [Range(1,int.MaxValue)] public int? WorkTaskId { get; set; }
    [Range(1,int.MaxValue)] public int? IssueItemId { get; set; }
    [Range(1,int.MaxValue)] public int? RiskItemId { get; set; }
    [Required, MinLength(8), MaxLength(8)] public byte[] ReviewRowVersion { get; set; } = [];
}
public sealed class GovernanceDecisionRequest : GovernanceLinks
{
    [Required, MaxLength(2000)] public string DecisionText { get; set; } = "";
    [Required, MaxLength(2000)] public string Rationale { get; set; } = "";
}
public class GovernanceActionRequest : GovernanceLinks
{
    [Required, MaxLength(1000)] public string Description { get; set; } = "";
    [Required, MaxLength(450)] public string OwnerId { get; set; } = "";
    [Required] public DateOnly? DueDate { get; set; }
    [Required, RegularExpression("^(Open|In Progress|Completed|Cancelled)$")] public string Status { get; set; } = "Open";
    [MaxLength(2000)] public string? CompletionDetails { get; set; }
}
public sealed class GovernanceActionUpdate : GovernanceActionRequest
{
    [Required, MinLength(8), MaxLength(8)] public byte[] RowVersion { get; set; } = [];
}
