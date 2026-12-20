using LabReservationSystem.Web.Data;
using LabReservationSystem.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LabReservationSystem.Web.ViewComponents;

public class NotificationNavViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public NotificationNavViewComponent(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = _userManager.GetUserId(HttpContext.User);

        if (userId == null)
        {
            return View(0);
        }

        var unreadCount = await _context.Notifications
            .CountAsync(notification => notification.UserId == userId && !notification.IsRead);

        return View(unreadCount);
    }
}
