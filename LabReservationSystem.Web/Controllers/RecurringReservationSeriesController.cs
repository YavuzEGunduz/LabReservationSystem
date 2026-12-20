
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LabReservationSystem.Web.Models;
using LabReservationSystem.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Data;
using LabReservationSystem.Web.Services;

[Authorize(Roles = "Faculty,Admin,LabManager")]
public class RecurringReservationSeriesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly EquipmentUnitAssignmentService _assignmentService;

    public RecurringReservationSeriesController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        EquipmentUnitAssignmentService assignmentService)
    {
        _context = context;
        _userManager = userManager;
        _assignmentService = assignmentService;
    }

    // GET: RECURRINGRESERVATIONSERIESS
    public async Task<IActionResult> Index()
    {
        var seriesQuery = _context.RecurringReservationSeries
            .Include(series => series.Equipment)
            .Include(series => series.FacultyUser)
            .Include(series => series.Reservations)
            .AsQueryable();

        var canManage = User.IsInRole("Admin") || User.IsInRole("LabManager");

        if (!canManage)
        {
            var currentUserId = _userManager.GetUserId(User);

            if (currentUserId == null)
            {
                return Challenge();
            }

            seriesQuery = seriesQuery.Where(series => series.FacultyUserId == currentUserId);
        }

        var seriesList = await seriesQuery
            .OrderByDescending(series => series.CreatedAt)
            .ToListAsync();

        return View(seriesList);
    }

    // GET: RECURRINGRESERVATIONSERIESS/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var series = await _context.RecurringReservationSeries
            .Include(series => series.Equipment)
            .Include(series => series.FacultyUser)
            .Include(series => series.Reservations)
                .ThenInclude(reservation => reservation.AssignedUnits)
            .FirstOrDefaultAsync(series => series.Id == id);

        if (series == null)
        {
            return NotFound();
        }

        var canManage = User.IsInRole("Admin") || User.IsInRole("LabManager");
        var currentUserId = _userManager.GetUserId(User);

        if (!canManage && series.FacultyUserId != currentUserId)
        {
            return Forbid();
        }

        return View(series);
    }

    // GET: RECURRINGRESERVATIONSERIESS/Create
    public IActionResult Create()
    {
        ViewData["EquipmentId"] = new SelectList(
            _context.Equipment
                .Where(equipment => equipment.Status == EquipmentStatus.Active &&
                                    equipment.Laboratory.IsActive &&
                                    equipment.Laboratory.Building != null &&
                                    equipment.Laboratory.Building.IsActive)
                .OrderBy(equipment => equipment.Name),
            "Id",
            "Name");

        var firstStartTime = DateTime.Today.AddDays(1).AddHours(9);

        return View(new RecurringReservationSeries
        {
            FirstStartTime = firstStartTime,
            EndDate = firstStartTime.Date.AddDays(13 * 7),
            DurationMinutes = 60,
            ParticipantCount = 1
        });
    }

    // POST: RECURRINGRESERVATIONSERIESS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("CourseName,CourseCode,FirstStartTime,EndDate,DurationMinutes,ParticipantCount,RequestedUnitCount,EquipmentId")] RecurringReservationSeries series)
    {
        var currentUserId = _userManager.GetUserId(User);

        if (currentUserId == null)
        {
            return Challenge();
        }

        series.FacultyUserId = currentUserId;
        series.Status = ReservationStatus.Pending;
        series.CreatedAt = DateTime.UtcNow;

        ModelState.Remove(nameof(RecurringReservationSeries.FacultyUserId));
        ModelState.Remove(nameof(RecurringReservationSeries.FacultyUser));
        ModelState.Remove(nameof(RecurringReservationSeries.Equipment));
        ModelState.Remove(nameof(RecurringReservationSeries.Reservations));

        if (series.FirstStartTime <= DateTime.Now)
        {
            ModelState.AddModelError(nameof(series.FirstStartTime), "İlk ders zamanı gelecekte olmalıdır.");
        }

        if (series.FirstStartTime.Minute != 0 && series.FirstStartTime.Minute != 30)
        {
            ModelState.AddModelError(nameof(series.FirstStartTime), "Ders başlangıcı 30 dakikalık aralıklara uygun olmalıdır.");
        }

        if (series.DurationMinutes < 30 || series.DurationMinutes % 30 != 0)
        {
            ModelState.AddModelError(nameof(series.DurationMinutes), "Ders süresi 30 dakikanın katı olmalıdır.");
        }

        if (series.EndDate.Date < series.FirstStartTime.Date)
        {
            ModelState.AddModelError(nameof(series.EndDate), "Bitiş tarihi ilk ders tarihinden önce olamaz.");
        }

        if (series.EndDate.Date > series.FirstStartTime.Date.AddMonths(6))
        {
            ModelState.AddModelError(nameof(series.EndDate), "Tekrarlayan ders dönemi en fazla 6 ay olabilir.");
        }

        var equipment = await _context.Equipment
            .Include(equipment => equipment.Units)
            .Include(equipment => equipment.Laboratory)
                .ThenInclude(laboratory => laboratory.Building)
            .FirstOrDefaultAsync(equipment => equipment.Id == series.EquipmentId);

        var activeUnitCount = 0;

        if (equipment == null)
        {
            ModelState.AddModelError(nameof(series.EquipmentId), "Seçilen cihaz bulunamadı.");
        }
        else
        {
            if (equipment.Status != EquipmentStatus.Active)
            {
                ModelState.AddModelError(nameof(series.EquipmentId), "Seçilen cihaz kullanıma açık değildir.");
            }

            if (!equipment.Laboratory.IsActive || equipment.Laboratory.Building is not { IsActive: true })
            {
                ModelState.AddModelError(nameof(series.EquipmentId), "Cihazın bulunduğu bina veya laboratuvar kullanıma açık değildir.");
            }

            if (series.DurationMinutes > equipment.MaxReservationMinutes)
            {
                ModelState.AddModelError(nameof(series.DurationMinutes), "Ders süresi cihazın azami rezervasyon süresini aşamaz.");
            }

            activeUnitCount = equipment.Units.Count(unit => unit.Status == EquipmentStatus.Active);

            if (activeUnitCount == 0)
            {
                ModelState.AddModelError(nameof(series.EquipmentId), "Bu cihaz grubunda aktif fiziksel cihaz bulunmuyor.");
            }
            else if (series.RequestedUnitCount > activeUnitCount)
            {
                ModelState.AddModelError(nameof(series.RequestedUnitCount), $"En fazla {activeUnitCount} aktif fiziksel cihaz istenebilir.");
            }
        }

        var occurrenceStarts = new List<DateTime>();

        for (var currentStart = series.FirstStartTime; currentStart.Date <= series.EndDate.Date; currentStart = currentStart.AddDays(7))
        {
            occurrenceStarts.Add(currentStart);
        }

        if (occurrenceStarts.Count > 26)
        {
            ModelState.AddModelError(nameof(series.EndDate), "Bir seri en fazla 26 haftalık rezervasyon oluşturabilir.");
        }

        if (equipment != null && occurrenceStarts.Count > 0)
        {
            var outsideOperatingHours = occurrenceStarts.Any(start =>
                start < start.Date.Add(equipment.OpeningTime) ||
                start.AddMinutes(series.DurationMinutes) > start.Date.Add(equipment.ClosingTime));

            if (outsideOperatingHours)
            {
                ModelState.AddModelError(nameof(series.FirstStartTime),
                    $"Dersler cihazın {equipment.OpeningTime:hh\\:mm} - {equipment.ClosingTime:hh\\:mm} çalışma saatleri içinde olmalıdır.");
            }
        }

        if (ModelState.IsValid)
        {
            var prioritySettings = await _context.PrioritySettings.FirstOrDefaultAsync() ?? new PrioritySettings();

            foreach (var occurrenceStart in occurrenceStarts)
            {
                series.Reservations.Add(new Reservation
                {
                    StartTime = occurrenceStart,
                    EndTime = occurrenceStart.AddMinutes(series.DurationMinutes),
                    Purpose = ReservationPurpose.RecurringCourse,
                    ProjectTitle = string.IsNullOrWhiteSpace(series.CourseCode) ? series.CourseName : series.CourseCode + " - " + series.CourseName,
                    ParticipantCount = series.ParticipantCount,
                    RequestedUnitCount = series.RequestedUnitCount,
                    Status = ReservationStatus.Pending,
                    PriorityScore = prioritySettings.RecurringCourseWeight,
                    CreatedAt = DateTime.UtcNow,
                    UserId = currentUserId,
                    EquipmentId = series.EquipmentId
                });
            }

            _context.Add(series);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        ViewData["EquipmentId"] = new SelectList(_context.Equipment
            .Where(equipment => equipment.Status == EquipmentStatus.Active &&
                                equipment.Laboratory.IsActive &&
                                equipment.Laboratory.Building != null &&
                                equipment.Laboratory.Building.IsActive)
            .OrderBy(equipment => equipment.Name), "Id", "Name", series.EquipmentId);

        return View(series);
    }

    [HttpPost]
    [Authorize(Roles = "Admin,LabManager")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveSeries(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var series = await _context.RecurringReservationSeries
            .Include(series => series.Equipment)
                .ThenInclude(equipment => equipment.Units)
            .Include(series => series.Equipment)
                .ThenInclude(equipment => equipment.Laboratory)
                    .ThenInclude(laboratory => laboratory.Building)
            .Include(series => series.Reservations)
            .FirstOrDefaultAsync(series => series.Id == id);

        if (series == null)
        {
            return NotFound();
        }

        if (series.Status != ReservationStatus.Pending)
        {
            TempData["ErrorMessage"] = "Bu ders serisi artık onaylanamaz.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (series.Equipment.Status != EquipmentStatus.Active ||
            !series.Equipment.Laboratory.IsActive ||
            series.Equipment.Laboratory.Building is not { IsActive: true })
        {
            TempData["ErrorMessage"] = "Seçilen cihaz, bina veya laboratuvar kullanıma açık değildir.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var rangeStart = series.Reservations.Min(reservation => reservation.StartTime);
        var rangeEnd = series.Reservations.Max(reservation => reservation.EndTime);

        var approvedReservations = await _context.Reservations
            .Where(reservation => reservation.EquipmentId == series.EquipmentId && reservation.Status == ReservationStatus.Approved && reservation.RecurringReservationSeriesId != series.Id && reservation.StartTime < rangeEnd && reservation.EndTime > rangeStart)
            .ToListAsync();

        var approvedUserReservations = await _context.Reservations
            .Where(reservation => reservation.UserId == series.FacultyUserId &&
                                  reservation.Status == ReservationStatus.Approved &&
                                  reservation.RecurringReservationSeriesId != series.Id &&
                                  reservation.StartTime < rangeEnd &&
                                  reservation.EndTime > rangeStart)
            .ToListAsync();

        var maintenancePeriods = await _context.MaintenancePeriods
            .Where(period => period.EquipmentId == series.EquipmentId && !period.IsCancelled && period.StartTime < rangeEnd && period.EndTime > rangeStart)
            .ToListAsync();

        var activeUnitCount = series.Equipment.Units.Count(unit => unit.Status == EquipmentStatus.Active);

        var conflictingDates = series.Reservations
            .Where(reservation =>
            {
                var reservedUnitCount = approvedReservations
                    .Where(approved => approved.StartTime < reservation.EndTime && approved.EndTime > reservation.StartTime)
                    .Sum(approved => approved.RequestedUnitCount);

                var hasCapacityConflict = reservedUnitCount + reservation.RequestedUnitCount > activeUnitCount;
                var hasMaintenanceConflict = maintenancePeriods.Any(period => period.StartTime < reservation.EndTime && period.EndTime > reservation.StartTime);
                var hasUserConflict = approvedUserReservations.Any(approved =>
                    approved.StartTime < reservation.EndTime &&
                    approved.EndTime > reservation.StartTime);

                return hasCapacityConflict || hasMaintenanceConflict || hasUserConflict;
            })
            .Select(reservation => reservation.StartTime.ToString("dd.MM.yyyy HH:mm"))
            .ToList();

        if (conflictingDates.Count > 0)
        {
            TempData["ErrorMessage"] = "Ders serisi şu tarihlerde kapasite, bakım veya kullanıcı çakışması nedeniyle onaylanamadı: " +
                string.Join(", ", conflictingDates);
            return RedirectToAction(nameof(Details), new { id });
        }

        var decisionTime = DateTime.UtcNow;

        series.Status = ReservationStatus.Approved;

        foreach (var reservation in series.Reservations)
        {
            reservation.Status = ReservationStatus.Approved;
            reservation.DecisionAt = decisionTime;
            reservation.DecisionNote = "Tekrarlayan ders serisiyle birlikte onaylandı.";
        }

        await _assignmentService.AssignAsync(series.EquipmentId, series.Reservations.ToList());

        _context.Notifications.Add(new Notification
        {
            Title = "Ders rezervasyon serisi onaylandı",
            Message = series.CourseName + " dersi için oluşturduğunuz haftalık rezervasyon serisi onaylandı. Her hafta için ayrılan cihazları ders serisi detayında görebilirsiniz.",
            Type = NotificationType.ReservationStatusChanged,
            UserId = series.FacultyUserId
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["SuccessMessage"] = "Ders serisi ve bütün haftalık rezervasyonlar onaylandı.";

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = "Admin,LabManager")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectSeries(int id, string decisionNote)
    {
        var series = await _context.RecurringReservationSeries
            .Include(series => series.Reservations)
            .FirstOrDefaultAsync(series => series.Id == id);

        if (series == null)
        {
            return NotFound();
        }

        if (series.Status != ReservationStatus.Pending)
        {
            TempData["ErrorMessage"] = "Bu ders serisi artık reddedilemez.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (string.IsNullOrWhiteSpace(decisionNote))
        {
            TempData["ErrorMessage"] = "Ret gerekçesi girilmelidir.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var decisionTime = DateTime.UtcNow;

        series.Status = ReservationStatus.Rejected;

        foreach (var reservation in series.Reservations)
        {
            reservation.Status = ReservationStatus.Rejected;
            reservation.DecisionAt = decisionTime;
            reservation.DecisionNote = decisionNote.Trim();
        }

        _context.Notifications.Add(new Notification
        {
            Title = "Ders rezervasyon serisi reddedildi",
            Message = series.CourseName + " dersi için oluşturduğunuz haftalık rezervasyon serisi reddedildi. Gerekçe: " + decisionNote.Trim(),
            Type = NotificationType.ReservationStatusChanged,
            UserId = series.FacultyUserId
        });

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Ders serisi reddedildi.";

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelSeries(int id)
    {
        var series = await _context.RecurringReservationSeries
            .Include(series => series.Reservations)
            .ThenInclude(reservation => reservation.WaitlistEntry)
            .FirstOrDefaultAsync(series => series.Id == id);

        if (series == null)
        {
            return NotFound();
        }

        var currentUserId = _userManager.GetUserId(User);

        if (series.FacultyUserId != currentUserId)
        {
            return Forbid();
        }

        if (series.Status != ReservationStatus.Pending && series.Status != ReservationStatus.Approved)
        {
            TempData["ErrorMessage"] = "Bu ders serisi artık iptal edilemez.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var cancellationTime = DateTime.UtcNow;

        series.Status = ReservationStatus.Cancelled;

        foreach (var reservation in series.Reservations.Where(reservation => reservation.StartTime > DateTime.Now && (reservation.Status == ReservationStatus.Pending || reservation.Status == ReservationStatus.Approved || reservation.Status == ReservationStatus.Waitlisted)))
        {
            reservation.Status = ReservationStatus.Cancelled;
            reservation.DecisionAt = cancellationTime;
            reservation.DecisionNote = "Ders serisi öğretim üyesi tarafından iptal edildi.";

            if (reservation.WaitlistEntry != null)
            {
                reservation.WaitlistEntry.IsActive = false;
            }
        }

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Ders serisi ve gelecekteki rezervasyonları iptal edildi.";

        return RedirectToAction(nameof(Details), new { id });
    }
}
