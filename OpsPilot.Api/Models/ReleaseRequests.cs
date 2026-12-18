using System.ComponentModel.DataAnnotations;
namespace OpsPilot.Api.Models;
public class ReleaseWriteRequest
{
    [Range(1,int.MaxValue)] public int ProjectItemId { get; set; }
    [Required, MaxLength(160)] public string Name { get; set; } = "";
    [Required, RegularExpression("^[a-zA-Z0-9][a-zA-Z0-9._+\\-]{0,79}$")] public string Version { get; set; } = "";
    [MaxLength(2000)] public string? Description { get; set; }
    [Required, MaxLength(450)] public string OwnerId { get; set; } = "";
    [Required] public DateOnly? PlannedDate { get; set; }
    [MaxLength(4000)] public string? ReleaseNotes { get; set; }
    [MaxLength(2000)] public string? TestingEvidence { get; set; }
    [MaxLength(2000)] public string? EvidenceLinks { get; set; }
    [Required, MaxLength(100)] public int[] TaskIds { get; set; } = [];
    [Required, MaxLength(100)] public int[] IssueIds { get; set; } = [];
    [Required, MaxLength(100)] public int[] RiskIds { get; set; } = [];
}
public sealed class ReleaseUpdateRequest : ReleaseWriteRequest
{
    [Required, MinLength(8), MaxLength(8)] public byte[] RowVersion { get; set; } = [];
}
public class ReleaseVersionRequest
{
    [Required, MinLength(8), MaxLength(8)] public byte[] RowVersion { get; set; } = [];
}
public sealed class RequestReleaseApproval : ReleaseVersionRequest
{
    [Required, MaxLength(450)] public string TesterId { get; set; } = "";
    [Required, MaxLength(450)] public string ManagerId { get; set; } = "";
}
public class ReleaseCommand : ReleaseVersionRequest
{
    [Required, MaxLength(2000)] public string Comment { get; set; } = "";
}
public sealed class ReleaseDecisionRequest : ReleaseCommand
{
    [Required, MinLength(8), MaxLength(8)] public byte[] ApprovalRowVersion { get; set; } = [];
    [Required, RegularExpression("^(Approved|Rejected)$")] public string Decision { get; set; } = "";
}
public sealed class RecordReleaseRequest : ReleaseCommand
{
    [Required, MaxLength(500)] public string DeploymentReference { get; set; } = "";
}
