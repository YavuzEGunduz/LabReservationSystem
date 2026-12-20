using LabReservationSystem.Web.Data;
using LabReservationSystem.Web.Models;
using LabReservationSystem.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LabReservationSystem.Web.Controllers;

[Authorize(Roles = "Admin,LabManager")]
public class ReportsController : Controller
{
    private readonly ApplicationDbContext _context;

    public ReportsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(DateTime? startDate, DateTime? endDate)
    {
        var reportStart = (startDate ?? DateTime.Today.AddDays(-30)).Date;
        var reportEnd = (endDate ?? DateTime.Today).Date;

        if (reportEnd < reportStart)
        {
            reportEnd = reportStart;
        }

        var rangeEnd = reportEnd.AddDays(1);

        var reservations = await _context.Reservations
            .Include(reservation => reservation.Equipment)
            .Where(reservation => reservation.StartTime < rangeEnd && reservation.EndTime > reportStart)
            .ToListAsync();

        var normalRequests = reservations
            .Where(reservation => !reservation.RecurringReservationSeriesId.HasValue)
            .ToList();

        var acceptedStatuses = new[]
        {
            ReservationStatus.Approved,
            ReservationStatus.Completed,
            ReservationStatus.NoShow,
            ReservationStatus.ExcusedNoShow
        };

        var acceptedCount = normalRequests.Count(reservation => acceptedStatuses.Contains(reservation.Status));

        //Rezerve edilen saate kabul edilen her kayıt girer, gerçekleşene sadece tamamlananlar.
        var reservedReservations = reservations
            .Where(reservation => acceptedStatuses.Contains(reservation.Status))
            .ToList();

        var model = new ReportViewModel
        {
            StartDate = reportStart,
            EndDate = reportEnd,
            TotalRequests = normalRequests.Count,
            ApprovedCount = normalRequests.Count(reservation => reservation.Status == ReservationStatus.Approved),
            RejectedCount = normalRequests.Count(reservation => reservation.Status == ReservationStatus.Rejected),
            WaitlistedCount = normalRequests.Count(reservation => reservation.Status == ReservationStatus.Waitlisted),
            CompletedCount = normalRequests.Count(reservation => reservation.Status == ReservationStatus.Completed),
            NoShowCount = normalRequests.Count(reservation => reservation.Status == ReservationStatus.NoShow),
            FulfillmentRate = normalRequests.Count == 0 ? 0 : decimal.Round(acceptedCount * 100m / normalRequests.Count, 2),
            SystemCancelledCount = normalRequests.Count(reservation => reservation.Status == ReservationStatus.Cancelled && reservation.IsSystemCancelled),
            UserCancelledCount = normalRequests.Count(reservation => reservation.Status == ReservationStatus.Cancelled && !reservation.IsSystemCancelled),
            ReservedDeviceHours = reservedReservations.Sum(GetDeviceHours),
            CompletedDeviceHours = reservedReservations.Where(reservation => reservation.Status == ReservationStatus.Completed).Sum(GetDeviceHours),
            NoShowDeviceHours = reservedReservations.Where(reservation => reservation.Status == ReservationStatus.NoShow || reservation.Status == ReservationStatus.ExcusedNoShow).Sum(GetDeviceHours),
            EquipmentUsage = reservedReservations
                .GroupBy(reservation => reservation.Equipment.Name)
                .Select(group => new EquipmentReportItem
                {
                    EquipmentName = group.Key,
                    ReservationCount = group.Count(),
                    ReservedDeviceHours = group.Sum(GetDeviceHours),
                    CompletedDeviceHours = group.Where(reservation => reservation.Status == ReservationStatus.Completed).Sum(GetDeviceHours)
                })
                .OrderByDescending(item => item.ReservedDeviceHours)
                .ToList()
        };

        return View(model);
    }

    private static decimal GetDeviceHours(Reservation reservation)
    {
        return reservation.RequestedUnitCount * (decimal)(reservation.EndTime - reservation.StartTime).TotalHours;
    }
}