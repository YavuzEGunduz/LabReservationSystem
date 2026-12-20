using LabReservationSystem.Web.Data;
using LabReservationSystem.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace LabReservationSystem.Web.Services;

public class ReservationDisruptionService
{
    private readonly ApplicationDbContext _context;
    private readonly EquipmentUnitAssignmentService _assignmentService;

    public ReservationDisruptionService(
        ApplicationDbContext context,
        EquipmentUnitAssignmentService assignmentService)
    {
        _context = context;
        _assignmentService = assignmentService;
    }

    public async Task<int> CancelForMaintenanceAsync(
        int equipmentId,
        DateTime startTime,
        DateTime endTime,
        string reason)
    {
        var now = DateTime.Now;
        var reservations = await _context.Reservations
            .Include(reservation => reservation.Equipment)
            .Include(reservation => reservation.WaitlistEntry)
            .Where(reservation =>
                reservation.EquipmentId == equipmentId &&
                reservation.Status == ReservationStatus.Approved &&
                reservation.EndTime > now &&
                reservation.StartTime < endTime &&
                reservation.EndTime > startTime)
            .ToListAsync();

        foreach (var reservation in reservations)
        {
            CancelReservation(reservation, reason);
        }

        return reservations.Count;
    }

    public async Task<int> CancelForEquipmentAsync(int equipmentId, string reason)
    {
        return await CancelForMaintenanceAsync(equipmentId, DateTime.Now, DateTime.MaxValue, reason);
    }

    //Bozulan cihazı alanları boştaki başka cihaza geçirir, boş cihaz yoksa iptal eder.
    public async Task<(int ReplacedCount, int CancelledCount)> ReplaceUnitAsync(EquipmentUnit unavailableUnit, string reason)
    {
        var approvedReservations = await _assignmentService.GetApprovedReservationsAsync(
            unavailableUnit.EquipmentId,
            DateTime.Now,
            DateTime.MaxValue);
        var units = (await _assignmentService.GetActiveUnitsAsync(unavailableUnit.EquipmentId))
            .Where(unit => unit.Id != unavailableUnit.Id)
            .ToList();
        var affectedReservations = approvedReservations
            .Where(reservation => reservation.AssignedUnits.Any(unit => unit.Id == unavailableUnit.Id))
            .OrderBy(reservation => reservation.StartTime)
            .ToList();
        var equipment = await _context.Equipment.FirstAsync(equipment => equipment.Id == unavailableUnit.EquipmentId);
        var replacedCount = 0;

        foreach (var reservation in affectedReservations)
        {
            var replacementUnit = EquipmentUnitAssignmentService
                .GetAvailableUnits(reservation, units, approvedReservations)
                .FirstOrDefault(unit => !reservation.AssignedUnits.Contains(unit));

            if (replacementUnit == null)
            {
                CancelReservation(reservation, reason);
                approvedReservations.Remove(reservation);
                continue;
            }

            reservation.AssignedUnits.Remove(unavailableUnit);
            reservation.AssignedUnits.Add(replacementUnit);
            replacedCount++;

            _context.Notifications.Add(new Notification
            {
                UserId = reservation.UserId,
                ReservationId = reservation.Id,
                Type = NotificationType.ReservationStatusChanged,
                Title = "Ayrılan Cihazınız Değişti",
                Message = Truncate(
                    $"{equipment.Name} cihazı için {reservation.StartTime:dd.MM.yyyy HH:mm} rezervasyonunuzda " +
                    $"{unavailableUnit.AssetCode} yerine {replacementUnit.AssetCode} ayrıldı. Neden: {reason}",
                    1000)
            });
        }

        return (replacedCount, affectedReservations.Count - replacedCount);
    }

    public async Task<int> CountForLaboratoriesAsync(List<int> laboratoryIds)
    {
        return await GetUpcomingReservations(laboratoryIds).CountAsync();
    }

    public async Task<int> CancelForLaboratoriesAsync(List<int> laboratoryIds, string reason)
    {
        var reservations = await GetUpcomingReservations(laboratoryIds)
            .Include(reservation => reservation.Equipment)
            .Include(reservation => reservation.WaitlistEntry)
            .ToListAsync();

        foreach (var reservation in reservations)
        {
            CancelReservation(reservation, reason);
        }

        return reservations.Count;
    }

    private IQueryable<Reservation> GetUpcomingReservations(List<int> laboratoryIds)
    {
        var now = DateTime.Now;

        return _context.Reservations.Where(reservation =>
            laboratoryIds.Contains(reservation.Equipment.LaboratoryId) &&
            reservation.Status == ReservationStatus.Approved &&
            reservation.EndTime > now);
    }

    private void CancelReservation(Reservation reservation, string reason)
    {
        var cleanReason = string.IsNullOrWhiteSpace(reason)
            ? "Cihaz kullanıma kapatıldı."
            : reason.Trim();

        reservation.Status = ReservationStatus.Cancelled;
        reservation.IsSystemCancelled = true;
        reservation.DecisionAt = DateTime.UtcNow;
        reservation.DecisionNote = Truncate("Sistem kaynaklı iptal: " + cleanReason, 500);

        if (reservation.WaitlistEntry is { IsActive: true })
        {
            reservation.WaitlistEntry.IsActive = false;
        }

        _context.Notifications.Add(new Notification
        {
            UserId = reservation.UserId,
            ReservationId = reservation.Id,
            Type = NotificationType.ReservationStatusChanged,
            Title = "Rezervasyon Sistem Tarafından İptal Edildi",
            Message = Truncate(
                $"{reservation.Equipment.Name} cihazı için onaylı rezervasyonunuz iptal edildi. " +
                $"Neden: {cleanReason} Yeni bir saat talep ederken telafi önceliğiniz korunacaktır.",
                1000)
        });
    }

    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
