namespace LabReservationSystem.Web.Models;

// Uygun saat bulunamayan rezervasyonun bekleme listesi kaydını temsil eder.
public class WaitlistEntry
{
    public int Id { get; set; }

    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    public DateTime? PromotedAt { get; set; }

    public bool IsActive { get; set; } = true;

    // Bekleme listesine alınan rezervasyon.
    public int ReservationId { get; set; }

    public Reservation Reservation { get; set; } = null!;
}