using LabReservationSystem.Web.Models;

namespace LabReservationSystem.Web.ViewModels;

public class EquipmentDetailsViewModel
{
    public Equipment Equipment { get; set; } = null!;

    public DateTime SelectedDate { get; set; }

    public int SelectedDurationMinutes { get; set; }

    public int RequestedUnitCount { get; set; }

    public int ActiveUnitCount { get; set; }

    public List<AvailabilitySlotViewModel> Slots { get; set; } = new();

    public bool ShowUnavailable { get; set; }
}

public class AvailabilitySlotViewModel
{
    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public AvailabilitySlotStatus Status { get; set; }

    public bool IsAvailable => Status == AvailabilitySlotStatus.Available;
}

public enum AvailabilitySlotStatus
{
    Available,
    Reserved,
    Maintenance,
    Unavailable
}