using LabReservationSystem.Web.Data;
using LabReservationSystem.Web.Models;
using LabReservationSystem.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace LabReservationSystem.Web.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            if (!User.IsInRole("Admin") && !User.IsInRole("LabManager"))
            {
                return View();
            }

            var now = DateTime.Now;
            var today = now.Date;
            var tomorrow = today.AddDays(1);
            var attendanceCutoff = now.AddHours(-24);

            var singleReservations = _context.Reservations
                .Where(reservation => !reservation.RecurringReservationSeriesId.HasValue);
            var pendingReservations = singleReservations
                .Where(reservation => reservation.Status == ReservationStatus.Pending && reservation.StartTime > now);
            var pendingExcuses = singleReservations
                .Where(reservation => reservation.Status == ReservationStatus.NoShow && reservation.ExcuseStatus == ExcuseStatus.Pending);

            var model = new DashboardViewModel
            {
                PendingCount = await pendingReservations.CountAsync(),
                AttendanceCount = await singleReservations.CountAsync(reservation =>
                    reservation.Status == ReservationStatus.Approved &&
                    reservation.EndTime <= now &&
                    reservation.EndTime > attendanceCutoff),
                PendingExcuseCount = await pendingExcuses.CountAsync(),
                WaitlistedCount = await singleReservations.CountAsync(reservation =>
                    reservation.Status == ReservationStatus.Waitlisted && reservation.StartTime > now),
                PendingSeriesCount = await _context.RecurringReservationSeries.CountAsync(series =>
                    series.Status == ReservationStatus.Pending),
                ActiveUnitCount = await _context.EquipmentUnits.CountAsync(unit => unit.Status == EquipmentStatus.Active),
                UnavailableUnitCount = await _context.EquipmentUnits.CountAsync(unit => unit.Status != EquipmentStatus.Active),
                PendingReservations = await pendingReservations
                    .Include(reservation => reservation.Equipment)
                    .Include(reservation => reservation.User)
                    .OrderBy(reservation => reservation.StartTime)
                    .Take(5)
                    .ToListAsync(),
                PendingExcuses = await pendingExcuses
                    .Include(reservation => reservation.Equipment)
                    .Include(reservation => reservation.User)
                    .OrderBy(reservation => reservation.ExcuseSubmittedAt)
                    .Take(5)
                    .ToListAsync(),
                TodayReservations = await _context.Reservations
                    .Include(reservation => reservation.Equipment)
                    .Include(reservation => reservation.User)
                    .Include(reservation => reservation.AssignedUnits)
                    .Where(reservation => reservation.Status == ReservationStatus.Approved &&
                                          reservation.StartTime < tomorrow &&
                                          reservation.EndTime > today)
                    .OrderBy(reservation => reservation.StartTime)
                    .Take(20)
                    .ToListAsync(),
                TodayMaintenancePeriods = await _context.MaintenancePeriods
                    .Include(period => period.Equipment)
                    .Where(period => !period.IsCancelled && period.StartTime < tomorrow && period.EndTime > today)
                    .OrderBy(period => period.StartTime)
                    .ToListAsync()
            };

            return View(model);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
