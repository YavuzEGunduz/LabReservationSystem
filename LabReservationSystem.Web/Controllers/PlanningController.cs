using LabReservationSystem.Web.Data;
using LabReservationSystem.Web.Models;
using LabReservationSystem.Web.Services;
using LabReservationSystem.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace LabReservationSystem.Web.Controllers;

[Authorize(Roles = "Admin,LabManager")]
public class PlanningController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ReservationPlanner _planner;

    public PlanningController(ApplicationDbContext context, ReservationPlanner planner)
    {
        _context = context;
        _planner = planner;
    }

    public async Task<IActionResult> Index(int? equipmentId, DateTime? date)
    {
        var equipmentOptions = await _context.Equipment
            .Where(equipment => equipment.Status == EquipmentStatus.Active)
            .OrderBy(equipment => equipment.Name)
            .ToListAsync();

        if (!equipmentId.HasValue && equipmentOptions.Count > 0)
        {
            equipmentId = equipmentOptions[0].Id;
        }

        ViewData["EquipmentId"] = new SelectList(equipmentOptions, "Id", "Name", equipmentId);

        if (!equipmentId.HasValue)
        {
            return View(new ReservationPlanViewModel());
        }

        var equipment = await _context.Equipment
            .Include(equipment => equipment.Units)
            .FirstOrDefaultAsync(equipment => equipment.Id == equipmentId.Value);

        if (equipment == null)
        {
            return NotFound();
        }

        var selectedDate = (date ?? DateTime.Today).Date;
        var dayEnd = selectedDate.AddDays(1);

        var requests = await _context.Reservations
            .Include(reservation => reservation.User)
            .Where(reservation => reservation.EquipmentId == equipment.Id && reservation.Status == ReservationStatus.Pending && reservation.StartTime < dayEnd && reservation.EndTime > selectedDate && !reservation.RecurringReservationSeriesId.HasValue)
            .OrderBy(reservation => reservation.StartTime)
            .ToListAsync();

        var approvedReservations = await _context.Reservations
            .Where(reservation => reservation.EquipmentId == equipment.Id && reservation.Status == ReservationStatus.Approved && reservation.StartTime < dayEnd && reservation.EndTime > selectedDate)
            .ToListAsync();

        var requestUserIds = requests.Select(request => request.UserId).Distinct().ToList();
        var userApprovedReservations = await _context.Reservations
            .Where(reservation => requestUserIds.Contains(reservation.UserId) &&
                                  reservation.Status == ReservationStatus.Approved &&
                                  reservation.StartTime < dayEnd &&
                                  reservation.EndTime > selectedDate)
            .ToListAsync();

        var maintenancePeriods = await _context.MaintenancePeriods
            .Where(period => period.EquipmentId == equipment.Id && !period.IsCancelled && period.StartTime < dayEnd && period.EndTime > selectedDate)
            .ToListAsync();

        var availableRequests = requests
            .Where(request => !maintenancePeriods.Any(period => request.StartTime < period.EndTime && request.EndTime > period.StartTime))
            .ToList();

        var activeUnitCount = equipment.Units.Count(unit => unit.Status == EquipmentStatus.Active);
        var firstComeResult = _planner.CreateFirstComePlan(availableRequests, approvedReservations, activeUnitCount, userApprovedReservations);
        var priorityResult = _planner.CreatePriorityPlan(availableRequests, approvedReservations, activeUnitCount, userApprovedReservations);
        var orToolsResult = _planner.CreateOrToolsPlan(availableRequests, approvedReservations, activeUnitCount, userApprovedReservations);

        var model = new ReservationPlanViewModel
        {
            EquipmentId = equipment.Id,
            EquipmentName = equipment.Name,
            Date = selectedDate,
            ActiveUnitCount = activeUnitCount,
            Results = new List<PlanResult>
            {
                firstComeResult,
                priorityResult,
                orToolsResult
            }
        };

        foreach (var request in requests)
        {
            var hasMaintenance = maintenancePeriods.Any(period => request.StartTime < period.EndTime && request.EndTime > period.StartTime);
            var isCritical = request.Deadline.HasValue && (request.Deadline.Value.Date - DateTime.Today).Days <= 1;
            var isRecommended = orToolsResult.SelectedIds.Contains(request.Id);
            string reason;

            if (hasMaintenance)
            {
                reason = "Bakım aralığıyla çakıştığı için önerilmedi.";
            }
            else if (isRecommended && isCritical)
            {
                reason = "Kritik teslim tarihine sahip olduğu ve kapasiteye uygun olduğu için önerildi.";
            }
            else if (isRecommended && request.CompensationSourceReservationId.HasValue)
            {
                reason = "Sistem kaynaklı iptal telafisi bulunduğu ve kapasiteye uygun olduğu için önerildi.";
            }
            else if (isRecommended)
            {
                reason = "Öncelik puanı ve kapasite kullanımına göre önerildi.";
            }
            else
            {
                reason = "Kapasite veya daha yüksek öncelikli talepler nedeniyle önerilmedi.";
            }

            model.Requests.Add(new RequestPlanItem
            {
                Reservation = request,
                IsCritical = isCritical,
                HasCompensation = request.CompensationSourceReservationId.HasValue,
                IsRecommended = isRecommended,
                Reason = reason
            });
        }

        return View(model);
    }
}
