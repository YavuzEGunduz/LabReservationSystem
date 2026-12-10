using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.Models;

// Cihaz kullanım kapasitesinin amaçlara göre ayrılmasını temsil eder.
public class PurposeAllocation
{
    public int Id { get; set; }

    public ReservationPurpose Purpose { get; set; }

    [Range(0, 100)]
    public int AllocatedPercentage { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public int EquipmentId { get; set; }

    public Equipment Equipment { get; set; } = null!;

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}