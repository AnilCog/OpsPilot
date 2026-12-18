using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
namespace OpsPilot.Api.Models;
public sealed class GovernanceReview
{
    public int Id { get; set; }
    public int ProjectItemId { get; set; }
    public ProjectItem Project { get; set; } = null!;
    [Required, MaxLength(160)] public string Title { get; set; } = "";
    [MaxLength(2000)] public string Description { get; set; } = "";
    public DateOnly? ScheduledDate { get; set; }
    public DateOnly? ReviewDate { get; set; }
    [Required, MaxLength(450)] public string OwnerId { get; set; } = "";
    public IdentityUser Owner { get; set; } = null!;
    [Required, MaxLength(450)] public string CreatedByUserId { get; set; } = "";
    public IdentityUser CreatedByUser { get; set; } = null!;
    [Required, MaxLength(20)] public string Status { get; set; } = "Draft";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public List<GovernanceParticipant> Participants { get; set; } = [];
    public List<GovernanceDecision> Decisions { get; set; } = [];
    public List<GovernanceAction> Actions { get; set; } = [];
    public List<GovernanceHistory> History { get; set; } = [];
}
public sealed class GovernanceParticipant
{
    public int GovernanceReviewId { get; set; }
    public GovernanceReview Review { get; set; } = null!;
    [MaxLength(450)] public string UserId { get; set; } = "";
    public IdentityUser User { get; set; } = null!;
}
public sealed class GovernanceDecision
{
    public int Id { get; set; }
    public int GovernanceReviewId { get; set; }
    public GovernanceReview Review { get; set; } = null!;
    [Required, MaxLength(2000)] public string DecisionText { get; set; } = "";
    [Required, MaxLength(2000)] public string Rationale { get; set; } = "";
    [Required, MaxLength(450)] public string DecisionMakerId { get; set; } = "";
    public IdentityUser DecisionMaker { get; set; } = null!;
    public DateTime DecidedAtUtc { get; set; } = DateTime.UtcNow;
    public int? WorkTaskId { get; set; }
    public WorkTask? WorkTask { get; set; }
    public int? IssueItemId { get; set; }
    public IssueItem? Issue { get; set; }
    public int? RiskItemId { get; set; }
    public RiskItem? Risk { get; set; }
}
public sealed class GovernanceAction
{
    public int Id { get; set; }
    public int GovernanceReviewId { get; set; }
    public GovernanceReview Review { get; set; } = null!;
    [Required, MaxLength(1000)] public string Description { get; set; } = "";
    [Required, MaxLength(450)] public string OwnerId { get; set; } = "";
    public IdentityUser Owner { get; set; } = null!;
    public DateOnly DueDate { get; set; }
    [Required, MaxLength(20)] public string Status { get; set; } = "Open";
    [MaxLength(2000)] public string CompletionDetails { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public int? WorkTaskId { get; set; }
    public WorkTask? WorkTask { get; set; }
    public int? IssueItemId { get; set; }
    public IssueItem? Issue { get; set; }
    public int? RiskItemId { get; set; }
    public RiskItem? Risk { get; set; }
}
public sealed class GovernanceHistory
{
    public int Id { get; set; }
    public int GovernanceReviewId { get; set; }
    public GovernanceReview Review { get; set; } = null!;
    [Required, MaxLength(450)] public string ActorId { get; set; } = "";
    public IdentityUser Actor { get; set; } = null!;
    [MaxLength(256)] public string ActorEmail { get; set; } = "";
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    [MaxLength(40)] public string Action { get; set; } = "";
    [MaxLength(20)] public string RecordType { get; set; } = "";
    public int RecordId { get; set; }
    public string? BeforeJson { get; set; }
    public string AfterJson { get; set; } = "";
}
