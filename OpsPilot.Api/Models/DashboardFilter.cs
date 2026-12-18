using System.ComponentModel.DataAnnotations;
namespace OpsPilot.Api.Models;
public sealed class DashboardFilter
{
    [Range(1,int.MaxValue)] public int? ProjectId { get; set; }
    [MaxLength(80)] public string? Search { get; set; }
    [Range(1,90)] public int WindowDays { get; set; } = 30;
}
