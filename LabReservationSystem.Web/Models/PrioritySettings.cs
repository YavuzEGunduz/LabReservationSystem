using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.Models;

// Rezervasyon öncelik puanında kullanılan yönetilebilir ağırlıkları tutar.
public class PrioritySettings
{
    public int Id { get; set; }

    public int ThesisWeight { get; set; } = 40;

    public int GraduationProjectWeight { get; set; } = 35;

    public int RecurringCourseWeight { get; set; } = 80;

    public int ResearchWeight { get; set; } = 30;

    public int CourseProjectWeight { get; set; } = 20;

    public int PersonalStudyWeight { get; set; } = 5;

    public int DeadlineProximityWeight { get; set; } = 120;

    public int LowUsageWeight { get; set; } = 40;

    public int NoShowPenalty { get; set; } = 60;

    public int LateCancellationPenalty { get; set; } = 20;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // İki yöneticinin ayarları aynı anda değiştirmesini kontrol eder.
    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}