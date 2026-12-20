namespace LabReservationSystem.Web.Models;

using System.ComponentModel.DataAnnotations;

//sistemde kullanılacak enumlar burada tanımlanır. Bu enumlar, rezervasyon durumları, rezervasyon amaçları, ekipman durumları ve bildirim türleri gibi farklı kategorilerde kullanılabilir.
public enum ReservationStatus
{
    [Display(Name = "Bekliyor")]
    Pending,

    [Display(Name = "Onaylandı")]
    Approved,

    [Display(Name = "Reddedildi")]
    Rejected,

    [Display(Name = "Bekleme Listesinde")]
    Waitlisted,

    [Display(Name = "İptal Edildi")]
    Cancelled,

    [Display(Name = "Tamamlandı")]
    Completed,

    [Display(Name = "Gelmedi")]
    NoShow,

    [Display(Name = "Mazeretli Gelmedi")]
    ExcusedNoShow
}

public enum ReservationPurpose
{
    [Display(Name = "Tez Çalışması")]
    Thesis,

    [Display(Name = "Bitirme Projesi")]
    GraduationProject,

    [Display(Name = "Ders Projesi")]
    CourseProject,

    [Display(Name = "Kişisel Çalışma")]
    PersonalStudy,

    [Display(Name = "Araştırma")]
    Research,

    [Display(Name = "Tekrarlayan Ders")]
    RecurringCourse
}

public enum EquipmentStatus
{
    [Display(Name = "Aktif")]
    Active,

    [Display(Name = "Bakımda")]
    Maintenance,

    [Display(Name = "Hizmet Dışı")]
    OutOfService,

    [Display(Name = "Arızalı")]
    Faulty
}

public enum ExcuseStatus
{
    [Display(Name = "İncelemede")]
    Pending,

    [Display(Name = "Kabul Edildi")]
    Accepted,

    [Display(Name = "Reddedildi")]
    Rejected
}

public enum NotificationType
{
    ReservationStatusChanged,
    WaitlistPromoted,
    UpcomingReservation,
    General
}