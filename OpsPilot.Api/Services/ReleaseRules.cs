namespace OpsPilot.Api.Services;
public static class ReleaseRules
{
    public static readonly string[] Statuses = ["Draft","Pending Approval","Approved","Rejected","Released","Cancelled"];
    public static bool Terminal(string state) => state is "Released" or "Cancelled";
    public static bool Https(string value) => Uri.TryCreate(value,UriKind.Absolute,out var uri) && uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo);
    public static string[] Evidence(string value) => value.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
    public static bool ValidEvidence(string? value) => string.IsNullOrWhiteSpace(value) || Evidence(value).Length is >0 and <=5 && Evidence(value).All(Https);
}
