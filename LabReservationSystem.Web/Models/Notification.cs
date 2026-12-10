using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.Models;

// Kullanıcıya gönderilen ve veritabanında saklanan bildirimi temsil eder.
public class Notification
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(1000)]
    public string Message { get; set; } = string.Empty;

    public NotificationType Type { get; set; }
        = NotificationType.General;

    public bool IsRead { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ReadAt { get; set; }

    // Bildirimin gönderildiği kullanıcı.
    [Required]
    public string UserId { get; set; } = string.Empty;

    public ApplicationUser User { get; set; } = null!;

    // Bildirim bir rezervasyonla ilgiliyse ilgili rezervasyonu tutar.
    public int? ReservationId { get; set; }

    public Reservation? Reservation { get; set; }
}