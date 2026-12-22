using EduSystem.Web.Data;
using Microsoft.AspNetCore.Identity;

namespace EduSystem.Web.Services;

/// <summary>
/// Stands in for a real mail server. During development it writes the link to the console,
/// everywhere else it only warns that no email was sent.
/// </summary>
public class LogEmailSender(ILogger<LogEmailSender> logger, IHostEnvironment environment)
    : IEmailSender<ApplicationUser>
{
    public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink) =>
        Write("Email confirmation", confirmationLink);

    public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink) =>
        Write("Password reset", resetLink);

    public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) =>
        Write("Password reset", resetCode);

    private Task Write(string subject, string content)
    {
        if (environment.IsDevelopment())
        {
            logger.LogInformation("{Subject}: {Content}", subject, content);
        }
        else
        {
            logger.LogWarning("{Subject} was not sent, because no mail server is set up.", subject);
        }

        return Task.CompletedTask;
    }
}
