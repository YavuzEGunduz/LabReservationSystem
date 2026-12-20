using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.Models;

//Kim neyi ne zaman değiştirdi, onu tutar.
public class AuditLog
{
    public int Id { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Required]
    [StringLength(256)]
    public string UserEmail { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string Action { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string RecordName { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }
}
