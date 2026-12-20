using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.Models;

// Kullanıcının bir cihaz için oluşturduğu rezervasyon talebini temsil eder.
public class Reservation
{
    public int Id { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public ReservationPurpose Purpose { get; set; }

    [StringLength(200)]
    public string? ProjectTitle { get; set; }

    public DateTime? Deadline { get; set; }

    [Range(1, 100)]
    public int ParticipantCount { get; set; } = 1;

    [Range(1, 100)]
    public int RequestedUnitCount { get; set; } = 1;

    public ReservationStatus Status { get; set; }
        = ReservationStatus.Pending;

    public decimal PriorityScore { get; set; }

    [StringLength(500)]
    public string? DecisionNote { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? DecisionAt { get; set; }

    //Rezervasyonu oluşturan kullanıcı.
    [Required]
    public string UserId { get; set; } = string.Empty;

    public ApplicationUser User { get; set; } = null!;

    //Rezervasyon yapılan cihaz.
    public int EquipmentId { get; set; }

    public Equipment Equipment { get; set; } = null!;

    //Aynı kayıt üzerinde eş zamanlı değişiklik yapılmasını kontrol eder.
    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    //Rezervasyon bekleme listesindeyse ilgili kaydı tutar.
    public WaitlistEntry? WaitlistEntry { get; set; }

    // Rezervasyon haftalık bir seriden üretildiyse seri bilgisini tutar.
    public int? RecurringReservationSeriesId { get; set; }

    public RecurringReservationSeries? RecurringReservationSeries { get; set; }

    // Rezervasyonun cihaz arızası, bakım veya laboratuvar kapanması nedeniyle iptal edildiğini belirtir.
    public bool IsSystemCancelled { get; set; }

    // Bu talep sistem tarafından iptal edilen hangi rezervasyonun yerine oluşturuldu?
    public int? CompensationSourceReservationId { get; set; }

    //Onay anında rezervasyona verilen fiziksel cihazlar.
    public ICollection<EquipmentUnit> AssignedUnits { get; set; }
        = new List<EquipmentUnit>();

    public string AssignedUnitCodes => string.Join(", ", AssignedUnits
        .Select(unit => unit.AssetCode)
        .OrderBy(code => code));

    //Gelinmeyen rezervasyon için öğrencinin yazdığı mazeret.
    [StringLength(1000)]
    public string? ExcuseText { get; set; }

    public ExcuseStatus? ExcuseStatus { get; set; }

    public DateTime? ExcuseSubmittedAt { get; set; }

    //Hatırlatma iki kere gitmesin diye gönderilme zamanı tutulur.
    public DateTime? ReminderSentAt { get; set; }
}