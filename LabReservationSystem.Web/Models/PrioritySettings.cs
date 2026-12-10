using System.ComponentModel.DataAnnotations;

namespace LabReservationSystem.Web.Models;

// Rezervasyon öncelik puanında kullanılan yönetilebilir ağırlıkları tutar.
public class PrioritySettings
{
    public int Id { get; set; }

    [Range(0, 1000)]
    public int ThesisWeight { get; set; } = 100;

    [Range(0, 1000)]
    public int GraduationProjectWeight { get; set; } = 90;

    [Range(0, 1000)]
    public int RecurringCourseWeight { get; set; } = 80;

    [Range(0, 1000)]
    public int ResearchWeight { get; set; } = 70;

    [Range(0, 1000)]
    public int CourseProjectWeight { get; set; } = 60;

    [Range(0, 1000)]
    public int PersonalStudyWeight { get; set; } = 30;

    [Range(0, 1000)]
    public int DeadlineProximityWeight { get; set; } = 30;

    [Range(0, 1000)]
    public int LowUsageWeight { get; set; } = 20;

    [Range(0, 1000)]
    public int NoShowPenalty { get; set; } = 25;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // İki yöneticinin ayarları aynı anda değiştirmesini kontrol eder.
    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}