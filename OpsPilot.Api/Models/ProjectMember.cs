using Microsoft.AspNetCore.Identity;
namespace OpsPilot.Api.Models;
public sealed class ProjectMember
{
    public int ProjectItemId { get; set; }
    public ProjectItem Project { get; set; } = null!;
    public string UserId { get; set; } = string.Empty;
    public IdentityUser User { get; set; } = null!;
    public bool CanManage { get; set; }
    public DateTime JoinedAtUtc { get; set; } = DateTime.UtcNow;
}
