using System.ComponentModel.DataAnnotations;
namespace OpsPilot.Api.Models;
public class IssueWriteRequest
{
    [Range(1, int.MaxValue)] public int ProjectItemId { get; set; }
    [Range(1, int.MaxValue)] public int? WorkTaskId { get; set; }
    [Required, MaxLength(160)] public string Title { get; set; } = string.Empty;
    [MaxLength(1000)] public string? Description { get; set; }
    [Required, RegularExpression("^(Bug|Incident|Improvement|Other)$")] public string Category { get; set; } = "Bug";
    [Required, RegularExpression("^(Low|Medium|High|Critical)$")] public string Severity { get; set; } = "Medium";
    [Required, RegularExpression("^(Low|Medium|High|Critical)$")] public string Priority { get; set; } = "Medium";
    [Required, RegularExpression("^(Open|In Progress|Resolved|Closed)$")] public string Status { get; set; } = "Open";
    [MaxLength(450)] public string? AssigneeId { get; set; }
    public DateOnly? TargetResolutionDate { get; set; }
    [MaxLength(2000)] public string? ResolutionNotes { get; set; }
}
public sealed class IssueUpdateRequest : IssueWriteRequest
{
    [Required, MinLength(8), MaxLength(8)] public byte[] RowVersion { get; set; } = [];
}
public class RiskWriteRequest
{
    [Range(1, int.MaxValue)] public int ProjectItemId { get; set; }
    [Range(1, int.MaxValue)] public int? WorkTaskId { get; set; }
    [Required, MaxLength(160)] public string Title { get; set; } = string.Empty;
    [MaxLength(1000)] public string? Description { get; set; }
    [Range(1, 5)] public int Probability { get; set; } = 1;
    [Range(1, 5)] public int Impact { get; set; } = 1;
    [Required, MaxLength(450)] public string OwnerId { get; set; } = string.Empty;
    [MaxLength(2000)] public string? MitigationPlan { get; set; }
    [MaxLength(2000)] public string? ContingencyPlan { get; set; }
    [MaxLength(2000)] public string? ClosureNotes { get; set; }
    [Required, RegularExpression("^(Open|Mitigating|Accepted|Closed)$")] public string Status { get; set; } = "Open";
    public DateOnly? ReviewDate { get; set; }
}
public sealed class RiskUpdateRequest : RiskWriteRequest
{
    [Required, MinLength(8), MaxLength(8)] public byte[] RowVersion { get; set; } = [];
}
