using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace OpsPilot.Api.Models;

public class WorkTask
{
    public int Id { get; set; }

    public int ProjectItemId { get; set; }

    public ProjectItem? Project { get; set; }

    [Required]
    [MaxLength(160)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string Status { get; set; } = "To Do";

    [Required]
    [MaxLength(20)]
    public string Priority { get; set; } = "Medium";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? CreatedByUserId { get; set; }
    public IdentityUser? CreatedByUser { get; set; }
    public string? AssigneeId { get; set; }
    public IdentityUser? Assignee { get; set; }
    public DateOnly? DueDate { get; set; }
    [MaxLength(2000)] public string TestingNotes { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsArchived { get; set; }
    public DateTime? ArchivedAtUtc { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}
