using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.Models;

// Bir cihaz grubuna bağlı fiziksel cihazı temsil eder.
public class EquipmentUnit
{
    public int Id { get; set; }

    [Required]
    [StringLength(50)]
    public string AssetCode { get; set; } = string.Empty;

    [StringLength(100)]
    public string? SerialNumber { get; set; }

    public EquipmentStatus Status { get; set; } = EquipmentStatus.Active;

    [StringLength(300)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int EquipmentId { get; set; }

    public Equipment Equipment { get; set; } = null!;

    public ICollection<Reservation> Reservations { get; set; }
        = new List<Reservation>();
}