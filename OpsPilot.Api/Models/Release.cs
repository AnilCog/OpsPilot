using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
namespace OpsPilot.Api.Models;
public sealed class ReleaseRecord
{
    public int Id { get; set; }
    public int ProjectItemId { get; set; }
    public ProjectItem Project { get; set; } = null!;
    [Required, MaxLength(160)] public string Name { get; set; } = "";
    [Required, MaxLength(80)] public string Version { get; set; } = "";
    [MaxLength(2000)] public string Description { get; set; } = "";
    [Required, MaxLength(450)] public string OwnerId { get; set; } = "";
    public IdentityUser Owner { get; set; } = null!;
    public DateOnly PlannedDate { get; set; }
    [MaxLength(4000)] public string ReleaseNotes { get; set; } = "";
    [MaxLength(2000)] public string TestingEvidence { get; set; } = "";
    [MaxLength(2000)] public string EvidenceLinks { get; set; } = "";
    [Required, MaxLength(20)] public string Status { get; set; } = "Draft";
    [Required, MaxLength(450)] public string CreatedByUserId { get; set; } = "";
    public IdentityUser CreatedByUser { get; set; } = null!;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public int ApprovalRound { get; set; }
    [MaxLength(450)] public string? RequestedByUserId { get; set; }
    public IdentityUser? RequestedByUser { get; set; }
    public DateTime? RequestedAtUtc { get; set; }
    [MaxLength(64)] public string? ReadinessFingerprint { get; set; }
    public DateTime? ReleasedAtUtc { get; set; }
    [MaxLength(500)] public string DeploymentReference { get; set; } = "";
    [MaxLength(2000)] public string DeploymentNotes { get; set; } = "";
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public List<ReleaseTask> Tasks { get; set; } = [];
    public List<ReleaseIssue> Issues { get; set; } = [];
    public List<ReleaseRisk> Risks { get; set; } = [];
    public List<ReleaseApproval> Approvals { get; set; } = [];
    public List<ReleaseHistory> History { get; set; } = [];
}
public sealed class ReleaseTask
{
    public int ReleaseRecordId { get; set; }
    public ReleaseRecord Release { get; set; } = null!;
    public int WorkTaskId { get; set; }
    public WorkTask Task { get; set; } = null!;
}
public sealed class ReleaseIssue
{
    public int ReleaseRecordId { get; set; }
    public ReleaseRecord Release { get; set; } = null!;
    public int IssueItemId { get; set; }
    public IssueItem Issue { get; set; } = null!;
}
public sealed class ReleaseRisk
{
    public int ReleaseRecordId { get; set; }
    public ReleaseRecord Release { get; set; } = null!;
    public int RiskItemId { get; set; }
    public RiskItem Risk { get; set; } = null!;
}
public sealed class ReleaseApproval
{
    public int Id { get; set; }
    public int ReleaseRecordId { get; set; }
    public ReleaseRecord Release { get; set; } = null!;
    public int Round { get; set; }
    [Required, MaxLength(20)] public string Slot { get; set; } = "";
    [Required, MaxLength(450)] public string ApproverId { get; set; } = "";
    public IdentityUser Approver { get; set; } = null!;
    [Required, MaxLength(20)] public string Status { get; set; } = "Pending";
    [Required, MaxLength(450)] public string RequestedByUserId { get; set; } = "";
    public IdentityUser RequestedByUser { get; set; } = null!;
    public DateTime RequestedAtUtc { get; set; } = DateTime.UtcNow;
    [MaxLength(450)] public string? DecidedByUserId { get; set; }
    public IdentityUser? DecidedByUser { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
    [MaxLength(2000)] public string Comment { get; set; } = "";
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}
public sealed class ReleaseHistory
{
    public int Id { get; set; }
    public int ReleaseRecordId { get; set; }
    public ReleaseRecord Release { get; set; } = null!;
    [Required, MaxLength(450)] public string ActorId { get; set; } = "";
    public IdentityUser Actor { get; set; } = null!;
    [MaxLength(256)] public string ActorEmail { get; set; } = "";
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    [MaxLength(40)] public string Action { get; set; } = "";
    [MaxLength(20)] public string RecordType { get; set; } = "Release";
    public int RecordId { get; set; }
    [MaxLength(2000)] public string Comment { get; set; } = "";
    public string? BeforeJson { get; set; }
    public string AfterJson { get; set; } = "";
}
