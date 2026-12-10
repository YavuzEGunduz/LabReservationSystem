using Microsoft.AspNetCore.Identity;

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
}