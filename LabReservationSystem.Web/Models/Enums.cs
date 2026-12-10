namespace LabReservationSystem.Web.Models;

//sistemde kullanılacak enumlar burada tanımlanır. Bu enumlar, rezervasyon durumları, rezervasyon amaçları, ekipman durumları ve bildirim türleri gibi farklı kategorilerde kullanılabilir.
public enum ReservationStatus
{
    Pending,
    Approved,
    Rejected,
    Waitlisted,
    Cancelled,
    Completed,
    NoShow
}

public enum ReservationPurpose
{
    Thesis,
    GraduationProject,
    CourseProject,
    PersonalStudy,
    Research,
    RecurringCourse
}

public enum EquipmentStatus
{
    Active,
    Maintenance,
    OutOfService
}

public enum NotificationType
{
    ReservationStatusChanged,
    WaitlistPromoted,
    UpcomingReservation,
    General
}