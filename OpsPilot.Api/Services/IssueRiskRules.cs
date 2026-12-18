namespace OpsPilot.Api.Services;
public static class IssueRules
{
    public static readonly string[] Statuses = ["Open", "In Progress", "Resolved", "Closed"];
    public static string[] Allowed(string current, bool manage, bool develop, bool verify)
    {
        var next = new HashSet<string> { current };
        if (manage)
        {
            if (current == "Open") next.UnionWith(["In Progress", "Closed"]);
            if (current == "In Progress") next.UnionWith(["Open", "Resolved", "Closed"]);
            if (current == "Resolved") next.UnionWith(["Open", "Closed"]);
        }
        if (develop)
        {
            if (current == "Open") next.Add("In Progress");
            if (current == "In Progress") next.Add("Resolved");
            if (current == "Resolved") next.Add("In Progress");
        }
        if (verify && current == "Resolved") next.UnionWith(["Open", "Closed"]);
        return next.ToArray();
    }
}
public static class RiskRules
{
    public static readonly string[] Statuses = ["Open", "Mitigating", "Accepted", "Closed"];
    public sealed record Level(string Name, int Min, int Max);
    public static readonly Level[] Levels = [new("Low", 1, 4), new("Moderate", 5, 9), new("High", 10, 16), new("Critical", 17, 25)];
    public static string LevelFor(int score) => Levels.Single(l => score >= l.Min && score <= l.Max).Name;
    public static string[] Allowed(string current, bool manage, bool owner)
    {
        var next = new HashSet<string> { current };
        if ((manage || owner) && current == "Open") next.Add("Mitigating");
        if ((manage || owner) && current == "Mitigating") next.Add("Open");
        if (manage)
        {
            if (current is "Open" or "Mitigating") next.Add("Accepted");
            if (current == "Accepted") next.Add("Open");
            if (current != "Closed") next.Add("Closed");
        }
        return next.ToArray();
    }
    public static object Scale => new { min = 1, max = 5, formula = "probability * impact", levels = Levels,
        probabilityLabels = new[] { "Rare", "Unlikely", "Possible", "Likely", "Almost certain" },
        impactLabels = new[] { "Negligible", "Minor", "Moderate", "Major", "Severe" } };
}
