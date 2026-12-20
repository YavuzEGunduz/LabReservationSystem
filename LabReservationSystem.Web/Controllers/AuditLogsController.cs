using LabReservationSystem.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LabReservationSystem.Web.Controllers;

[Authorize(Roles = "Admin")]
public class AuditLogsController : Controller
{
    private const int PageSize = 50;

    private readonly ApplicationDbContext _context;

    public AuditLogsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(string? search, int pageNumber = 1)
    {
        var logs = _context.AuditLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var searchText = search.Trim();
            logs = logs.Where(log => log.UserEmail.Contains(searchText) || log.RecordName.Contains(searchText));
        }

        var pageCount = Math.Max(1, (int)Math.Ceiling(await logs.CountAsync() / (double)PageSize));
        var currentPage = Math.Clamp(pageNumber, 1, pageCount);

        ViewBag.Search = search;
        ViewBag.CurrentPage = currentPage;
        ViewBag.PageCount = pageCount;

        return View(await logs
            .OrderByDescending(log => log.CreatedAt)
            .ThenByDescending(log => log.Id)
            .Skip((currentPage - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync());
    }
}
