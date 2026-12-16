using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.Models;

// Belirli bir tarih aralığında her hafta tekrarlanan ders rezervasyonunu temsil eder.
public class RecurringReservationSeries
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string CourseName { get; set; } = string.Empty;

    [StringLength(30)]
    public string? CourseCode { get; set; }

    // İlk dersin tarih ve saatini belirtir.
    public DateTime FirstStartTime { get; set; }

    // Haftalık tekrarların sona ereceği tarihi belirtir.
    public DateTime EndDate { get; set; }

    [Range(15, 1440)]
    public int DurationMinutes { get; set; } = 60;

    [Range(1, 100)]
    public int ParticipantCount { get; set; } = 1;

    [Range(1, 100)]
    public int RequestedUnitCount { get; set; } = 1;

    public ReservationStatus Status { get; set; }
        = ReservationStatus.Pending;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Tekrarlanan rezervasyonu oluşturan öğretim üyesi.
    [Required]
    public string FacultyUserId { get; set; } = string.Empty;

    public ApplicationUser FacultyUser { get; set; } = null!;

    // Ders için kullanılacak cihaz.
    public int EquipmentId { get; set; }

    public Equipment Equipment { get; set; } = null!;

    // Bu seriden üretilen haftalık rezervasyonlar.
    public ICollection<Reservation> Reservations { get; set; }
        = new List<Reservation>();
}