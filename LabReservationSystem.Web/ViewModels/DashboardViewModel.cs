using LabReservationSystem.Web.Models;

namespace LabReservationSystem.Web.ViewModels;

public class DashboardViewModel
{
    public int PendingCount { get; set; }

    public int AttendanceCount { get; set; }

    public int PendingExcuseCount { get; set; }

    public int WaitlistedCount { get; set; }

    public int PendingSeriesCount { get; set; }

    public int ActiveUnitCount { get; set; }

    public int UnavailableUnitCount { get; set; }

    public List<Reservation> PendingReservations { get; set; } = new();

    public List<Reservation> PendingExcuses { get; set; } = new();

    public List<Reservation> TodayReservations { get; set; } = new();

    public List<MaintenancePeriod> TodayMaintenancePeriods { get; set; } = new();
}
