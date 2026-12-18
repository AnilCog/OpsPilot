using System.ComponentModel.DataAnnotations;
namespace OpsPilot.Api.Models;
public static class TaskRules
{
    public static readonly string[] Statuses = ["To Do", "In Progress", "Ready for Test", "Testing", "Done"];
    public static readonly string[] Priorities = ["Low", "Medium", "High", "Critical"];
    public static string[] AllowedStatuses(string current, bool manage, bool develop, bool test)
    {
        if (manage) return Statuses;
        var allowed = new HashSet<string> { current };
        if (develop)
        {
            if (current == "To Do") allowed.Add("In Progress");
            if (current == "In Progress") { allowed.Add("To Do"); allowed.Add("Ready for Test"); }
            if (current == "Ready for Test") allowed.Add("In Progress");
        }
        if (test)
        {
            if (current == "Ready for Test") allowed.Add("Testing");
            if (current == "Testing") { allowed.Add("Done"); allowed.Add("In Progress"); }
        }
        return allowed.ToArray();
    }
}
public class TaskWriteRequest
{
    [Range(1, int.MaxValue)] public int ProjectItemId { get; set; }
    [Required, MaxLength(160)] public string Title { get; set; } = string.Empty;
    [MaxLength(1000)] public string? Description { get; set; }
    [Required, RegularExpression("^(To Do|In Progress|Ready for Test|Testing|Done)$")] public string Status { get; set; } = "To Do";
    [Required, RegularExpression("^(Low|Medium|High|Critical)$")] public string Priority { get; set; } = "Medium";
    [MaxLength(450)] public string? AssigneeId { get; set; }
    public DateOnly? DueDate { get; set; }
    [MaxLength(2000)] public string? TestingNotes { get; set; }
}
public sealed class TaskUpdateRequest : TaskWriteRequest
{
    [Required, MinLength(8), MaxLength(8)] public byte[] RowVersion { get; set; } = [];
}
public sealed class ArchiveTaskRequest
{
    [Required, MinLength(8), MaxLength(8)] public byte[] RowVersion { get; set; } = [];
}
