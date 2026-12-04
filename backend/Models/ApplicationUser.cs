using Microsoft.AspNetCore.Identity;

namespace TaskManagement.Api.Models;

public class ApplicationUser : IdentityUser
{
    public bool IsDeleted { get; set; } = false;
}
