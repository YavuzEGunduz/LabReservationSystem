using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.Models;

public class ApplicationUser : IdentityUser
{
    [Required]
    [StringLength(100)]
    public string FullName { get; set; } = string.Empty;

    [StringLength(20)]
    public string? StudentNumber { get; set; }

    public int NoShowCount { get; set; }

    //Son 3 saatte iptal edilen onaylı rezervasyon sayısı, öncelik puanından düşülür.
    public int LateCancellationCount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Reservation> Reservations { get; set; }
    = new List<Reservation>();

    public ICollection<Notification> Notifications { get; set; }
    = new List<Notification>();

    public ICollection<RecurringReservationSeries> RecurringSeries { get; set; }
    = new List<RecurringReservationSeries>();
}