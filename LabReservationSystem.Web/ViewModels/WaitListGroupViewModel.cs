using LabReservationSystem.Web.Models;

namespace LabReservationSystem.Web.ViewModels;

public class WaitlistGroupViewModel
{
    public int EquipmentId { get; set; }

    public string EquipmentName { get; set; } = string.Empty;

    public DateTime Date { get; set; }

    public List<WaitlistRequestViewModel> Requests { get; set; } = new();
}

public class WaitlistRequestViewModel
{
    public Reservation Reservation { get; set; } = null!;

    public bool IsSlotAvailable { get; set; }

    public bool IsRecommended { get; set; }

    public Reservation? BlockingReservation { get; set; }

    public MaintenancePeriod? BlockingMaintenancePeriod { get; set; }
}