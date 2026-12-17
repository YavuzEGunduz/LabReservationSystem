using LabReservationSystem.Web.Models;

namespace LabReservationSystem.Web.ViewModels;

public class ReservationPlanViewModel
{
    public int EquipmentId { get; set; }

    public string EquipmentName { get; set; } = string.Empty;

    public DateTime Date { get; set; }

    public int ActiveUnitCount { get; set; }

    public List<RequestPlanItem> Requests { get; set; } = new();

    public List<PlanResult> Results { get; set; } = new();
}

public class RequestPlanItem
{
    public Reservation Reservation { get; set; } = null!;

    public bool IsCritical { get; set; }

    public bool HasCompensation { get; set; }

    public bool IsRecommended { get; set; }

    public string Reason { get; set; } = string.Empty;
}

public class PlanResult
{
    public string Name { get; set; } = string.Empty;

    public List<int> SelectedIds { get; set; } = new();

    public int AcceptedCount { get; set; }

    public decimal AcceptanceRate { get; set; }

    public decimal TotalScore { get; set; }

    public decimal UsedDeviceHours { get; set; }
}