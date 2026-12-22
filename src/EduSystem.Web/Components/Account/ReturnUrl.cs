namespace EduSystem.Web.Components.Account;

public static class ReturnUrl
{
    public static string Sanitize(string? url) =>
        url is ['/', ..] and not ['/', '/' or '\\', ..] && !url.Any(char.IsControl) ? url : "/learn";
}
