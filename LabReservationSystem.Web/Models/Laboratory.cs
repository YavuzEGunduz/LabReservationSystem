using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.Models;

// Laboratuvarlara ait temel bilgileri tutar.
public class Laboratory
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(200)]
    public string? Location { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true; //Labın geçici olarak kapatıp açmak için kullanılır.

    // Laboratuvarın bulunduğu bina.
    public int? BuildingId { get; set; }

    public Building? Building { get; set; }

    //Laboratuvara bağlı cihazların listesini tutar.
    public ICollection<Equipment> EquipmentItems { get; set; }
        = new List<Equipment>();
}

