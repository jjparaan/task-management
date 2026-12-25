using Microsoft.AspNetCore.Identity;

namespace TaskManagement.Infrastructure.Identity;

public class AppUser : IdentityUser
{
    public string FullName { get; set; } = "";

    /// <summary>A deactivated account cannot sign in and its sessions end at once; its history is kept.</summary>
    public bool IsActive { get; set; } = true;
}
