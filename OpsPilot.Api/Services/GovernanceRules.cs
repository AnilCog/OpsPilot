namespace OpsPilot.Api.Services;
public static class GovernanceRules
{
    public static readonly string[] ReviewStatuses = ["Draft", "Scheduled", "In Progress", "Completed", "Cancelled"];
    public static readonly string[] ActionStatuses = ["Open", "In Progress", "Completed", "Cancelled"];
    public static bool Terminal(string status) => status is "Completed" or "Cancelled";
    public static string[] ReviewNext(string current) => current switch {
        "Draft" => [current,"Scheduled","Cancelled"], "Scheduled" => [current,"In Progress","Cancelled"],
        "In Progress" => [current,"Completed","Cancelled"], _ => [current] };
    public static string[] ActionNext(string current, bool manage) => Terminal(current) ? [current]
        : new[] {current, current == "Open" ? "In Progress" : "Open", "Completed"}.Concat(manage ? ["Cancelled"] : Array.Empty<string>()).ToArray();
}
