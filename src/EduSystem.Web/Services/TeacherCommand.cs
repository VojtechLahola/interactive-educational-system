using EduSystem.Web.Data;
using Microsoft.AspNetCore.Identity;

namespace EduSystem.Web.Services;

public class TeacherCommand(UserManager<ApplicationUser> users, TextWriter output)
{
    private const string Make = "make-teacher";
    private const string Remove = "remove-teacher";

    public static bool IsIn(string[] args) => args is [Make or Remove, ..];

    public async Task<bool> RunAsync(string[] args)
    {
        if (args is not [var command, var email])
        {
            output.WriteLine($"Use: {Make} student@example.com or {Remove} student@example.com");
            return false;
        }

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            output.WriteLine($"There is no account with the email {email}. Create it in the app first.");
            return false;
        }

        var shouldTeach = command == Make;
        if (user.IsTeacher == shouldTeach)
        {
            output.WriteLine(shouldTeach ? $"{email} is already a teacher." : $"{email} is not a teacher.");
            return true;
        }

        user.IsTeacher = shouldTeach;
        // The new stamp signs the user out, so an old cookie cannot keep the old role. It also saves the user.
        var result = await users.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
        {
            output.WriteLine($"The account was not changed. {string.Join(" ", result.Errors.Select(e => e.Description))}");
            return false;
        }

        output.WriteLine(shouldTeach
            ? $"{email} is now a teacher. They have to sign in again to see the Teacher page."
            : $"{email} is no longer a teacher. They will be signed out within a minute.");
        return true;
    }
}
