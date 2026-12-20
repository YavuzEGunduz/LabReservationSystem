using LabReservationSystem.Web.Models;
using LabReservationSystem.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LabReservationSystem.Web.Controllers;

[Authorize(Roles = "Admin")]
public class UserManagementController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;

    private static readonly List<string> AllowedRoles =
    [
        "Student",
        "Faculty",
        "LabManager",
        "Admin"
    ];

    public UserManagementController(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var users = await _userManager.Users
            .OrderBy(user => user.FullName)
            .ToListAsync();

        var model = new UserManagementViewModel();

        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);

            model.Users.Add(new UserListItemViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                StudentNumber = user.StudentNumber,
                Role = roles.FirstOrDefault() ?? "Rol Atanmamış",
                NoShowCount = user.NoShowCount,
                IsLocked = user.LockoutEnd.HasValue &&
                    user.LockoutEnd > DateTimeOffset.UtcNow
            });
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> EditRole(string id)
    {
        var user = await _userManager.FindByIdAsync(id);

        if (user is null)
        {
            return NotFound();
        }

        var roles = await _userManager.GetRolesAsync(user);

        var model = new UserRoleViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            SelectedRole = roles.FirstOrDefault() ?? string.Empty,
            Roles = AllowedRoles
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditRole(UserRoleViewModel model)
    {
        if (!AllowedRoles.Contains(model.SelectedRole))
        {
            ModelState.AddModelError(
                nameof(model.SelectedRole),
                "Geçerli bir rol seçilmelidir.");
        }

        var user = await _userManager.FindByIdAsync(model.Id);

        if (user is null)
        {
            return NotFound();
        }

        if (user.Id == _userManager.GetUserId(User) &&
            model.SelectedRole != "Admin")
        {
            ModelState.AddModelError(
                nameof(model.SelectedRole),
                "Kendi Admin rolünüzü kaldıramazsınız.");
        }

        if (!ModelState.IsValid)
        {
            model.FullName = user.FullName;
            model.Email = user.Email ?? string.Empty;
            model.Roles = AllowedRoles;

            return View(model);
        }

        var currentRoles = await _userManager.GetRolesAsync(user);

        if (currentRoles.Count > 0)
        {
            await _userManager.RemoveFromRolesAsync(user, currentRoles);
        }

        var result = await _userManager.AddToRoleAsync(
            user,
            model.SelectedRole);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            model.FullName = user.FullName;
            model.Email = user.Email ?? string.Empty;
            model.Roles = AllowedRoles;

            return View(model);
        }

        TempData["SuccessMessage"] = "Kullanıcı rolü güncellendi.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLock(string id)
    {
        var user = await _userManager.FindByIdAsync(id);

        if (user is null)
        {
            return NotFound();
        }

        if (user.Id == _userManager.GetUserId(User))
        {
            TempData["ErrorMessage"] =
                "Kendi hesabınızı pasifleştiremezsiniz.";

            return RedirectToAction(nameof(Index));
        }

        var isLocked = user.LockoutEnd.HasValue &&
            user.LockoutEnd > DateTimeOffset.UtcNow;

        await _userManager.SetLockoutEnabledAsync(user, true);
        await _userManager.SetLockoutEndDateAsync(
            user,
            isLocked ? null : DateTimeOffset.MaxValue);

        TempData["SuccessMessage"] = isLocked
            ? "Kullanıcı hesabı aktifleştirildi."
            : "Kullanıcı hesabı pasifleştirildi.";

        return RedirectToAction(nameof(Index));
    }
}