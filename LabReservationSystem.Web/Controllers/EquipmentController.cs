
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LabReservationSystem.Web.Models;
using LabReservationSystem.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Rendering;
using LabReservationSystem.Web.ViewModels;

[Authorize]
public class EquipmentController : Controller
{
    private readonly ApplicationDbContext _context;

    public EquipmentController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET: EQUIPMENTS
    public async Task<IActionResult> Index()
    {
        var equipmentItems = await _context.Equipment
            .Include(equipment => equipment.Laboratory)
            .Where(equipment => equipment.Status == EquipmentStatus.Active)
            .OrderBy(equipment => equipment.Name)
            
            .ToListAsync();

        return View(equipmentItems);
    }

    // GET: EQUIPMENTS/Details/5
    public async Task<IActionResult> Details(int? id, DateTime? date, int? durationMinutes, int? requestedUnitCount, bool showUnavailable = false)
    {
        if (id == null)
        {
            return NotFound();
        }

        var equipment = await _context.Equipment
            .Include(equipment => equipment.Laboratory)
            .Include(equipment => equipment.Units)
            .FirstOrDefaultAsync(equipment => equipment.Id == id);


        if (equipment == null)
        {
            return NotFound();
        }

        var selectedDate = date?.Date ?? DateTime.Today;
        var selectedDuration = durationMinutes ?? Math.Min(60, equipment.MaxReservationMinutes);

        if (selectedDuration < 30 || selectedDuration > equipment.MaxReservationMinutes || selectedDuration % 30 != 0)
        {
            selectedDuration = 30;
        }

        var activeUnitCount = equipment.Units.Count(unit => unit.Status == EquipmentStatus.Active);
        var selectedUnitCount = requestedUnitCount ?? 1;

        if (selectedUnitCount < 1)
        {
            selectedUnitCount = 1;
        }

        var dayStart = selectedDate.Date;
        var dayEnd = dayStart.AddDays(1);

        var approvedReservations = await _context.Reservations
            .Where(reservation => reservation.EquipmentId == equipment.Id && reservation.Status == ReservationStatus.Approved && reservation.StartTime < dayEnd && reservation.EndTime > dayStart)
            .ToListAsync();

        var maintenancePeriods = await _context.MaintenancePeriods
            .Where(period => period.EquipmentId == equipment.Id && !period.IsCancelled && period.StartTime < dayEnd && period.EndTime > dayStart)
            .ToListAsync();

        var slots = new List<AvailabilitySlotViewModel>();
        var openingTime = selectedDate.AddHours(8);
        var closingTime = selectedDate.AddHours(20);

        for (var slotStart = openingTime; slotStart < closingTime; slotStart = slotStart.AddMinutes(30))
        {
            var slotEnd = slotStart.AddMinutes(selectedDuration);
            var status = AvailabilitySlotStatus.Available;

            if (slotStart <= DateTime.Now || slotEnd > closingTime || equipment.Status != EquipmentStatus.Active || activeUnitCount == 0 || selectedUnitCount > activeUnitCount)
            {
                status = AvailabilitySlotStatus.Unavailable;
            }
            else if (maintenancePeriods.Any(period => period.StartTime < slotEnd && period.EndTime > slotStart))
            {
                status = AvailabilitySlotStatus.Maintenance;
            }
            else
            {
                var reservedUnitCount = approvedReservations
                    .Where(reservation => reservation.StartTime < slotEnd && reservation.EndTime > slotStart)
                    .Sum(reservation => reservation.RequestedUnitCount);

                if (reservedUnitCount + selectedUnitCount > activeUnitCount)
                {
                    status = AvailabilitySlotStatus.Reserved;
                }
            }

            slots.Add(new AvailabilitySlotViewModel
            {
                StartTime = slotStart,
                EndTime = slotEnd,
                Status = status
            });
        }

        var viewModel = new EquipmentDetailsViewModel
        {
            Equipment = equipment,
            SelectedDate = selectedDate,
            SelectedDurationMinutes = selectedDuration,
            RequestedUnitCount = selectedUnitCount,
            ActiveUnitCount = activeUnitCount,
            ShowUnavailable = showUnavailable,
            Slots = slots
        };

        return View(viewModel);
    }

    [Authorize(Roles = "Admin,LabManager")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddUnits(int equipmentId, string codePrefix, int unitCount)
    {
        var equipment = await _context.Equipment.FindAsync(equipmentId);

        if (equipment == null)
        {
            return NotFound();
        }

        codePrefix = codePrefix?.Trim().ToUpperInvariant() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(codePrefix) || codePrefix.Length > 40)
        {
            TempData["UnitError"] = "Kod öneki boş olamaz ve 40 karakteri aşamaz.";
            return RedirectToAction(nameof(Details), new { id = equipmentId });
        }

        if (unitCount < 1 || unitCount > 100)
        {
            TempData["UnitError"] = "Tek seferde 1 ile 100 arasında cihaz eklenebilir.";
            return RedirectToAction(nameof(Details), new { id = equipmentId });
        }

        var existingCodes = await _context.EquipmentUnits
            .Select(unit => unit.AssetCode)
            .ToListAsync();

        var usedCodes = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        var units = new List<EquipmentUnit>();
        var number = 1;

        while (units.Count < unitCount)
        {
            var assetCode = $"{codePrefix}-{number:00}";

            if (!usedCodes.Contains(assetCode))
            {
                units.Add(new EquipmentUnit
                {
                    AssetCode = assetCode,
                    Status = EquipmentStatus.Active,
                    EquipmentId = equipmentId
                });

                usedCodes.Add(assetCode);
            }

            number++;
        }

        _context.EquipmentUnits.AddRange(units);
        await _context.SaveChangesAsync();

        TempData["UnitSuccess"] = $"{unitCount} fiziksel cihaz eklendi.";
        return RedirectToAction(nameof(Details), new { id = equipmentId });
    }

    [Authorize(Roles = "Admin,LabManager")]
    public async Task<IActionResult> EditUnit(int? id)
    {
        if (!id.HasValue)
        {
            return NotFound();
        }

        var unit = await _context.EquipmentUnits
            .Include(unit => unit.Equipment)
                .ThenInclude(equipment => equipment.Laboratory)
            .FirstOrDefaultAsync(unit => unit.Id == id);

        if (unit == null)
        {
            return NotFound();
        }

        return View(unit);
    }

    [Authorize(Roles = "Admin,LabManager")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditUnit(int id, string assetCode, string? serialNumber, EquipmentStatus status, string? notes)
    {
        var unit = await _context.EquipmentUnits.FindAsync(id);

        if (unit == null)
        {
            return NotFound();
        }

        assetCode = assetCode?.Trim().ToUpperInvariant() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(assetCode) || assetCode.Length > 50)
        {
            TempData["UnitError"] = "Envanter kodu boş olamaz ve 50 karakteri aşamaz.";
            return RedirectToAction(nameof(Details), new { id = unit.EquipmentId });
        }

        var codeExists = await _context.EquipmentUnits
            .AnyAsync(existing => existing.Id != unit.Id && existing.AssetCode == assetCode);

        if (codeExists)
        {
            TempData["UnitError"] = "Bu envanter kodu başka bir fiziksel cihazda kullanılıyor.";
            return RedirectToAction(nameof(Details), new { id = unit.EquipmentId });
        }

        unit.AssetCode = assetCode;
        unit.SerialNumber = string.IsNullOrWhiteSpace(serialNumber) ? null : serialNumber.Trim();
        unit.Status = status;
        unit.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        await _context.SaveChangesAsync();

        TempData["UnitSuccess"] = "Fiziksel cihaz bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id = unit.EquipmentId });
    }

    // GET: EQUIPMENTS/Create
    [Authorize(Roles = "Admin,LabManager")]
    public async Task<IActionResult> Create(int? laboratoryId)
    {
        if (!laboratoryId.HasValue)
        {
            return RedirectToAction("Index", "Laboratories");
        }

        var laboratory = await _context.Laboratories
            .Include(laboratory => laboratory.Building)
            .FirstOrDefaultAsync(laboratory => laboratory.Id == laboratoryId && laboratory.IsActive);

        if (laboratory == null)
        {
            return NotFound();
        }

        ViewData["LaboratoryName"] = laboratory.Building == null
            ? laboratory.Name
            : laboratory.Building.Code + " - " + laboratory.Name;

        return View(new Equipment
        {
            LaboratoryId = laboratory.Id
        });
    }

    // POST: EQUIPMENTS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Id,Name,Code,Description,Capacity,MaxReservationMinutes,WeeklyUserQuotaHours,Status,LaboratoryId")] Equipment equipment, int initialUnitCount)
    {

        ModelState.Remove(nameof(Equipment.Laboratory));

        equipment.Code = equipment.Code?.Trim().ToUpperInvariant() ?? string.Empty;

        if (initialUnitCount < 1 || initialUnitCount > 100)
        {
            ModelState.AddModelError("initialUnitCount", "İlk cihaz adedi 1 ile 100 arasında olmalıdır.");
        }

        if (ModelState.IsValid)
        {
            for (var number = 1; number <= initialUnitCount; number++)
            {
                equipment.Units.Add(new EquipmentUnit
                {
                    AssetCode = $"{equipment.Code}-{number:00}",
                    Status = EquipmentStatus.Active
                });
            }
            _context.Add(equipment);
            await _context.SaveChangesAsync();
            return RedirectToAction("Details", "Laboratories", new { id = equipment.LaboratoryId });
        }

        var laboratory = await _context.Laboratories
            .Include(laboratory => laboratory.Building)
            .FirstOrDefaultAsync(laboratory => laboratory.Id == equipment.LaboratoryId);

        if (laboratory == null)
        {
            return NotFound();
        }

        ViewData["LaboratoryName"] = laboratory.Building == null
            ? laboratory.Name
            : laboratory.Building.Code + " - " + laboratory.Name;

        return View(equipment);


    }

    // GET: EQUIPMENTS/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var equipment = await _context.Equipment.FindAsync(id);

        if (equipment is null)
        {
            return NotFound();
        }

        ViewData["LaboratoryId"] = new SelectList(
            _context.Laboratories
                .Where(laboratory => laboratory.IsActive)
                .OrderBy(laboratory => laboratory.Name),
            "Id",
            "Name",
            equipment.LaboratoryId);

        return View(equipment);
    }

    // POST: EQUIPMENTS/Edit/5
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
      int id,
      [Bind("Id,Name,Code,Description,Capacity,MaxReservationMinutes,WeeklyUserQuotaHours,Status,LaboratoryId")]
    Equipment equipment)
    {
        if (id != equipment.Id)
        {
            return NotFound();
        }

        ModelState.Remove(nameof(Equipment.Laboratory));

        if (ModelState.IsValid)
        {
            try
            {
                _context.Update(equipment);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!EquipmentExists(equipment.Id))
                {
                    return NotFound();
                }

                throw;
            }

            return RedirectToAction(nameof(Index));
        }

        ViewData["LaboratoryId"] = new SelectList(
            _context.Laboratories
                .Where(laboratory => laboratory.IsActive)
                .OrderBy(laboratory => laboratory.Name),
            "Id",
            "Name",
            equipment.LaboratoryId);

        return View(equipment);
    }

    // GET: EQUIPMENTS/Delete/5
    [Authorize(Roles = "Admin,LabManager")]
    public async Task<IActionResult> Delete(int? id)
    {
        if (!id.HasValue)
        {
            return NotFound();
        }

        var equipment = await _context.Equipment
            .Include(equipment => equipment.Laboratory)
            .Include(equipment => equipment.Units)
            .FirstOrDefaultAsync(equipment => equipment.Id == id);

        if (equipment == null)
        {
            return NotFound();
        }

        var hasHistory = await _context.Reservations.AnyAsync(reservation => reservation.EquipmentId == equipment.Id)
            || await _context.MaintenancePeriods.AnyAsync(period => period.EquipmentId == equipment.Id)
            || await _context.RecurringReservationSeries.AnyAsync(series => series.EquipmentId == equipment.Id);

        ViewData["HasHistory"] = hasHistory;
        return View(equipment);
    }

    // POST: EQUIPMENTS/Delete/5
    [Authorize(Roles = "Admin,LabManager")]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var equipment = await _context.Equipment
            .Include(equipment => equipment.Units)
            .FirstOrDefaultAsync(equipment => equipment.Id == id);

        if (equipment == null)
        {
            return NotFound();
        }

        var hasHistory = await _context.Reservations.AnyAsync(reservation => reservation.EquipmentId == equipment.Id)
            || await _context.MaintenancePeriods.AnyAsync(period => period.EquipmentId == equipment.Id)
            || await _context.RecurringReservationSeries.AnyAsync(series => series.EquipmentId == equipment.Id);

        if (hasHistory)
        {
            TempData["UnitError"] = "Rezervasyon veya bakım geçmişi bulunan cihaz grubu silinemez. Cihazı hizmet dışı bırakabilirsiniz.";
            return RedirectToAction(nameof(Details), new { id = equipment.Id });
        }

        var laboratoryId = equipment.LaboratoryId;

        _context.EquipmentUnits.RemoveRange(equipment.Units);
        _context.Equipment.Remove(equipment);
        await _context.SaveChangesAsync();

        return RedirectToAction("Details", "Laboratories", new { id = laboratoryId });
    }

    private bool EquipmentExists(int? id)
    {
        return _context.Equipment.Any(equipment => equipment.Id == id);
    }
}
