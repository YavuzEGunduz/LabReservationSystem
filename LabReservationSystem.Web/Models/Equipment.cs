using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.Models;

//Rezervasyon yapılabilecek laboratuvar cihazlarını temsil eder.
public class Equipment
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string Code { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Range(1, 100)]
    public int Capacity { get; set; } = 1;

    [Range(15, 1440)]
    public int MaxReservationMinutes { get; set; } = 240;

    [Range(1, 168)]
    public int WeeklyUserQuotaHours { get; set; } = 8;

    public EquipmentStatus Status { get; set; } = EquipmentStatus.Active;

    //Cihazın gün içinde rezerve edilebildiği saatler.
    public TimeSpan OpeningTime { get; set; } = new(8, 0, 0);

    public TimeSpan ClosingTime { get; set; } = new(20, 0, 0);

    //Cihazın bağlı olduğu laboratuvarın yabancı anahtarıdır.
    public int LaboratoryId { get; set; }

    //Entity Framework üzerinden laboratuvar bilgisine ulaşmayı sağlar.
    public Laboratory Laboratory { get; set; } = null!;

    //Cihaza tanımlanan bakım zamanlarını tutar.
    public ICollection<MaintenancePeriod> MaintenancePeriods { get; set; }
        = new List<MaintenancePeriod>();

    public ICollection<Reservation> Reservations { get; set; }
    = new List<Reservation>();

    public ICollection<RecurringReservationSeries> RecurringSeries { get; set; }
    = new List<RecurringReservationSeries>();
    public ICollection<PurposeAllocation> PurposeAllocations { get; set; }
        = new List<PurposeAllocation>();
    public ICollection<EquipmentUnit> Units { get; set; }
    = new List<EquipmentUnit>();
}
