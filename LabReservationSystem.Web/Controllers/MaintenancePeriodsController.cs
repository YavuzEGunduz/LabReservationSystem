
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LabReservationSystem.Web.Models;
using LabReservationSystem.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Rendering;

[Authorize(Roles = "Admin,LabManager")]
public class MaintenancePeriodsController : Controller
{
    private readonly ApplicationDbContext _context;

    public MaintenancePeriodsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET: MAINTENANCEPERIODS
    public async Task<IActionResult> Index()
    {
        var maintenancePeriods = await _context.MaintenancePeriods
            .Include(period => period.Equipment)
            .OrderByDescending(period => period.StartTime)
            .ToListAsync();

        return View(maintenancePeriods);
    }

    // GET: MAINTENANCEPERIODS/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var maintenanceperiod = await _context.MaintenancePeriods
            .Include(period => period.Equipment)
            .FirstOrDefaultAsync(period => period.Id == id);
        if (maintenanceperiod == null)
        {
            return NotFound();
        }

        return View(maintenanceperiod);
    }

    // GET: MAINTENANCEPERIODS/Create
    public IActionResult Create()
    {
        ViewData["EquipmentId"] = new SelectList(
            _context.Equipment.OrderBy(equipment => equipment.Name),
            "Id",
            "Name");

        return View();
    }

    // POST: MAINTENANCEPERIODS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("StartTime,EndTime,Reason,EquipmentId")]
    MaintenancePeriod maintenanceperiod)
    {
        ModelState.Remove(nameof(MaintenancePeriod.Equipment));

        if (maintenanceperiod.EndTime <= maintenanceperiod.StartTime)
        {
            ModelState.AddModelError(
                nameof(MaintenancePeriod.EndTime),
                "Bitiş zamanı başlangıç zamanından sonra olmalıdır.");
        }

        var overlaps = await _context.MaintenancePeriods.AnyAsync(period =>
            period.EquipmentId == maintenanceperiod.EquipmentId &&
            !period.IsCancelled &&
            period.StartTime < maintenanceperiod.EndTime &&
            maintenanceperiod.StartTime < period.EndTime);

        if (overlaps)
        {
            ModelState.AddModelError(
                string.Empty,
                "Bu cihaz için seçilen zaman aralığında başka bir bakım kaydı bulunmaktadır.");
        }

        if (ModelState.IsValid)
        {
            _context.Add(maintenanceperiod);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        ViewData["EquipmentId"] = new SelectList(
            _context.Equipment.OrderBy(equipment => equipment.Name),
            "Id",
            "Name",
            maintenanceperiod.EquipmentId);

        return View(maintenanceperiod);
    }

    // GET: MAINTENANCEPERIODS/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var maintenanceperiod =
            await _context.MaintenancePeriods.FindAsync(id);

        if (maintenanceperiod == null)
        {
            return NotFound();
        }

        ViewData["EquipmentId"] = new SelectList(
            _context.Equipment.OrderBy(equipment => equipment.Name),
            "Id",
            "Name",
            maintenanceperiod.EquipmentId);

        return View(maintenanceperiod);
    }

    // POST: MAINTENANCEPERIODS/Edit/5
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit( int id, [Bind("Id,StartTime,EndTime,Reason,IsCancelled,EquipmentId")] MaintenancePeriod maintenanceperiod)
    {
        if (id != maintenanceperiod.Id)
        {
            return NotFound();
        }

        ModelState.Remove(nameof(MaintenancePeriod.Equipment));

        if (maintenanceperiod.EndTime <= maintenanceperiod.StartTime)
        {
            ModelState.AddModelError(
                nameof(MaintenancePeriod.EndTime),
                "Bitiş zamanı başlangıç zamanından sonra olmalıdır.");
        }

        if (!maintenanceperiod.IsCancelled &&
            maintenanceperiod.EndTime > maintenanceperiod.StartTime)
        {
            var overlaps =
                await _context.MaintenancePeriods.AnyAsync(period =>
                    period.Id != maintenanceperiod.Id &&
                    period.EquipmentId == maintenanceperiod.EquipmentId &&
                    !period.IsCancelled &&
                    period.StartTime < maintenanceperiod.EndTime &&
                    maintenanceperiod.StartTime < period.EndTime);

            if (overlaps)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Bu cihaz için seçilen zaman aralığında başka bir bakım kaydı bulunmaktadır.");
            }
        }

        if (ModelState.IsValid)
        {
            var existingPeriod =
                await _context.MaintenancePeriods.FindAsync(id);

            if (existingPeriod == null)
            {
                return NotFound();
            }

            existingPeriod.StartTime = maintenanceperiod.StartTime;
            existingPeriod.EndTime = maintenanceperiod.EndTime;
            existingPeriod.Reason = maintenanceperiod.Reason;
            existingPeriod.IsCancelled = maintenanceperiod.IsCancelled;
            existingPeriod.EquipmentId = maintenanceperiod.EquipmentId;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!MaintenancePeriodExists(maintenanceperiod.Id))
                {
                    return NotFound();
                }

                throw;
            }

            return RedirectToAction(nameof(Index));
        }

        ViewData["EquipmentId"] = new SelectList(
            _context.Equipment.OrderBy(equipment => equipment.Name),
            "Id",
            "Name",
            maintenanceperiod.EquipmentId);

        return View(maintenanceperiod);
    }

    // GET: MAINTENANCEPERIODS/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }
        var maintenanceperiod = await _context.MaintenancePeriods
            .Include(period => period.Equipment)
            .FirstOrDefaultAsync(period => period.Id == id);
        if (maintenanceperiod == null)
        {
            return NotFound();
        }

        return View(maintenanceperiod);
    }

    // POST: MAINTENANCEPERIODS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var maintenanceperiod = await _context.MaintenancePeriods.FindAsync(id);
        if (maintenanceperiod != null)
        {
            _context.MaintenancePeriods.Remove(maintenanceperiod);
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private bool MaintenancePeriodExists(int? id)
    {
        return _context.MaintenancePeriods.Any(e => e.Id == id);
    }
}
