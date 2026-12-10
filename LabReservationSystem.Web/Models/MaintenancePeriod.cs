using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.Models;

//Bir cihazın kullanılamayacağı bakım zaman aralığını temsil eder.
public class MaintenancePeriod
{
    public int Id { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    [StringLength(300)]
    public string? Reason { get; set; }

    public bool IsCancelled { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    //Bakım kaydının hangi cihaza ait olduğunu belirtir.
    public int EquipmentId { get; set; }

    public Equipment Equipment { get; set; } = null!;

}