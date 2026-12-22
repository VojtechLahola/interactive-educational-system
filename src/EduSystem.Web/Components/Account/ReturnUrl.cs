namespace EduSystem.Web.Components.Account;

public static class ReturnUrl
{
    /// <summary>Allows only addresses inside this app, so a link cannot send the user elsewhere after sign in.</summary>
    public static string Sanitize(string? url) =>
        url is ['/', ..] and not ['/', '/' or '\\', ..] && !url.Any(char.IsControl) ? url : "/learn";
}
