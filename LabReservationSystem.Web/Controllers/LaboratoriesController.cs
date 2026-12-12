
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LabReservationSystem.Web.Models;
using LabReservationSystem.Web.Data;
using Microsoft.AspNetCore.Authorization;

namespace LabReservationSystem.Web.Controllers;


[Authorize(Roles = "Admin,LabManager")]
public class LaboratoriesController : Controller
{
    private readonly ApplicationDbContext _context;

    public LaboratoriesController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET: LABORATORYS
    public async Task<IActionResult> Index()    
    {
        return View(await _context.Laboratories.ToListAsync());
    }

    // GET: LABORATORYS/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var laboratory = await _context.Laboratories
            .FirstOrDefaultAsync(m => m.Id == id);
        if (laboratory == null)
        {
            return NotFound();
        }

        return View(laboratory);
    }

    // GET: LABORATORYS/Create
    public IActionResult Create()
    {
        return View();
    }

    // POST: LABORATORYS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Id,Name,Location,Description,IsActive")] Laboratory laboratory)
    {
        if (ModelState.IsValid)
        {
            _context.Add(laboratory);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        return View(laboratory);
    }

    // GET: LABORATORYS/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var laboratory = await _context.Laboratories.FindAsync(id);
        if (laboratory == null)
        {
            return NotFound();
        }
        return View(laboratory);
    }

    // POST: LABORATORYS/Edit/5
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int? id, [Bind("Id,Name,Location,Description,IsActive")] Laboratory laboratory)
    {
        if (id != laboratory.Id)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            try
            {
                _context.Update(laboratory);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!LaboratoryExists(laboratory.Id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }
            return RedirectToAction(nameof(Index));
        }
        return View(laboratory);
    }

    // GET: LABORATORYS/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var laboratory = await _context.Laboratories
            .FirstOrDefaultAsync(m => m.Id == id);
        if (laboratory == null)
        {
            return NotFound();
        }

        return View(laboratory);
    }

    // POST: LABORATORYS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var laboratory = await _context.Laboratories.FindAsync(id);
        if (laboratory != null)
        {
            _context.Laboratories.Remove(laboratory);
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private bool LaboratoryExists(int? id)
    {
        return _context.Laboratories.Any(e => e.Id == id);
    }
}
