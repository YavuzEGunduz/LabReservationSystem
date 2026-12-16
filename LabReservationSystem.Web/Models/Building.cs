using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.Models;

// Laboratuvarların bulunduğu binaları temsil eder.
public class Building
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(20)]
    public string Code { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<Laboratory> Laboratories { get; set; }
        = new List<Laboratory>();
}