using LabReservationSystem.Web.Data;
using LabReservationSystem.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LabReservationSystem.Web.Controllers;

[Authorize(Roles = "Admin")]
public class PriorityController : Controller
{
    private readonly ApplicationDbContext _context;

    public PriorityController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var settings = await _context.PrioritySettings.FirstOrDefaultAsync() ?? new PrioritySettings();
        return View(settings);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(PrioritySettings settings)
    {
        ModelState.Remove(nameof(PrioritySettings.RowVersion));

        if (!ModelState.IsValid)
        {
            return View(settings);
        }

        var currentSettings = await _context.PrioritySettings.FirstOrDefaultAsync();

        if (currentSettings == null)
        {
            settings.UpdatedAt = DateTime.UtcNow;
            _context.PrioritySettings.Add(settings);
        }
        else
        {
            currentSettings.ThesisWeight = settings.ThesisWeight;
            currentSettings.GraduationProjectWeight = settings.GraduationProjectWeight;
            currentSettings.RecurringCourseWeight = settings.RecurringCourseWeight;
            currentSettings.ResearchWeight = settings.ResearchWeight;
            currentSettings.CourseProjectWeight = settings.CourseProjectWeight;
            currentSettings.PersonalStudyWeight = settings.PersonalStudyWeight;
            currentSettings.DeadlineProximityWeight = settings.DeadlineProximityWeight;
            currentSettings.LowUsageWeight = settings.LowUsageWeight;
            currentSettings.NoShowPenalty = settings.NoShowPenalty;
            currentSettings.LateCancellationPenalty = settings.LateCancellationPenalty;
            currentSettings.UpdatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Öncelik ayarları güncellendi.";
        return RedirectToAction(nameof(Index));
    }
}