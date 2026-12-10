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

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}