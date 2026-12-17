
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LabReservationSystem.Web.Models;
using LabReservationSystem.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using LabReservationSystem.Web.ViewModels;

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
    // GET: RESERVATIONS
    public async Task<IActionResult> Index(bool showPast = false)
    {
        var reservations = _context.Reservations
            .Include(reservation => reservation.Equipment)
            .Include(reservation => reservation.User)
            .Where(reservation => !reservation.RecurringReservationSeriesId.HasValue)
            .AsQueryable();

        var canManage = User.IsInRole("Admin") || User.IsInRole("LabManager");

        if (!canManage)
        {
            var currentUserId = _userManager.GetUserId(User);

            if (currentUserId == null)
            {
                return Challenge();
            }

            reservations = reservations.Where(reservation => reservation.UserId == currentUserId);
        }

        ViewBag.ShowPast = showPast;

        if (!showPast)
        {
            reservations = reservations.Where(reservation => reservation.EndTime >= DateTime.Now);
        }

        if (canManage)
        {
            return View(await reservations
                .OrderBy(reservation => reservation.Status == ReservationStatus.Pending ? 0 : 1)
                .ThenBy(reservation => reservation.Equipment.Name)
                .ThenBy(reservation => reservation.StartTime.Date)
                .ThenBy(reservation => reservation.StartTime)
                .ThenByDescending(reservation => reservation.PriorityScore)
                .ThenBy(reservation => reservation.CreatedAt)
                .ToListAsync());
        }

        return View(await reservations
            .OrderByDescending(reservation => reservation.CreatedAt)
            .ToListAsync());
    }

    // GET: RESERVATIONS/Waitlist
    [Authorize(Roles = "Admin,LabManager")]
    public async Task<IActionResult> Waitlist()
    {
        var waitingReservations = await _context.Reservations
            .Include(reservation => reservation.User)
            .Include(reservation => reservation.Equipment)
            .Include(reservation => reservation.WaitlistEntry)
            .Where(reservation => reservation.Status == ReservationStatus.Waitlisted && reservation.WaitlistEntry != null && reservation.WaitlistEntry.IsActive)
            .ToListAsync();

        var groups = waitingReservations
            .GroupBy(reservation => new { reservation.EquipmentId, EquipmentName = reservation.Equipment.Name, Date = reservation.StartTime.Date })
            .Select(group => new WaitlistGroupViewModel
            {
                EquipmentId = group.Key.EquipmentId,
                EquipmentName = group.Key.EquipmentName,
                Date = group.Key.Date,
                Requests = group.OrderBy(reservation => reservation.StartTime).ThenByDescending(reservation => reservation.PriorityScore).ThenBy(reservation => reservation.CreatedAt).Select(reservation => new WaitlistRequestViewModel
                {
                    Reservation = reservation
                }).ToList()
            })
            .OrderBy(group => group.Date)
            .ThenBy(group => group.EquipmentName)
            .ToList();

        foreach (var group in groups)
        {
            foreach (var requestModel in group.Requests)
            {
                var request = requestModel.Reservation;

                var overlappingApprovedReservations = await _context.Reservations
                    .Include(reservation => reservation.User)
                    .Where(reservation => reservation.Id != request.Id && reservation.EquipmentId == request.EquipmentId && reservation.Status == ReservationStatus.Approved && reservation.StartTime < request.EndTime && reservation.EndTime > request.StartTime)
                    .ToListAsync();

                var reservedUnitCount = overlappingApprovedReservations.Sum(reservation => reservation.RequestedUnitCount);
                var activeUnitCount = request.Equipment.Units.Count(unit => unit.Status == EquipmentStatus.Active);
                var hasCapacityConflict = reservedUnitCount + request.RequestedUnitCount > activeUnitCount;

                requestModel.BlockingReservation = hasCapacityConflict
                    ? overlappingApprovedReservations.FirstOrDefault()
                    : null;

                requestModel.BlockingMaintenancePeriod = await _context.MaintenancePeriods
                    .FirstOrDefaultAsync(period => period.EquipmentId == request.EquipmentId && !period.IsCancelled && period.StartTime < request.EndTime && period.EndTime > request.StartTime);

                requestModel.IsSlotAvailable = !hasCapacityConflict && requestModel.BlockingMaintenancePeriod == null;
            }

            foreach (var requestModel in group.Requests.Where(request => request.IsSlotAvailable))
            {
                var request = requestModel.Reservation;

                var hasHigherPriorityConflict = group.Requests.Any(other => other.IsSlotAvailable && other.Reservation.Id != request.Id && other.Reservation.StartTime < request.EndTime && other.Reservation.EndTime > request.StartTime && (other.Reservation.PriorityScore > request.PriorityScore || (other.Reservation.PriorityScore == request.PriorityScore && other.Reservation.CreatedAt < request.CreatedAt)));

                requestModel.IsRecommended = !hasHigherPriorityConflict;
            }
        }

        return View(groups);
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
    public async Task<IActionResult> Create(int? equipmentId, DateTime? startTime, DateTime? endTime, int? requestedUnitCount, int? sourceReservationId)
    {
        if (!equipmentId.HasValue || !startTime.HasValue || !endTime.HasValue)
        {
            return RedirectToAction("Index", "Equipment");
        }

        Reservation? sourceReservation = null;

        if (sourceReservationId.HasValue)
        {
            var currentUserId = _userManager.GetUserId(User);

            sourceReservation = await _context.Reservations
                .FirstOrDefaultAsync(reservation => reservation.Id == sourceReservationId.Value &&
                                                    reservation.UserId == currentUserId &&
                                                    (reservation.Status == ReservationStatus.Waitlisted ||
                                                     (reservation.Status == ReservationStatus.Cancelled && reservation.IsSystemCancelled)));

            if (sourceReservation == null)
            {
                return NotFound();
            }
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

        ViewData["EquipmentId"] = new SelectList(equipmentOptions, "Id", "DisplayText", equipmentId);

        var reservationStart = startTime ?? DateTime.Now.AddHours(1);

        if (!startTime.HasValue)
        {
            reservationStart = new DateTime(reservationStart.Year, reservationStart.Month, reservationStart.Day, reservationStart.Hour, 0, 0);
        }

        var reservationEnd = endTime.HasValue && endTime.Value > reservationStart ? endTime.Value : reservationStart.AddHours(1);

        var reservation = new Reservation
        {
            EquipmentId = equipmentId ?? 0,
            StartTime = reservationStart,
            EndTime = reservationEnd,
            RequestedUnitCount = requestedUnitCount ?? 1,
            Purpose = sourceReservation?.Purpose ?? ReservationPurpose.PersonalStudy,
            ProjectTitle = sourceReservation?.ProjectTitle,
            Deadline = sourceReservation?.Deadline,
            ParticipantCount = sourceReservation?.ParticipantCount ?? 1
        };

        ViewBag.SourceReservationId = sourceReservationId;
        return View(reservation);
    }

    // POST: RESERVATIONS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("StartTime,EndTime,Purpose,ProjectTitle,Deadline,ParticipantCount,RequestedUnitCount,EquipmentId")] Reservation reservation, bool joinWaitlist = false, DateTime? suggestedStart = null, int? sourceReservationId = null)
    {
        var currentUserId = _userManager.GetUserId(User);

        if (currentUserId == null)
        {
            return Challenge();
        }

        ViewBag.SourceReservationId = sourceReservationId;


        if (suggestedStart.HasValue)
        {
            var requestedDuration = reservation.EndTime - reservation.StartTime;
            reservation.StartTime = suggestedStart.Value;
            reservation.EndTime = suggestedStart.Value.Add(requestedDuration);
        }

        reservation.UserId = currentUserId;
        reservation.Status = ReservationStatus.Pending;
        reservation.CreatedAt = DateTime.UtcNow;

        if (sourceReservationId.HasValue)
        {
            var compensationSource = await _context.Reservations
                .FirstOrDefaultAsync(source => source.Id == sourceReservationId.Value &&
                                               source.UserId == currentUserId &&
                                               source.Status == ReservationStatus.Cancelled &&
                                               source.IsSystemCancelled);

            if (compensationSource != null)
            {

                var hasSameRequestDetails =
                    reservation.EquipmentId == compensationSource.EquipmentId &&
                    reservation.Purpose == compensationSource.Purpose &&
                    reservation.ProjectTitle == compensationSource.ProjectTitle &&
                    reservation.Deadline?.Date == compensationSource.Deadline?.Date &&
                    reservation.RequestedUnitCount == compensationSource.RequestedUnitCount &&
                    reservation.ParticipantCount == compensationSource.ParticipantCount &&
                    reservation.EndTime - reservation.StartTime == compensationSource.EndTime - compensationSource.StartTime;

                if (!hasSameRequestDetails)
                {
                    ModelState.AddModelError(string.Empty, "Telafi talebi yalnızca sistem tarafından iptal edilen rezervasyonla aynı proje ve kullanım bilgileriyle oluşturulabilir.");
                }
                else
                {

                    var activeCompensationRequestExists = await _context.Reservations
                    .AnyAsync(existing => existing.CompensationSourceReservationId == compensationSource.Id &&
                                          (existing.Status == ReservationStatus.Pending ||
                                           existing.Status == ReservationStatus.Waitlisted ||
                                           existing.Status == ReservationStatus.Approved));

                    if (activeCompensationRequestExists)
                    {
                        ModelState.AddModelError(string.Empty, "Bu sistem iptali için zaten aktif bir telafi talebi bulunmaktadır.");
                    }
                    else
                    {
                        reservation.CompensationSourceReservationId = compensationSource.Id;
                    }
                }
            }
        }
        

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

            if (reservation.StartTime.Minute != 0 && reservation.StartTime.Minute != 30)
            {
                ModelState.AddModelError(nameof(Reservation.StartTime), "Başlangıç zamanı 30 dakikalık aralıklara uygun olmalıdır.");
            }

            if (reservation.EndTime.Minute != 0 && reservation.EndTime.Minute != 30)
            {
                ModelState.AddModelError(nameof(Reservation.EndTime), "Bitiş zamanı 30 dakikalık aralıklara uygun olmalıdır.");
            }

            if (reservation.EndTime > reservation.StartTime && (reservation.EndTime - reservation.StartTime).TotalMinutes % 30 != 0)
            {
                ModelState.AddModelError(nameof(Reservation.EndTime), "Rezervasyon süresi 30 dakikanın katı olmalıdır.");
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
                .Include(equipment => equipment.Units)
                .FirstOrDefaultAsync(equipment => equipment.Id == reservation.EquipmentId);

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

                var activeUnitCount = equipment.Units.Count(unit => unit.Status == EquipmentStatus.Active);

                if (activeUnitCount == 0)
                {
                    ModelState.AddModelError(nameof(Reservation.EquipmentId), "Bu cihaz grubunda kullanılabilir fiziksel cihaz bulunmuyor.");
                }
                else if (reservation.RequestedUnitCount > activeUnitCount)
                {
                    ModelState.AddModelError(nameof(Reservation.RequestedUnitCount), $"En fazla {activeUnitCount} aktif fiziksel cihaz istenebilir.");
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

                var reservedUnitCount = await _context.Reservations
          .Where(existing => existing.EquipmentId == reservation.EquipmentId && existing.Status == ReservationStatus.Approved && existing.StartTime < reservation.EndTime && reservation.StartTime < existing.EndTime)
          .SumAsync(existing => (int?)existing.RequestedUnitCount) ?? 0;

                var activeUnitCount = equipment.Units.Count(unit => unit.Status == EquipmentStatus.Active);
                reservationOverlap = reservedUnitCount + reservation.RequestedUnitCount > activeUnitCount;
            }

            if (ModelState.IsValid && reservationOverlap && !joinWaitlist)
            {
                var duration = reservation.EndTime - reservation.StartTime;
                var nearestStart = await FindNearestAvailableTimeAsync(reservation.EquipmentId, reservation.StartTime, duration, reservation.RequestedUnitCount);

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
                    reservation.DecisionNote = $"Talep edilen {reservation.RequestedUnitCount} fiziksel cihaz için yeterli kapasite bulunmadığından bekleme listesine alındı.";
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

                    var duration = reservation.EndTime - reservation.StartTime;
                    var nearestStart = await FindNearestAvailableTimeAsync(reservation.EquipmentId, reservation.StartTime, duration, reservation.RequestedUnitCount);
                    string suggestionMessage;

                    if (nearestStart.HasValue)
                    {
                        var nearestEnd = nearestStart.Value.Add(duration);
                        suggestionMessage = $" En yakın uygun zaman: {nearestStart.Value:dd.MM.yyyy HH:mm} - {nearestEnd:HH:mm}.";
                    }
                    else
                    {
                        suggestionMessage = " Önümüzdeki 7 gün içinde uygun zaman bulunamadı.";
                    }

                    _context.Notifications.Add(new Notification
                    {
                        Title = "Bekleme Listesine Alındınız",
                        Message = $"{equipment.Name} cihazı için talebiniz bekleme listesine alındı.{suggestionMessage}",
                        Type = NotificationType.ReservationStatusChanged,
                        UserId = reservation.UserId,
                        ReservationId = reservation.Id
                    });

                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Talebiniz bekleme listesine alındı.";
                }
                else
                {
                    TempData["SuccessMessage"] = "Rezervasyon talebiniz oluşturuldu.";
                }

                if (sourceReservationId.HasValue)
                {
                    var sourceReservation = await _context.Reservations
                        .Include(source => source.WaitlistEntry)
                        .FirstOrDefaultAsync(source => source.Id == sourceReservationId.Value && source.UserId == currentUserId && source.Status == ReservationStatus.Waitlisted);

                    if (sourceReservation != null)
                    {
                        sourceReservation.Status = ReservationStatus.Cancelled;
                        sourceReservation.DecisionAt = DateTime.UtcNow;
                        sourceReservation.DecisionNote = "Kullanıcı önerilen uygun saati seçti.";

                        if (sourceReservation.WaitlistEntry != null)
                        {
                            sourceReservation.WaitlistEntry.IsActive = false;
                        }

                        await _context.SaveChangesAsync();
                    }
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

            if (reservation.RecurringReservationSeriesId.HasValue)
            {
                TempData["ErrorMessage"] = "Tekrarlayan ders rezervasyonları tek tek iptal edilemez. Ders serisi üzerinden işlem yapılmalıdır.";
                return RedirectToAction("Details", "RecurringReservationSeries", new { id = reservation.RecurringReservationSeriesId.Value });
            }

            if (reservation.Status != ReservationStatus.Pending && reservation.Status != ReservationStatus.Waitlisted && reservation.Status != ReservationStatus.Approved)
            {
                TempData["ErrorMessage"] = "Bu rezervasyon artık iptal edilemez.";
                return RedirectToAction(nameof(Details), new { id = reservation.Id });
            }

            reservation.Status = ReservationStatus.Cancelled;
            reservation.DecisionAt = DateTime.UtcNow;
            reservation.DecisionNote = "Kullanıcı tarafından iptal edildi.";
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
            var reservation = await _context.Reservations
                .Include(reservation => reservation.Equipment)
                    .ThenInclude(equipment => equipment.Units)
                .FirstOrDefaultAsync(reservation => reservation.Id == id);

            if (reservation == null)
            {
                return NotFound();
            }

            if (reservation.RecurringReservationSeriesId.HasValue)
            {
                TempData["ErrorMessage"] = "Bu rezervasyon bir ders serisine aittir. İşlem seri üzerinden yapılmalıdır.";
                return RedirectToAction("Details", "RecurringReservationSeries", new { id = reservation.RecurringReservationSeriesId.Value });
            }

            var wasWaitlisted = reservation.Status == ReservationStatus.Waitlisted;

            if (reservation.Status != ReservationStatus.Pending &&
                reservation.Status != ReservationStatus.Waitlisted)
            {
                TempData["ErrorMessage"] = "Bu rezervasyon talebi artık onaylanamaz.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (reservation.Status == ReservationStatus.Waitlisted && !await IsRecommendedWaitlistRequestAsync(reservation))
            {
                TempData["ErrorMessage"] = "Bu talep bekleme listesinin ilk sırasında değildir.";
                return RedirectToAction(nameof(Waitlist));
            }

            bool hasMaintenanceConflict = await _context.MaintenancePeriods
                .AnyAsync(period => period.EquipmentId == reservation.EquipmentId &&
                                    !period.IsCancelled &&
                                    reservation.StartTime < period.EndTime &&
                                    reservation.EndTime > period.StartTime);

            var approvedUnitCount = await _context.Reservations
                .Where(other => other.Id != reservation.Id && other.EquipmentId == reservation.EquipmentId && other.Status == ReservationStatus.Approved && reservation.StartTime < other.EndTime && reservation.EndTime > other.StartTime)
                .SumAsync(other => (int?)other.RequestedUnitCount) ?? 0;

            var activeUnitCount = reservation.Equipment.Units.Count(unit => unit.Status == EquipmentStatus.Active);
            var hasReservationConflict = approvedUnitCount + reservation.RequestedUnitCount > activeUnitCount;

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
            var remainingUnitCount = activeUnitCount - approvedUnitCount - reservation.RequestedUnitCount;

            var overlappingPendingReservations = await _context.Reservations
                .Include(other => other.WaitlistEntry)
                .Where(other => other.Id != reservation.Id &&
                                other.EquipmentId == reservation.EquipmentId &&
                                other.Status == ReservationStatus.Pending &&
                                other.StartTime < reservation.EndTime &&
                                reservation.StartTime < other.EndTime &&
                                other.RequestedUnitCount > remainingUnitCount)
                .ToListAsync();

            foreach (var pendingReservation in overlappingPendingReservations)
            {
                pendingReservation.Status = ReservationStatus.Waitlisted;
                pendingReservation.DecisionNote = $"Talep edilen {pendingReservation.RequestedUnitCount} fiziksel cihaz için yeterli kapasite bulunmadığından bekleme listesine alındı.";


                if (pendingReservation.WaitlistEntry == null)
                {
                    _context.WaitlistEntries.Add(new WaitlistEntry
                    {
                        ReservationId = pendingReservation.Id
                    });
                }
            }

            _context.Notifications.Add(new Notification
            {
                Title = "Rezervasyon Onaylandı",
                Message = $"{reservation.Equipment.Name} cihazı için oluşturduğunuz rezervasyon talebi onaylandı.",
                Type = NotificationType.ReservationStatusChanged,
                UserId = reservation.UserId,
                ReservationId = reservation.Id
            });

            await _context.SaveChangesAsync();

            foreach (var pendingReservation in overlappingPendingReservations)
            {
                var duration = pendingReservation.EndTime - pendingReservation.StartTime;
                var nearestStart = await FindNearestAvailableTimeAsync(pendingReservation.EquipmentId, pendingReservation.StartTime, duration, pendingReservation.RequestedUnitCount);
                string suggestionMessage;

                if (nearestStart.HasValue)
                {
                    var nearestEnd = nearestStart.Value.Add(duration);
                    suggestionMessage = $" En yakın uygun zaman: {nearestStart.Value:dd.MM.yyyy HH:mm} - {nearestEnd:HH:mm}.";
                }
                else
                {
                    suggestionMessage = " Önümüzdeki 7 gün içinde uygun zaman bulunamadı.";
                }

                _context.Notifications.Add(new Notification
                {
                    Title = "Bekleme Listesine Alındınız",
                    Message = $"{reservation.Equipment.Name} cihazı için talebiniz kapasite yetersizliği nedeniyle bekleme listesine alındı.{suggestionMessage}",
                    Type = NotificationType.ReservationStatusChanged,
                    UserId = pendingReservation.UserId,
                    ReservationId = pendingReservation.Id
                });
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Rezervasyon talebi onaylandı.";
            return wasWaitlisted ? RedirectToAction(nameof(Waitlist)) : RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,LabManager")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Complete(int id)
        {
            var reservation = await _context.Reservations.FindAsync(id);

            if (reservation == null)
            {
                return NotFound();
            }

            if (reservation.Status != ReservationStatus.Approved)
            {
                TempData["ErrorMessage"] = "Yalnızca onaylanmış rezervasyonlar tamamlandı olarak işaretlenebilir.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (reservation.EndTime > DateTime.Now)
            {
                TempData["ErrorMessage"] = "Rezervasyon süresi henüz bitmedi.";
                return RedirectToAction(nameof(Details), new { id });
            }

            reservation.Status = ReservationStatus.Completed;
            reservation.DecisionAt = DateTime.UtcNow;
            reservation.DecisionNote = "Cihaz kullanımı tamamlandı.";

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Rezervasyon tamamlandı olarak işaretlendi.";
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

            if (reservation.RecurringReservationSeriesId.HasValue)
            {
                TempData["ErrorMessage"] = "Bu rezervasyon bir ders serisine aittir. İşlem seri üzerinden yapılmalıdır.";
                return RedirectToAction("Details", "RecurringReservationSeries", new { id = reservation.RecurringReservationSeriesId.Value });
            }

            var wasWaitlisted = reservation.Status == ReservationStatus.Waitlisted;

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

            if (reservation.Status == ReservationStatus.Waitlisted && !await IsRecommendedWaitlistRequestAsync(reservation))
            {
                TempData["ErrorMessage"] = "Bu talep bekleme listesinin ilk sırasında değildir.";
                return RedirectToAction(nameof(Waitlist));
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

            _context.Notifications.Add(new Notification
            {
                Title = "Rezervasyon Reddedildi",
                Message = $"Rezervasyon talebiniz reddedildi. Açıklama: {reservation.DecisionNote}",
                Type = NotificationType.ReservationStatusChanged,
                UserId = reservation.UserId,
                ReservationId = reservation.Id
            });

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Rezervasyon talebi reddedildi.";
            return wasWaitlisted ? RedirectToAction(nameof(Waitlist)) : RedirectToAction(nameof(Details), new { id });
        }

        [HttpGet]
        public async Task<IActionResult> OpenCompensationTime(int id)
        {
            var currentUserId = _userManager.GetUserId(User);

            if (currentUserId == null)
            {
                return Challenge();
            }

            var reservation = await _context.Reservations
                .FirstOrDefaultAsync(reservation => reservation.Id == id &&
                                                    reservation.UserId == currentUserId &&
                                                    reservation.Status == ReservationStatus.Cancelled &&
                                                    reservation.IsSystemCancelled);

            if (reservation == null)
            {
                return NotFound();
            }

            var activeCompensationRequest = await _context.Reservations
                .FirstOrDefaultAsync(existing => existing.CompensationSourceReservationId == reservation.Id &&
                                                 (existing.Status == ReservationStatus.Pending ||
                                                  existing.Status == ReservationStatus.Waitlisted ||
                                                  existing.Status == ReservationStatus.Approved));

            if (activeCompensationRequest != null)
            {
                TempData["ErrorMessage"] = "Bu iptal için zaten aktif bir telafi talebi bulunuyor.";
                return RedirectToAction(nameof(Details), new { id = activeCompensationRequest.Id });
            }

            var duration = reservation.EndTime - reservation.StartTime;
            var searchTime = reservation.StartTime > DateTime.Now ? reservation.StartTime : DateTime.Now;
            var nearestStart = await FindNearestAvailableTimeAsync(reservation.EquipmentId, searchTime, duration, reservation.RequestedUnitCount);

            if (!nearestStart.HasValue)
            {
                TempData["ErrorMessage"] = "Önümüzdeki 7 gün içinde uygun telafi zamanı bulunamadı.";
                return RedirectToAction(nameof(Details), new { id });
            }

            return RedirectToAction(nameof(Create), new
            {
                equipmentId = reservation.EquipmentId,
                startTime = nearestStart.Value,
                endTime = nearestStart.Value.Add(duration),
                requestedUnitCount = reservation.RequestedUnitCount,
                sourceReservationId = reservation.Id
            });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,LabManager")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkNoShow(int id)
        {
            var reservation = await _context.Reservations
                .Include(reservation => reservation.User)
                .FirstOrDefaultAsync(reservation => reservation.Id == id);

            if (reservation == null)
            {
                return NotFound();
            }

            if (reservation.Status != ReservationStatus.Approved)
            {
                TempData["ErrorMessage"] = "Yalnızca onaylanmış rezervasyonlar gelmedi olarak işaretlenebilir.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (reservation.EndTime > DateTime.Now)
            {
                TempData["ErrorMessage"] = "Rezervasyon süresi henüz bitmedi.";
                return RedirectToAction(nameof(Details), new { id });
            }

            reservation.Status = ReservationStatus.NoShow;
            reservation.DecisionAt = DateTime.UtcNow;
            reservation.DecisionNote = "Kullanıcı rezervasyonuna gelmedi.";
            reservation.User.NoShowCount++;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Rezervasyon gelmedi olarak işaretlendi.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,LabManager")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ExcuseNoShow(int id)
        {
            var reservation = await _context.Reservations
                .Include(reservation => reservation.User)
                .FirstOrDefaultAsync(reservation => reservation.Id == id);

            if (reservation == null)
            {
                return NotFound();
            }

            if (reservation.Status != ReservationStatus.NoShow)
            {
                TempData["ErrorMessage"] = "Yalnızca gelmedi olarak işaretlenen rezervasyonların mazereti kabul edilebilir.";
                return RedirectToAction(nameof(Details), new { id });
            }

            reservation.Status = ReservationStatus.ExcusedNoShow;
            reservation.DecisionAt = DateTime.UtcNow;
            reservation.DecisionNote = "Kullanıcının gelmeme mazereti kabul edildi.";

            if (reservation.User.NoShowCount > 0)
            {
                reservation.User.NoShowCount--;
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Mazeret kabul edildi ve gelmeme cezası kaldırıldı.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,LabManager")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SystemCancel(int id, string cancellationReason)
        {
            var reservation = await _context.Reservations
                .Include(reservation => reservation.Equipment)
                .FirstOrDefaultAsync(reservation => reservation.Id == id);

            if (reservation == null)
            {
                return NotFound();
            }

            if (reservation.RecurringReservationSeriesId.HasValue)
            {
                TempData["ErrorMessage"] = "Tekrarlanan ders rezervasyonları seri üzerinden iptal edilmelidir.";
                return RedirectToAction("Details", "RecurringReservationSeries", new { id = reservation.RecurringReservationSeriesId.Value });
            }

            if (reservation.Status != ReservationStatus.Approved)
            {
                TempData["ErrorMessage"] = "Yalnızca onaylanmış rezervasyonlar sistem kaynaklı iptal edilebilir.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (reservation.EndTime <= DateTime.Now)
            {
                TempData["ErrorMessage"] = "Süresi bitmiş rezervasyon sistem kaynaklı iptal edilemez.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (string.IsNullOrWhiteSpace(cancellationReason))
            {
                TempData["ErrorMessage"] = "İptal nedeni girilmelidir.";
                return RedirectToAction(nameof(Details), new { id });
            }

            reservation.Status = ReservationStatus.Cancelled;
            reservation.IsSystemCancelled = true;
            reservation.DecisionAt = DateTime.UtcNow;
            reservation.DecisionNote = "Sistem kaynaklı iptal: " + cancellationReason.Trim();

            _context.Notifications.Add(new Notification
            {
                Title = "Rezervasyon Sistem Tarafından İptal Edildi",
                Message = $"{reservation.Equipment.Name} cihazı için onaylı rezervasyonunuz iptal edildi. Neden: {cancellationReason.Trim()} Yeni bir saat talep ederken telafi önceliğiniz korunacaktır.",
                Type = NotificationType.ReservationStatusChanged,
                UserId = reservation.UserId,
                ReservationId = reservation.Id
            });

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Rezervasyon sistem kaynaklı iptal edildi.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpGet]
        public async Task<IActionResult> OpenSuggestedTime(int id)
        {
            var currentUserId = _userManager.GetUserId(User);

            if (currentUserId == null)
            {
                return Challenge();
            }

            var reservation = await _context.Reservations
                .FirstOrDefaultAsync(reservation => reservation.Id == id && reservation.UserId == currentUserId);

            if (reservation == null)
            {
                return NotFound();
            }

            if (reservation.Status != ReservationStatus.Waitlisted)
            {
                TempData["ErrorMessage"] = "Yalnızca bekleme listesindeki talepler için uygun saat aranabilir.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var duration = reservation.EndTime - reservation.StartTime;
            var nearestStart = await FindNearestAvailableTimeAsync(reservation.EquipmentId, reservation.StartTime, duration, reservation.RequestedUnitCount);

            if (!nearestStart.HasValue)
            {
                TempData["ErrorMessage"] = "Önümüzdeki 7 gün içinde uygun zaman bulunamadı.";
                return RedirectToAction("Index", "Notifications");
            }

            return RedirectToAction(nameof(Create), new
            {
                equipmentId = reservation.EquipmentId,
                startTime = nearestStart.Value,
                endTime = nearestStart.Value.Add(duration),
                requestedUnitCount = reservation.RequestedUnitCount,
                sourceReservationId = reservation.Id
            });
        }

    private async Task<DateTime?> FindNearestAvailableTimeAsync(int equipmentId, DateTime requestedStart, TimeSpan duration, int requestedUnitCount)
    {
        var activeUnitCount = await _context.EquipmentUnits
    .CountAsync(unit => unit.EquipmentId == equipmentId && unit.Status == EquipmentStatus.Active);

        if (requestedUnitCount > activeUnitCount)
        {
            return null;
        }

        var searchStart = requestedStart.AddMinutes(30);
        var searchEnd = searchStart.Date.AddDays(7).AddHours(20);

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

            var reservedUnitCount = approvedReservations
                .Where(reservation => reservation.StartTime < candidateEnd && reservation.EndTime > candidateStart)
                .Sum(reservation => reservation.RequestedUnitCount);

            var hasReservationConflict = reservedUnitCount + requestedUnitCount > activeUnitCount;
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
        var isCriticalDeadline = reservation.Deadline.HasValue && (reservation.Deadline.Value.Date - DateTime.Today).Days <= 1;
        decimal priorityTierScore = 0;

        if (isCriticalDeadline)
        {
            priorityTierScore = 500;
        }
        else if (reservation.CompensationSourceReservationId.HasValue)
        {
            priorityTierScore = 300;
        }

        var totalScore = priorityTierScore + purposeScore + deadlineScore + usageScore - noShowPenalty;

        return Math.Max(0, decimal.Round(totalScore, 2));
    }

    private async Task<bool> HasCapacityForReservationAsync(Reservation reservation)
    {
        var activeUnitCount = await _context.EquipmentUnits
            .CountAsync(unit => unit.EquipmentId == reservation.EquipmentId && unit.Status == EquipmentStatus.Active);

        if (activeUnitCount == 0 || reservation.RequestedUnitCount > activeUnitCount)
        {
            return false;
        }

        var reservedUnitCount = await _context.Reservations
            .Where(other => other.Id != reservation.Id && other.EquipmentId == reservation.EquipmentId && other.Status == ReservationStatus.Approved && other.StartTime < reservation.EndTime && other.EndTime > reservation.StartTime)
            .SumAsync(other => (int?)other.RequestedUnitCount) ?? 0;

        var hasMaintenanceConflict = await _context.MaintenancePeriods
            .AnyAsync(period => period.EquipmentId == reservation.EquipmentId && !period.IsCancelled && period.StartTime < reservation.EndTime && period.EndTime > reservation.StartTime);

        return !hasMaintenanceConflict && reservedUnitCount + reservation.RequestedUnitCount <= activeUnitCount;
    }

    private async Task<bool> IsRecommendedWaitlistRequestAsync(Reservation reservation)
    {
        var hasActiveWaitlistEntry = await _context.WaitlistEntries
            .AnyAsync(entry => entry.ReservationId == reservation.Id && entry.IsActive);

        if (!hasActiveWaitlistEntry)
        {
            return false;
        }

        if (!await HasCapacityForReservationAsync(reservation))
        {
            return false;
        }

        var competingRequests = await _context.Reservations
            .Include(candidate => candidate.WaitlistEntry)
            .Where(candidate => candidate.Id != reservation.Id && candidate.EquipmentId == reservation.EquipmentId && candidate.Status == ReservationStatus.Waitlisted && candidate.WaitlistEntry != null && candidate.WaitlistEntry.IsActive && candidate.StartTime < reservation.EndTime && candidate.EndTime > reservation.StartTime)
            .ToListAsync();

        foreach (var candidate in competingRequests)
        {
            if (!await HasCapacityForReservationAsync(candidate))
            {
                continue;
            }

            var hasHigherPriority = candidate.PriorityScore > reservation.PriorityScore || (candidate.PriorityScore == reservation.PriorityScore && candidate.CreatedAt < reservation.CreatedAt) || (candidate.PriorityScore == reservation.PriorityScore && candidate.CreatedAt == reservation.CreatedAt && candidate.Id < reservation.Id);

            if (hasHigherPriority)
            {
                return false;
            }
        }

        return true;
    }
}
