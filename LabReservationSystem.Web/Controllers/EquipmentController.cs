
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
            .OrderBy(equipment => equipment.Name)
            .ToListAsync();

        return View(equipmentItems);
    }

    // GET: EQUIPMENTS/Details/5
    // GET: EQUIPMENTS/Details/5
    public async Task<IActionResult> Details(int? id, DateTime? date)
    {
        if (id == null)
        {
            return NotFound();
        }

        var equipment = await _context.Equipment
            .Include(equipment => equipment.Laboratory)
            .FirstOrDefaultAsync(equipment => equipment.Id == id);

        if (equipment == null)
        {
            return NotFound();
        }

        var selectedDate = date?.Date ?? DateTime.Today;
        var dayStart = selectedDate.Date;
        var dayEnd = dayStart.AddDays(1);

        var approvedReservations = await _context.Reservations
            .Where(reservation => reservation.EquipmentId == equipment.Id &&
                                  reservation.Status == ReservationStatus.Approved &&
                                  reservation.StartTime < dayEnd &&
                                  reservation.EndTime > dayStart)
            .ToListAsync();

        var maintenancePeriods = await _context.MaintenancePeriods
            .Where(period => period.EquipmentId == equipment.Id &&
                             !period.IsCancelled &&
                             period.StartTime < dayEnd &&
                             period.EndTime > dayStart)
            .ToListAsync();

        var slots = new List<AvailabilitySlotViewModel>();
        var openingTime = selectedDate.AddHours(8);
        var closingTime = selectedDate.AddHours(20);

        for (var slotStart = openingTime; slotStart < closingTime; slotStart = slotStart.AddMinutes(30))
        {
            var slotEnd = slotStart.AddMinutes(30);
            var status = AvailabilitySlotStatus.Available;

            if (slotEnd <= DateTime.Now || equipment.Status != EquipmentStatus.Active)
            {
                status = AvailabilitySlotStatus.Unavailable;
            }
            else if (maintenancePeriods.Any(period => period.StartTime < slotEnd && period.EndTime > slotStart))
            {
                status = AvailabilitySlotStatus.Maintenance;
            }
            else if (approvedReservations.Any(reservation => reservation.StartTime < slotEnd && reservation.EndTime > slotStart))
            {
                status = AvailabilitySlotStatus.Reserved;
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
            Slots = slots
        };

        return View(viewModel);
    }

    [Authorize(Roles = "Admin,LabManager")]
    // GET: EQUIPMENTS/Create
    public IActionResult Create()
    {
        ViewData["LaboratoryId"] = new SelectList(
            _context.Laboratories
                .Where(laboratory => laboratory.IsActive)
                .OrderBy(laboratory => laboratory.Name),
            "Id",
            "Name");

        return View(new Equipment());
    }

    // POST: EQUIPMENTS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Id,Name,Code,Description,Capacity,MaxReservationMinutes,WeeklyUserQuotaHours,Status,LaboratoryId")] Equipment equipment)
    {

        ModelState.Remove(nameof(Equipment.Laboratory));

        if (ModelState.IsValid)
        {
            _context.Add(equipment);
            await _context.SaveChangesAsync();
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
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var equipment = await _context.Equipment
            .Include(equipment => equipment.Laboratory)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (equipment == null)
        {
            return NotFound();
        }

        return View(equipment);
    }

    // POST: EQUIPMENTS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var equipment = await _context.Equipment.FindAsync(id);
        if (equipment != null)
        {
            _context.Equipment.Remove(equipment);
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private bool EquipmentExists(int? id)
    {
        return _context.Equipment.Any(e => e.Id == id);
    }
}
