using Microsoft.AspNetCore.Identity;
using LabReservationSystem.Web.Models;

namespace LabReservationSystem.Web.Data;

// Uygulamada kullanılacak kullanıcı rollerini veritabanına ekler.
public static class IdentitySeeder
{
    public static async Task SeedRolesAsync(
        IServiceProvider serviceProvider)
    {
        var roleManager = serviceProvider
            .GetRequiredService<RoleManager<IdentityRole>>();

        string[] roleNames =
        {
            "Student",
            "Faculty",
            "LabManager",
            "Admin"
        };

        foreach (var roleName in roleNames)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(
                    new IdentityRole(roleName));
            }
        }
    }

    public static async Task AssignRoleAsync(
        IServiceProvider serviceProvider,
        string email,
        string roleName)
    {
        var userManager = serviceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = await userManager.FindByEmailAsync(email);

        if (user is not null &&
            !await userManager.IsInRoleAsync(user, roleName))
        {
            await userManager.AddToRoleAsync(user, roleName);
        }
    }
}