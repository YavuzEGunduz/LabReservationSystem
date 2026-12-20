namespace LabReservationSystem.Web.ViewModels;

public class ReportViewModel
{
    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    public int TotalRequests { get; set; }

    public int ApprovedCount { get; set; }

    public int RejectedCount { get; set; }

    public int WaitlistedCount { get; set; }

    public int CompletedCount { get; set; }

    public int NoShowCount { get; set; }

    public decimal FulfillmentRate { get; set; }

    public decimal ReservedDeviceHours { get; set; }

    public decimal CompletedDeviceHours { get; set; }

    public decimal NoShowDeviceHours { get; set; }

    public int SystemCancelledCount { get; set; }

    public int UserCancelledCount { get; set; }

    public List<EquipmentReportItem> EquipmentUsage { get; set; } = new();
}

public class EquipmentReportItem
{
    public string EquipmentName { get; set; } = string.Empty;

    public int ReservationCount { get; set; }

    public decimal ReservedDeviceHours { get; set; }

    public decimal CompletedDeviceHours { get; set; }
}