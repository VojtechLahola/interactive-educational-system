using Microsoft.AspNetCore.Identity;

namespace EduSystem.Web.Data;

public class ApplicationUser : IdentityUser
{
    [PersonalData]
    public string DisplayName { get; set; } = "";
}
