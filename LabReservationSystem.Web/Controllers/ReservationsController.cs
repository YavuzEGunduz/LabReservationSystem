
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LabReservationSystem.Web.Models;
using LabReservationSystem.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;

[Authorize]
public class ReservationsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public ReservationsController( ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // GET: RESERVATIONS
    public async Task<IActionResult> Index()
    {
        var reservations = _context.Reservations 
            .Include(reservation => reservation.Equipment) 
            .Include(reservation => reservation.User) 
            .AsQueryable();

        var canManage = User.IsInRole("Admin") || User.IsInRole("LabManager");

        if (!canManage)
        {
            var currentUserId = _userManager.GetUserId(User);

            if (currentUserId == null)
            {
                return Challenge();
            }

            reservations = reservations.Where( reservation => reservation.UserId == currentUserId);
        }

        return View(await reservations 
            .OrderByDescending(reservation => reservation.CreatedAt) 
            .ToListAsync());
    }

    // GET: RESERVATIONS/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var reservation = await _context.Reservations 
            .Include(reservation => reservation.Equipment) 
            .Include(reservation => reservation.User) 
            .FirstOrDefaultAsync( reservation => reservation.Id == id);

        if (reservation == null)
        {
            return NotFound();
        }

        var currentUserId = _userManager.GetUserId(User);

        var canManage = User.IsInRole("Admin") || User.IsInRole("LabManager");

        if (!canManage && reservation.UserId != currentUserId)
        {
            return Forbid();
        }

        return View(reservation);
    }

    // GET: RESERVATIONS/Create
    public IActionResult Create(int? equipmentId, DateTime? startTime)
    {
        var equipmentOptions = _context.Equipment
            .Where(equipment => equipment.Status == EquipmentStatus.Active)
            .OrderBy(equipment => equipment.Name)
            .Select(equipment => new
            {
                equipment.Id,
                DisplayText = equipment.Name + " (Kapasite: " + equipment.Capacity + ", Azami: " + equipment.MaxReservationMinutes + " dk)"
            })
            .ToList();

        ViewData["EquipmentId"] = new SelectList(equipmentOptions, "Id", "DisplayText", equipmentId);

        var reservationStart = startTime ?? DateTime.Now.AddHours(1);

        if (!startTime.HasValue)
        {
            reservationStart = new DateTime(reservationStart.Year, reservationStart.Month, reservationStart.Day, reservationStart.Hour, 0, 0);
        }

        var reservation = new Reservation
        {
            EquipmentId = equipmentId ?? 0,
            StartTime = reservationStart,
            EndTime = reservationStart.AddHours(1)
        };

        return View(reservation);
    }

    // POST: RESERVATIONS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("StartTime,EndTime,Purpose,ProjectTitle,Deadline,ParticipantCount,EquipmentId")] Reservation reservation, bool joinWaitlist = false, DateTime? suggestedStart = null)
    {
        var currentUserId = _userManager.GetUserId(User);

        if (currentUserId == null)
        {
            return Challenge();
        }


        if (suggestedStart.HasValue)
        {
            var requestedDuration = reservation.EndTime - reservation.StartTime;
            reservation.StartTime = suggestedStart.Value;
            reservation.EndTime = suggestedStart.Value.Add(requestedDuration);
        }

        reservation.UserId = currentUserId;
        reservation.Status = ReservationStatus.Pending;
        reservation.CreatedAt = DateTime.UtcNow;

        ModelState.Remove(nameof(Reservation.UserId));
        ModelState.Remove(nameof(Reservation.User));
        ModelState.Remove(nameof(Reservation.Equipment));

        if (reservation.StartTime <= DateTime.Now)
        {
            ModelState.AddModelError(nameof(Reservation.StartTime), "Rezervasyon başlangıcı gelecekte olmalıdır.");
        }

        if (reservation.EndTime <= reservation.StartTime)
        {
            ModelState.AddModelError(nameof(Reservation.EndTime), "Bitiş zamanı başlangıç zamanından sonra olmalıdır.");
        }

        if (reservation.Deadline.HasValue &&
            reservation.Deadline.Value.Date <
            reservation.StartTime.Date)
        {
            ModelState.AddModelError(nameof(Reservation.Deadline), "Teslim tarihi rezervasyon tarihinden önce olamaz.");
        }

        if (reservation.Purpose != ReservationPurpose.PersonalStudy &&
            string.IsNullOrWhiteSpace(reservation.ProjectTitle))
        {
            ModelState.AddModelError(nameof(Reservation.ProjectTitle), "Bu kullanım amacı için proje başlığı gereklidir.");
        }

        var equipment = await _context.Equipment
            .FirstOrDefaultAsync(e => e.Id == reservation.EquipmentId);

        if (equipment == null)
        {
            ModelState.AddModelError(nameof(Reservation.EquipmentId), "Seçilen cihaz bulunamadı.");
        }
        else
        {
            if (equipment.Status != EquipmentStatus.Active)
            {
                ModelState.AddModelError(nameof(Reservation.EquipmentId), "Seçilen cihaz kullanıma açık değildir.");
            }

            if (reservation.ParticipantCount > equipment.Capacity)
            {
                ModelState.AddModelError(nameof(Reservation.ParticipantCount), $"Bu cihazın kapasitesi en fazla {equipment.Capacity} kişidir.");
            }

            var duration = reservation.EndTime - reservation.StartTime;

            if (duration.TotalMinutes > equipment.MaxReservationMinutes)
            {
                ModelState.AddModelError(nameof(Reservation.EndTime), $"Bu cihaz en fazla {equipment.MaxReservationMinutes} dakika rezerve edilebilir.");
            }

            var reservationDate = reservation.StartTime.Date;
            var daysSinceMonday = ((int)reservationDate.DayOfWeek + 6) % 7;
            var weekStart = reservationDate.AddDays(-daysSinceMonday);
            var weekEnd = weekStart.AddDays(7);

            var weeklyReservations = await _context.Reservations
                .Where(existing => existing.UserId == currentUserId && existing.EquipmentId == equipment.Id && (existing.Status == ReservationStatus.Approved || existing.Status == ReservationStatus.Completed) && existing.StartTime < weekEnd && existing.EndTime > weekStart)
                .ToListAsync();

            var usedHours = weeklyReservations.Sum(existing => (existing.EndTime - existing.StartTime).TotalHours);
            var requestedHours = duration.TotalHours;

            if (usedHours + requestedHours > equipment.WeeklyUserQuotaHours)
            {
                ModelState.AddModelError(string.Empty, "Bu rezervasyon haftalık kullanım sınırınızı aşmaktadır. Kullanılan: " + usedHours.ToString("0.##") + " saat, sınır: " + equipment.WeeklyUserQuotaHours + " saat.");
            }
        }

        var reservationOverlap = false;

        if (equipment != null && reservation.EndTime > reservation.StartTime)
        {
            var maintenanceOverlap =
                await _context.MaintenancePeriods.AnyAsync(period =>
                    period.EquipmentId == reservation.EquipmentId &&
                    !period.IsCancelled &&
                    period.StartTime < reservation.EndTime &&
                    reservation.StartTime < period.EndTime);

            if (maintenanceOverlap)
            {
                ModelState.AddModelError(string.Empty, "Seçilen zaman aralığında cihaz bakımda bulunmaktadır.");
            }

            reservationOverlap = await _context.Reservations
                .AnyAsync(existing => existing.EquipmentId == reservation.EquipmentId && existing.Status == ReservationStatus.Approved && existing.StartTime < reservation.EndTime && reservation.StartTime < existing.EndTime);
        }

        if (ModelState.IsValid && reservationOverlap && !joinWaitlist)
        {
            var duration = reservation.EndTime - reservation.StartTime;
            var nearestStart = await FindNearestAvailableTimeAsync(reservation.EquipmentId, reservation.StartTime, duration);

            ViewBag.ShowWaitlistConfirmation = true;

            if (nearestStart.HasValue)
            {
                var nearestEnd = nearestStart.Value.Add(duration);
                ViewBag.WaitlistMessage = "Seçtiğiniz saat dolu. Bekleme listesine katılabilir veya önerilen saati seçebilirsiniz. En yakın uygun zaman: " + nearestStart.Value.ToString("dd.MM.yyyy HH:mm") + " - " + nearestEnd.ToString("HH:mm");
                ViewBag.SuggestedStart = nearestStart.Value.ToString("s");
            }
            else
            {
                ViewBag.WaitlistMessage = "Seçtiğiniz saat dolu. Önümüzdeki 7 gün içinde uygun zaman bulunamadı.";
            }
        }
        else if (ModelState.IsValid)
        {
            if (reservationOverlap)
            {
                reservation.Status = ReservationStatus.Waitlisted;
            }

            var currentUser = await _userManager.FindByIdAsync(currentUserId);

            if (currentUser == null || equipment == null)
            {
                return Challenge();
            }

            reservation.PriorityScore = await CalculatePriorityScoreAsync(reservation, equipment, currentUser);

            _context.Add(reservation);
            await _context.SaveChangesAsync();

            if (reservation.Status == ReservationStatus.Waitlisted)
            {
                _context.WaitlistEntries.Add(new WaitlistEntry
                {
                    ReservationId = reservation.Id
                });

                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Talebiniz bekleme listesine alındı.";
            }
            else
            {
                TempData["SuccessMessage"] = "Rezervasyon talebiniz oluşturuldu.";
            }

            return RedirectToAction(nameof(Index));
        }

        var equipmentOptions = _context.Equipment
            .Where(equipment => equipment.Status == EquipmentStatus.Active)
            .OrderBy(equipment => equipment.Name)
            .Select(equipment => new
            {
                equipment.Id,
                DisplayText = equipment.Name + " (Kapasite: " + equipment.Capacity + ", Azami: " + equipment.MaxReservationMinutes + " dk)"
            })
            .ToList();

        ViewData["EquipmentId"] = new SelectList(equipmentOptions, "Id", "DisplayText", reservation.EquipmentId);

        return View(reservation);
    }

    // POST: RESERVATIONS/Cancel/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var reservation = await _context.Reservations.FindAsync(id);

        if (reservation == null)
        {
            return NotFound();
        }

        var currentUserId = _userManager.GetUserId(User);

        if (reservation.UserId != currentUserId)
        {
            return Forbid();
        }

        if (reservation.Status != ReservationStatus.Pending &&
            reservation.Status != ReservationStatus.Waitlisted)
        {
            TempData["ErrorMessage"] = "Yalnızca bekleyen veya bekleme listesindeki talepler iptal edilebilir.";
            return RedirectToAction(nameof(Details), new { id = reservation.Id });
        }

        reservation.Status = ReservationStatus.Cancelled;
        var waitlistEntry = await _context.WaitlistEntries
    .FirstOrDefaultAsync(entry => entry.ReservationId == reservation.Id && entry.IsActive);

        if (waitlistEntry != null)
        {
            waitlistEntry.IsActive = false;
        }
        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = "Admin,LabManager")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var reservation = await _context.Reservations.FindAsync(id);

        if (reservation == null)
        {
            return NotFound();
        }

        if (reservation.Status != ReservationStatus.Pending &&
            reservation.Status != ReservationStatus.Waitlisted)
        {
            TempData["ErrorMessage"] = "Bu rezervasyon talebi artık onaylanamaz.";
            return RedirectToAction(nameof(Details), new { id });
        }

        bool hasMaintenanceConflict = await _context.MaintenancePeriods
            .AnyAsync(period => period.EquipmentId == reservation.EquipmentId &&
                                !period.IsCancelled &&
                                reservation.StartTime < period.EndTime &&
                                reservation.EndTime > period.StartTime);

        bool hasReservationConflict = await _context.Reservations
            .AnyAsync(other => other.Id != reservation.Id &&
                              other.EquipmentId == reservation.EquipmentId &&
                              other.Status == ReservationStatus.Approved &&
                              reservation.StartTime < other.EndTime &&
                              reservation.EndTime > other.StartTime);

        if (hasMaintenanceConflict || hasReservationConflict)
        {
            TempData["ErrorMessage"] = "Bu zaman aralığında cihaz uygun olmadığı için talep onaylanamadı.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var decisionTime = DateTime.UtcNow;

        reservation.Status = ReservationStatus.Approved;
        reservation.DecisionAt = decisionTime;
        reservation.DecisionNote = "Talep onaylandı.";

        var currentWaitlistEntry = await _context.WaitlistEntries
            .FirstOrDefaultAsync(entry => entry.ReservationId == reservation.Id && entry.IsActive);

        if (currentWaitlistEntry != null)
        {
            currentWaitlistEntry.IsActive = false;
            currentWaitlistEntry.PromotedAt = decisionTime;
        }

        var overlappingPendingReservations = await _context.Reservations
            .Include(other => other.WaitlistEntry)
            .Where(other => other.Id != reservation.Id &&
                            other.EquipmentId == reservation.EquipmentId &&
                            other.Status == ReservationStatus.Pending &&
                            other.StartTime < reservation.EndTime &&
                            reservation.StartTime < other.EndTime)
            .ToListAsync();

        foreach (var pendingReservation in overlappingPendingReservations)
        {
            pendingReservation.Status = ReservationStatus.Waitlisted;

            if (pendingReservation.WaitlistEntry == null)
            {
                _context.WaitlistEntries.Add(new WaitlistEntry
                {
                    ReservationId = pendingReservation.Id
                });
            }
        }

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = "Admin,LabManager")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string decisionNote)
    {
        var reservation = await _context.Reservations.FindAsync(id);

        if (reservation == null)
        {
            return NotFound();
        }

        if (reservation.Status != ReservationStatus.Pending &&
            reservation.Status != ReservationStatus.Waitlisted)
        {
            TempData["ErrorMessage"] = "Bu rezervasyon talebi artık reddedilemez.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (string.IsNullOrWhiteSpace(decisionNote))
        {
            TempData["ErrorMessage"] = "Ret açıklaması girilmelidir.";
            return RedirectToAction(nameof(Details), new { id });
        }

        reservation.Status = ReservationStatus.Rejected;
        reservation.DecisionAt = DateTime.UtcNow;
        reservation.DecisionNote = decisionNote.Trim();

        var waitlistEntry = await _context.WaitlistEntries
    .FirstOrDefaultAsync(entry => entry.ReservationId == reservation.Id && entry.IsActive);

        if (waitlistEntry != null)
        {
            waitlistEntry.IsActive = false;
        }

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<DateTime?> FindNearestAvailableTimeAsync(int equipmentId, DateTime requestedStart, TimeSpan duration)
    {
        var searchStart = requestedStart.AddMinutes(30);
        var searchEnd = requestedStart.Date.AddDays(7).AddHours(20);

        var approvedReservations = await _context.Reservations
            .Where(reservation => reservation.EquipmentId == equipmentId &&
                                  reservation.Status == ReservationStatus.Approved &&
                                  reservation.StartTime < searchEnd &&
                                  reservation.EndTime > searchStart)
            .ToListAsync();

        var maintenancePeriods = await _context.MaintenancePeriods
            .Where(period => period.EquipmentId == equipmentId &&
                             !period.IsCancelled &&
                             period.StartTime < searchEnd &&
                             period.EndTime > searchStart)
            .ToListAsync();

        var candidateStart = searchStart;

        while (candidateStart < searchEnd)
        {
            var openingTime = candidateStart.Date.AddHours(8);
            var closingTime = candidateStart.Date.AddHours(20);
            var candidateEnd = candidateStart.Add(duration);

            if (candidateStart < openingTime)
            {
                candidateStart = openingTime;
                continue;
            }

            if (candidateEnd > closingTime)
            {
                candidateStart = candidateStart.Date.AddDays(1).AddHours(8);
                continue;
            }

            bool hasReservationConflict = approvedReservations.Any(reservation => reservation.StartTime < candidateEnd && reservation.EndTime > candidateStart);
            bool hasMaintenanceConflict = maintenancePeriods.Any(period => period.StartTime < candidateEnd && period.EndTime > candidateStart);

            if (!hasReservationConflict && !hasMaintenanceConflict)
            {
                return candidateStart;
            }

            candidateStart = candidateStart.AddMinutes(30);
        }

        return null;
    }

    private async Task<decimal> CalculatePriorityScoreAsync(Reservation reservation, Equipment equipment, ApplicationUser user)
    {
        var settings = await _context.PrioritySettings.FirstOrDefaultAsync() ?? new PrioritySettings();

        decimal purposeScore = reservation.Purpose switch
        {
            ReservationPurpose.Thesis => settings.ThesisWeight,
            ReservationPurpose.GraduationProject => settings.GraduationProjectWeight,
            ReservationPurpose.RecurringCourse => settings.RecurringCourseWeight,
            ReservationPurpose.Research => settings.ResearchWeight,
            ReservationPurpose.CourseProject => settings.CourseProjectWeight,
            ReservationPurpose.PersonalStudy => settings.PersonalStudyWeight,
            _ => 0
        };

        decimal deadlineScore = 0;

        if (reservation.Deadline.HasValue)
        {
            var remainingDays = (reservation.Deadline.Value.Date - DateTime.Today).Days;

            if (remainingDays <= 3)
            {
                deadlineScore = settings.DeadlineProximityWeight;
            }
            else if (remainingDays <= 7)
            {
                deadlineScore = settings.DeadlineProximityWeight * 0.66m;
            }
            else if (remainingDays <= 14)
            {
                deadlineScore = settings.DeadlineProximityWeight * 0.33m;
            }
        }

        var today = DateTime.Today;
        var daysSinceMonday = ((int)today.DayOfWeek + 6) % 7;
        var weekStart = today.AddDays(-daysSinceMonday);
        var weekEnd = weekStart.AddDays(7);

        var weeklyReservations = await _context.Reservations
            .Where(existing => existing.UserId == user.Id && existing.EquipmentId == equipment.Id && (existing.Status == ReservationStatus.Approved || existing.Status == ReservationStatus.Completed) && existing.StartTime < weekEnd && existing.EndTime > weekStart)
            .ToListAsync();

        var usedHours = weeklyReservations.Sum(existing => (decimal)(existing.EndTime - existing.StartTime).TotalHours);
        decimal usageScore = settings.LowUsageWeight;

        if (equipment.WeeklyUserQuotaHours > 0)
        {
            var usageRatio = Math.Min(1m, usedHours / equipment.WeeklyUserQuotaHours);
            usageScore = settings.LowUsageWeight * (1m - usageRatio);
        }

        var noShowPenalty = user.NoShowCount * settings.NoShowPenalty;
        var totalScore = purposeScore + deadlineScore + usageScore - noShowPenalty;

        return Math.Max(0, decimal.Round(totalScore, 2));
    }
}
