using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace EduSystem.Web.Services;

public static class UserExtensions
{
    public static async Task<string> GetUserIdAsync(this Task<AuthenticationState> authentication) =>
        (await authentication).User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("The user is not signed in.");
}
