
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LabReservationSystem.Web.Models;
using LabReservationSystem.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using LabReservationSystem.Web.ViewModels;
using LabReservationSystem.Web.Services;
using System.Data;
using Microsoft.Data.SqlClient;

[Authorize]
public class ReservationsController : Controller
{
    private const int PageSize = 25;
    private static readonly TimeSpan LateCancellationWindow = TimeSpan.FromHours(3);

    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly EquipmentUnitAssignmentService _assignmentService;

    public ReservationsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        EquipmentUnitAssignmentService assignmentService)
    {
        _context = context;
        _userManager = userManager;
        _assignmentService = assignmentService;
    }

    // GET: RESERVATIONS
    public async Task<IActionResult> Index(string filter = "active", ReservationStatus? status = null, string? search = null, int? equipmentId = null, int? laboratoryId = null, ReservationPurpose? purpose = null, DateTime? startDate = null, DateTime? endDate = null, bool systemCancelledOnly = false, int pageNumber = 1)
    {
        var reservations = _context.Reservations
            .Include(reservation => reservation.Equipment)
            .Include(reservation => reservation.User)
            .Include(reservation => reservation.AssignedUnits)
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

        var currentTime = DateTime.Now;
        var attendanceCutoff = currentTime.AddHours(-24);
        var selectedFilter = (filter ?? "active").ToLowerInvariant();

        if (selectedFilter is not ("active" or "attendance" or "history"))
        {
            selectedFilter = "active";
        }

        if (!canManage && selectedFilter == "attendance")
        {
            selectedFilter = "active";
        }

        ViewBag.Filter = selectedFilter;
        ViewBag.ActiveCount = await reservations.CountAsync(reservation =>
            ((reservation.Status == ReservationStatus.Pending || reservation.Status == ReservationStatus.Waitlisted) &&
             reservation.StartTime > currentTime) ||
            (reservation.Status == ReservationStatus.Approved &&
             (canManage ? reservation.EndTime > currentTime : true)));
        ViewBag.AttendanceCount = canManage
            ? await reservations.CountAsync(reservation =>
                reservation.Status == ReservationStatus.Approved &&
                reservation.EndTime <= currentTime &&
                reservation.EndTime > attendanceCutoff)
            : 0;
        ViewBag.HistoryCount = await reservations.CountAsync(reservation =>
            reservation.Status == ReservationStatus.Completed ||
            reservation.Status == ReservationStatus.NoShow ||
            reservation.Status == ReservationStatus.ExcusedNoShow ||
            reservation.Status == ReservationStatus.Rejected ||
            reservation.Status == ReservationStatus.Cancelled ||
            ((reservation.Status == ReservationStatus.Pending || reservation.Status == ReservationStatus.Waitlisted) &&
             reservation.StartTime <= currentTime));

        ViewBag.HistoryStatusOptions = new SelectList(new[]
        {
            new { Value = ReservationStatus.Completed.ToString(), Text = "Tamamlandı" },
            new { Value = ReservationStatus.NoShow.ToString(), Text = "Gelmedi" },
            new { Value = ReservationStatus.ExcusedNoShow.ToString(), Text = "Mazeretli Gelmedi" },
            new { Value = ReservationStatus.Rejected.ToString(), Text = "Reddedildi" },
            new { Value = ReservationStatus.Cancelled.ToString(), Text = "İptal Edildi" }
        }, "Value", "Text", status?.ToString());

        switch (selectedFilter)
        {
            case "attendance":
                reservations = reservations.Where(reservation =>
                    reservation.Status == ReservationStatus.Approved &&
                    reservation.EndTime <= currentTime &&
                    reservation.EndTime > attendanceCutoff);
                break;

            case "history":
                reservations = reservations.Where(reservation =>
                    reservation.Status == ReservationStatus.Completed ||
                    reservation.Status == ReservationStatus.NoShow ||
                    reservation.Status == ReservationStatus.ExcusedNoShow ||
                    reservation.Status == ReservationStatus.Rejected ||
                    reservation.Status == ReservationStatus.Cancelled ||
                    ((reservation.Status == ReservationStatus.Pending || reservation.Status == ReservationStatus.Waitlisted) &&
                     reservation.StartTime <= currentTime));

                if (status.HasValue)
                {
                    reservations = reservations.Where(reservation => reservation.Status == status.Value);
                }
                break;

            default:
                reservations = reservations.Where(reservation =>
                    ((reservation.Status == ReservationStatus.Pending || reservation.Status == ReservationStatus.Waitlisted) &&
                     reservation.StartTime > currentTime) ||
                    (reservation.Status == ReservationStatus.Approved &&
                     (canManage ? reservation.EndTime > currentTime : true)));
                break;
        }

        if (canManage && !string.IsNullOrWhiteSpace(search))
        {
            var searchText = search.Trim();
            reservations = reservations.Where(reservation =>
                reservation.User.FullName.Contains(searchText) ||
                (reservation.User.Email != null && reservation.User.Email.Contains(searchText)) ||
                (reservation.User.StudentNumber != null && reservation.User.StudentNumber.Contains(searchText)));
        }

        if (equipmentId.HasValue)
        {
            reservations = reservations.Where(reservation => reservation.EquipmentId == equipmentId.Value);
        }

        if (laboratoryId.HasValue)
        {
            reservations = reservations.Where(reservation => reservation.Equipment.LaboratoryId == laboratoryId.Value);
        }

        if (purpose.HasValue)
        {
            reservations = reservations.Where(reservation => reservation.Purpose == purpose.Value);
        }

        if (startDate.HasValue)
        {
            var rangeStart = startDate.Value.Date;
            reservations = reservations.Where(reservation => reservation.StartTime >= rangeStart);
        }

        if (endDate.HasValue)
        {
            var rangeEnd = endDate.Value.Date.AddDays(1);
            reservations = reservations.Where(reservation => reservation.StartTime < rangeEnd);
        }

        if (selectedFilter == "history" && systemCancelledOnly)
        {
            reservations = reservations.Where(reservation => reservation.IsSystemCancelled);
        }

        var totalCount = await reservations.CountAsync();
        var pageCount = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
        var currentPage = Math.Clamp(pageNumber, 1, pageCount);

        ViewBag.Search = search;
        ViewBag.StartDate = startDate?.ToString("yyyy-MM-dd");
        ViewBag.EndDate = endDate?.ToString("yyyy-MM-dd");
        ViewBag.SystemCancelledOnly = systemCancelledOnly;
        ViewBag.TotalCount = totalCount;
        ViewBag.PageCount = pageCount;
        ViewBag.CurrentPage = currentPage;
        ViewBag.PurposeFilter = purpose;
        ViewBag.EquipmentOptions = new SelectList(
            await _context.Equipment.OrderBy(equipment => equipment.Name)
                .Select(equipment => new { equipment.Id, Text = equipment.Code + " - " + equipment.Name })
                .ToListAsync(), "Id", "Text", equipmentId);
        ViewBag.LaboratoryOptions = new SelectList(
            await _context.Laboratories.OrderBy(laboratory => laboratory.Name)
                .Select(laboratory => new { laboratory.Id, laboratory.Name })
                .ToListAsync(), "Id", "Name", laboratoryId);

        var orderedReservations = selectedFilter switch
        {
            "history" => reservations
                .OrderByDescending(reservation => reservation.StartTime),
            "attendance" => reservations
                .OrderBy(reservation => reservation.EndTime),
            _ => reservations
                .OrderBy(reservation => reservation.Status == ReservationStatus.Pending ? 0 : 1)
                .ThenBy(reservation => reservation.Equipment.Name)
                .ThenBy(reservation => reservation.StartTime)
                .ThenByDescending(reservation => reservation.PriorityScore)
                .ThenBy(reservation => reservation.CreatedAt)
        };

        return View(await orderedReservations
            .ThenBy(reservation => reservation.Id)
            .Skip((currentPage - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync());
    }

    // GET: RESERVATIONS/Waitlist
    [Authorize(Roles = "Admin,LabManager")]
    public async Task<IActionResult> Waitlist()
    {
        var waitingReservations = await _context.Reservations
            .Include(reservation => reservation.User)
            .Include(reservation => reservation.Equipment)
                .ThenInclude(equipment => equipment.Units)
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
            .Include(reservation => reservation.AssignedUnits)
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
            .Where(equipment => equipment.Status == EquipmentStatus.Active &&
                                equipment.Laboratory.IsActive &&
                                equipment.Laboratory.Building != null &&
                                equipment.Laboratory.Building.IsActive)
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
                .Include(equipment => equipment.Laboratory)
                    .ThenInclude(laboratory => laboratory.Building)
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

                if (!equipment.Laboratory.IsActive || equipment.Laboratory.Building is not { IsActive: true })
                {
                    ModelState.AddModelError(nameof(Reservation.EquipmentId), "Cihazın bulunduğu bina veya laboratuvar kullanıma açık değildir.");
                }

                var openingDateTime = reservation.StartTime.Date.Add(equipment.OpeningTime);
                var closingDateTime = reservation.StartTime.Date.Add(equipment.ClosingTime);

                if (reservation.StartTime < openingDateTime ||
                    reservation.EndTime > closingDateTime ||
                    reservation.EndTime.Date != reservation.StartTime.Date)
                {
                    ModelState.AddModelError(nameof(Reservation.StartTime),
                        $"Bu cihaz yalnızca {equipment.OpeningTime:hh\\:mm} - {equipment.ClosingTime:hh\\:mm} saatleri arasında rezerve edilebilir.");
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
                .Where(equipment => equipment.Status == EquipmentStatus.Active &&
                                    equipment.Laboratory.IsActive &&
                                    equipment.Laboratory.Building != null &&
                                    equipment.Laboratory.Building.IsActive)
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

            if (reservation.StartTime <= DateTime.Now)
            {
                TempData["ErrorMessage"] = "Başlangıç zamanı geçmiş rezervasyonlar iptal edilemez.";
                return RedirectToAction(nameof(Details), new { id = reservation.Id });
            }

            if (reservation.Status != ReservationStatus.Pending && reservation.Status != ReservationStatus.Waitlisted && reservation.Status != ReservationStatus.Approved)
            {
                TempData["ErrorMessage"] = "Bu rezervasyon artık iptal edilemez.";
                return RedirectToAction(nameof(Details), new { id = reservation.Id });
            }

            var wasApproved = reservation.Status == ReservationStatus.Approved;
            var isLateCancellation = wasApproved && reservation.StartTime <= DateTime.Now.Add(LateCancellationWindow);

            reservation.Status = ReservationStatus.Cancelled;
            reservation.DecisionAt = DateTime.UtcNow;
            reservation.DecisionNote = "Kullanıcı tarafından iptal edildi.";

            if (isLateCancellation)
            {
                reservation.DecisionNote = "Kullanıcı tarafından başlangıca 3 saatten az kala iptal edildi.";
                var currentUser = await _userManager.GetUserAsync(User);

                if (currentUser != null)
                {
                    currentUser.LateCancellationCount++;
                }
            }

            var waitlistEntry = await _context.WaitlistEntries
                .FirstOrDefaultAsync(entry => entry.ReservationId == reservation.Id && entry.IsActive);

            if (waitlistEntry != null)
            {
                waitlistEntry.IsActive = false;
            }

            await _context.SaveChangesAsync();

            if (wasApproved)
            {
                await NotifyAvailableCapacityAsync(reservation);
            }

            TempData["SuccessMessage"] = isLateCancellation
                ? "Rezervasyon iptal edildi. Geç iptal nedeniyle sonraki taleplerinizin öncelik puanı düşecektir."
                : "Rezervasyon iptal edildi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [Authorize(Roles = "Admin,LabManager")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            try
            {
                return await ApproveReservationAsync(id);
            }
            //İki yetkili aynı anda onaylarsa SQL Server birini geri çevirir, ona tekrar denemesi söylenir.
            catch (Exception exception) when (exception is DbUpdateConcurrencyException || exception.GetBaseException() is SqlException { Number: 1205 })
            {
                TempData["ErrorMessage"] = "Bu sırada başka bir yetkili işlem yaptı. Güncel durumu kontrol edip tekrar deneyin.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        private async Task<IActionResult> ApproveReservationAsync(int id)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var reservation = await _context.Reservations
                .Include(reservation => reservation.Equipment)
                    .ThenInclude(equipment => equipment.Units)
                .Include(reservation => reservation.Equipment)
                    .ThenInclude(equipment => equipment.Laboratory)
                        .ThenInclude(laboratory => laboratory.Building)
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

            if (reservation.StartTime <= DateTime.Now)
            {
                TempData["ErrorMessage"] = "Başlangıç zamanı geçmiş rezervasyon talepleri onaylanamaz.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var wasWaitlisted = reservation.Status == ReservationStatus.Waitlisted;

            if (reservation.Status != ReservationStatus.Pending &&
                reservation.Status != ReservationStatus.Waitlisted)
            {
                TempData["ErrorMessage"] = "Bu rezervasyon talebi artık onaylanamaz.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (reservation.Equipment.Status != EquipmentStatus.Active ||
                !reservation.Equipment.Laboratory.IsActive ||
                reservation.Equipment.Laboratory.Building is not { IsActive: true })
            {
                TempData["ErrorMessage"] = "Cihazın bulunduğu bina veya laboratuvar kullanıma açık değildir.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var daysSinceMonday = ((int)reservation.StartTime.DayOfWeek + 6) % 7;
            var weekStart = reservation.StartTime.Date.AddDays(-daysSinceMonday);
            var weekEnd = weekStart.AddDays(7);
            var usedWeeklyHours = await _context.Reservations
                .Where(existing => existing.Id != reservation.Id &&
                                   existing.UserId == reservation.UserId &&
                                   existing.EquipmentId == reservation.EquipmentId &&
                                   (existing.Status == ReservationStatus.Approved || existing.Status == ReservationStatus.Completed) &&
                                   existing.StartTime < weekEnd && existing.EndTime > weekStart)
                .SumAsync(existing => (double?)(EF.Functions.DateDiffMinute(existing.StartTime, existing.EndTime))) ?? 0;
            var requestedHours = (reservation.EndTime - reservation.StartTime).TotalHours;

            if (usedWeeklyHours / 60d + requestedHours > reservation.Equipment.WeeklyUserQuotaHours)
            {
                TempData["ErrorMessage"] = "Bu talep onaylandığında kullanıcının haftalık cihaz kullanım sınırı aşılacaktır.";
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

            var hasUserConflict = await _context.Reservations.AnyAsync(other =>
                other.Id != reservation.Id &&
                other.UserId == reservation.UserId &&
                other.Status == ReservationStatus.Approved &&
                other.StartTime < reservation.EndTime &&
                other.EndTime > reservation.StartTime);

            if (hasMaintenanceConflict || hasReservationConflict || hasUserConflict)
            {
                TempData["ErrorMessage"] = hasUserConflict
                    ? "Kullanıcının aynı zaman aralığında başka bir onaylı rezervasyonu bulunmaktadır."
                    : "Bu zaman aralığında cihaz uygun olmadığı için talep onaylanamadı.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var decisionTime = DateTime.UtcNow;

            reservation.Status = ReservationStatus.Approved;
            reservation.DecisionAt = decisionTime;
            reservation.DecisionNote = "Talep onaylandı.";
            await _assignmentService.AssignAsync(reservation.EquipmentId, new List<Reservation> { reservation });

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
                Message = $"{reservation.Equipment.Name} cihazı için oluşturduğunuz rezervasyon talebi onaylandı. Size ayrılan cihazlar: {reservation.AssignedUnitCodes}",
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

            await transaction.CommitAsync();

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

            if (reservation.StartTime <= DateTime.Now)
            {
                TempData["ErrorMessage"] = "Başlangıç zamanı geçmiş rezervasyon talepleri reddedilemez.";
                return RedirectToAction(nameof(Details), new { id });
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

            if (reservation.EndTime <= DateTime.Now.AddHours(-24))
            {
                TempData["ErrorMessage"] = "Katılım kontrol süresi dolduğu için rezervasyon artık gelmedi olarak işaretlenemez.";
                return RedirectToAction(nameof(Details), new { id });
            }

            reservation.Status = ReservationStatus.NoShow;
            reservation.DecisionAt = DateTime.UtcNow;
            reservation.DecisionNote = "Kullanıcı rezervasyonuna gelmedi.";
            reservation.User.NoShowCount++;

            _context.Notifications.Add(new Notification
            {
                Title = "Rezervasyona Gelmediniz",
                Message = $"{reservation.StartTime:dd.MM.yyyy HH:mm} rezervasyonunuza gelmediğiniz işaretlendi. Geçerli bir mazeretiniz varsa rezervasyon detayından bildirebilirsiniz.",
                Type = NotificationType.ReservationStatusChanged,
                UserId = reservation.UserId,
                ReservationId = reservation.Id
            });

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

            if (reservation.ExcuseText != null)
            {
                reservation.ExcuseStatus = ExcuseStatus.Accepted;
            }

            _context.Notifications.Add(new Notification
            {
                Title = "Mazeretiniz Kabul Edildi",
                Message = $"{reservation.StartTime:dd.MM.yyyy HH:mm} rezervasyonu için mazeretiniz kabul edildi ve gelmeme cezası kaldırıldı.",
                Type = NotificationType.ReservationStatusChanged,
                UserId = reservation.UserId,
                ReservationId = reservation.Id
            });

            if (reservation.User.NoShowCount > 0)
            {
                reservation.User.NoShowCount--;
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Mazeret kabul edildi ve gelmeme cezası kaldırıldı.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitExcuse(int id, string excuseText)
        {
            var currentUserId = _userManager.GetUserId(User);
            var reservation = await _context.Reservations
                .Include(reservation => reservation.Equipment)
                .FirstOrDefaultAsync(reservation => reservation.Id == id && reservation.UserId == currentUserId);

            if (reservation == null)
            {
                return NotFound();
            }

            if (reservation.Status != ReservationStatus.NoShow || reservation.ExcuseStatus.HasValue)
            {
                TempData["ErrorMessage"] = "Bu rezervasyon için mazeret bildirilemez.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (string.IsNullOrWhiteSpace(excuseText) || excuseText.Trim().Length > 1000)
            {
                TempData["ErrorMessage"] = "Mazeret açıklaması 1 ile 1000 karakter arasında olmalıdır.";
                return RedirectToAction(nameof(Details), new { id });
            }

            reservation.ExcuseText = excuseText.Trim();
            reservation.ExcuseStatus = ExcuseStatus.Pending;
            reservation.ExcuseSubmittedAt = DateTime.UtcNow;

            await AddManagerNotificationsAsync(
                "Mazeret Bildirildi",
                $"{reservation.Equipment.Name} cihazının {reservation.StartTime:dd.MM.yyyy HH:mm} rezervasyonu için mazeret bildirildi.",
                reservation.Id);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Mazeretiniz incelenmek üzere gönderildi.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,LabManager")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectExcuse(int id)
        {
            var reservation = await _context.Reservations.FindAsync(id);

            if (reservation == null)
            {
                return NotFound();
            }

            if (reservation.Status != ReservationStatus.NoShow || reservation.ExcuseStatus != ExcuseStatus.Pending)
            {
                TempData["ErrorMessage"] = "İncelenmeyi bekleyen bir mazeret bulunmuyor.";
                return RedirectToAction(nameof(Details), new { id });
            }

            reservation.ExcuseStatus = ExcuseStatus.Rejected;

            _context.Notifications.Add(new Notification
            {
                Title = "Mazeretiniz Reddedildi",
                Message = $"{reservation.StartTime:dd.MM.yyyy HH:mm} rezervasyonu için bildirdiğiniz mazeret kabul edilmedi.",
                Type = NotificationType.ReservationStatusChanged,
                UserId = reservation.UserId,
                ReservationId = reservation.Id
            });

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Mazeret reddedildi.";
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

    //İptalle yer açılınca bekleme listesindeki uygun ilk talep yetkililere haber verilir.
    private async Task NotifyAvailableCapacityAsync(Reservation cancelledReservation)
    {
        var now = DateTime.Now;
        var waitingReservations = await _context.Reservations
            .Include(reservation => reservation.Equipment)
            .Where(reservation => reservation.EquipmentId == cancelledReservation.EquipmentId &&
                                  reservation.Status == ReservationStatus.Waitlisted &&
                                  reservation.StartTime > now &&
                                  reservation.StartTime < cancelledReservation.EndTime &&
                                  reservation.EndTime > cancelledReservation.StartTime)
            .OrderByDescending(reservation => reservation.PriorityScore)
            .ThenBy(reservation => reservation.CreatedAt)
            .ToListAsync();

        foreach (var waitingReservation in waitingReservations)
        {
            if (await IsRecommendedWaitlistRequestAsync(waitingReservation))
            {
                await AddManagerNotificationsAsync(
                    "Bekleme Listesi İçin Kapasite Açıldı",
                    $"{waitingReservation.Equipment.Name} cihazında {waitingReservation.StartTime:dd.MM.yyyy HH:mm} - {waitingReservation.EndTime:HH:mm} aralığı açıldı. Sıradaki talep bekleme listesinden onaylanabilir.",
                    waitingReservation.Id);
                await _context.SaveChangesAsync();
                return;
            }
        }
    }

    private async Task AddManagerNotificationsAsync(string title, string message, int reservationId)
    {
        var admins = await _userManager.GetUsersInRoleAsync("Admin");
        var labManagers = await _userManager.GetUsersInRoleAsync("LabManager");

        foreach (var managerId in admins.Concat(labManagers).Select(manager => manager.Id).Distinct())
        {
            _context.Notifications.Add(new Notification
            {
                Title = title,
                Message = message,
                Type = NotificationType.General,
                UserId = managerId,
                ReservationId = reservationId
            });
        }
    }

    private async Task<DateTime?> FindNearestAvailableTimeAsync(int equipmentId, DateTime requestedStart, TimeSpan duration, int requestedUnitCount)
    {
        var equipment = await _context.Equipment
            .Include(item => item.Units)
            .Include(item => item.Laboratory)
                .ThenInclude(laboratory => laboratory.Building)
            .FirstOrDefaultAsync(item => item.Id == equipmentId);

        if (equipment == null || equipment.Status != EquipmentStatus.Active ||
            !equipment.Laboratory.IsActive || equipment.Laboratory.Building is not { IsActive: true })
        {
            return null;
        }

        var activeUnitCount = equipment.Units.Count(unit => unit.Status == EquipmentStatus.Active);

        if (requestedUnitCount > activeUnitCount)
        {
            return null;
        }

        var searchStart = requestedStart.AddMinutes(30);
        var searchEnd = searchStart.Date.AddDays(8).Add(equipment.ClosingTime);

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
            var openingTime = candidateStart.Date.Add(equipment.OpeningTime);
            var closingTime = candidateStart.Date.Add(equipment.ClosingTime);
            var candidateEnd = candidateStart.Add(duration);

            if (candidateStart < openingTime)
            {
                candidateStart = openingTime;
                continue;
            }

            if (candidateEnd > closingTime)
            {
                candidateStart = candidateStart.Date.AddDays(1).Add(equipment.OpeningTime);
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
        var lateCancellationPenalty = user.LateCancellationCount * settings.LateCancellationPenalty;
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

        var totalScore = priorityTierScore + purposeScore + deadlineScore + usageScore - noShowPenalty - lateCancellationPenalty;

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
