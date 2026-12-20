using LabReservationSystem.Web.Data;
using LabReservationSystem.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace LabReservationSystem.Web.Services;

//Onaylanan rezervasyona o saatte boşta olan fiziksel cihazları verir.
public class EquipmentUnitAssignmentService
{
    private readonly ApplicationDbContext _context;

    public EquipmentUnitAssignmentService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task AssignAsync(int equipmentId, List<Reservation> reservations)
    {
        if (reservations.Count == 0)
        {
            return;
        }

        var units = await GetActiveUnitsAsync(equipmentId);
        var approvedReservations = await GetApprovedReservationsAsync(
            equipmentId,
            reservations.Min(reservation => reservation.StartTime),
            reservations.Max(reservation => reservation.EndTime));

        foreach (var reservation in reservations)
        {
            var availableUnits = GetAvailableUnits(reservation, units, approvedReservations);

            if (availableUnits.Count < reservation.RequestedUnitCount)
            {
                continue;
            }

            foreach (var unit in availableUnits.Take(reservation.RequestedUnitCount))
            {
                reservation.AssignedUnits.Add(unit);
            }

            if (!approvedReservations.Contains(reservation))
            {
                approvedReservations.Add(reservation);
            }
        }
    }

    //Bu özellik gelmeden önce onaylanmış rezervasyonlara da cihaz atar.
    public async Task AssignMissingUnitsAsync()
    {
        var now = DateTime.Now;
        var reservations = await _context.Reservations
            .Include(reservation => reservation.AssignedUnits)
            .Where(reservation => reservation.Status == ReservationStatus.Approved &&
                                  reservation.EndTime > now &&
                                  !reservation.AssignedUnits.Any())
            .OrderBy(reservation => reservation.DecisionAt ?? reservation.CreatedAt)
            .ToListAsync();

        foreach (var group in reservations.GroupBy(reservation => reservation.EquipmentId))
        {
            await AssignAsync(group.Key, group.ToList());
        }

        await _context.SaveChangesAsync();
    }

    public async Task<List<EquipmentUnit>> GetActiveUnitsAsync(int equipmentId)
    {
        return await _context.EquipmentUnits
            .Where(unit => unit.EquipmentId == equipmentId && unit.Status == EquipmentStatus.Active)
            .OrderBy(unit => unit.AssetCode)
            .ToListAsync();
    }

    public async Task<List<Reservation>> GetApprovedReservationsAsync(int equipmentId, DateTime startTime, DateTime endTime)
    {
        return await _context.Reservations
            .Include(reservation => reservation.AssignedUnits)
            .Where(reservation => reservation.EquipmentId == equipmentId &&
                                  reservation.Status == ReservationStatus.Approved &&
                                  reservation.StartTime < endTime &&
                                  reservation.EndTime > startTime)
            .ToListAsync();
    }

    public static List<EquipmentUnit> GetAvailableUnits(
        Reservation reservation,
        List<EquipmentUnit> units,
        List<Reservation> approvedReservations)
    {
        var usedUnitIds = approvedReservations
            .Where(approved => approved != reservation &&
                               approved.StartTime < reservation.EndTime &&
                               approved.EndTime > reservation.StartTime)
            .SelectMany(approved => approved.AssignedUnits)
            .Select(unit => unit.Id)
            .ToHashSet();

        return units.Where(unit => !usedUnitIds.Contains(unit.Id)).ToList();
    }
}
