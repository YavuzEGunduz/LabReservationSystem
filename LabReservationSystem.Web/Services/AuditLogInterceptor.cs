using LabReservationSystem.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace LabReservationSystem.Web.Services;

//Kaydetmeden hemen önce değişen kayıtlara bakıp işlem geçmişine yazar.
public class AuditLogInterceptor : SaveChangesInterceptor
{
    private static readonly Dictionary<string, string> PropertyNames = new()
    {
        ["Name"] = "Ad",
        ["Code"] = "Kod",
        ["AssetCode"] = "Envanter Kodu",
        ["SerialNumber"] = "Seri No",
        ["Status"] = "Durum",
        ["IsActive"] = "Aktif",
        ["IsCancelled"] = "İptal",
        ["OpeningTime"] = "Açılış",
        ["ClosingTime"] = "Kapanış",
        ["MaxReservationMinutes"] = "Azami Süre",
        ["WeeklyUserQuotaHours"] = "Haftalık Sınır",
        ["Capacity"] = "Kapasite",
        ["LaboratoryId"] = "Laboratuvar No",
        ["BuildingId"] = "Bina No",
        ["StartTime"] = "Başlangıç",
        ["EndTime"] = "Bitiş",
        ["Reason"] = "Neden",
        ["Notes"] = "Not",
        ["ExcuseStatus"] = "Mazeret",
        ["LockoutEnd"] = "Hesap Kilidi",
        ["RoleId"] = "Rol",
        ["ThesisWeight"] = "Tez",
        ["GraduationProjectWeight"] = "Bitirme",
        ["RecurringCourseWeight"] = "Tekrarlanan Ders",
        ["ResearchWeight"] = "Araştırma",
        ["CourseProjectWeight"] = "Ders Projesi",
        ["PersonalStudyWeight"] = "Kişisel Çalışma",
        ["DeadlineProximityWeight"] = "Teslim Yakınlığı",
        ["LowUsageWeight"] = "Az Kullanım",
        ["NoShowPenalty"] = "Gelmeme Cezası",
        ["LateCancellationPenalty"] = "Geç İptal Cezası"
    };

    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuditLogInterceptor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var context = eventData.Context;

        if (context != null)
        {
            var userEmail = _httpContextAccessor.HttpContext?.User.Identity?.Name ?? "Sistem";
            var entries = context.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .ToList();

            foreach (var entry in entries)
            {
                var recordName = GetRecordName(entry.Entity);

                if (recordName == null)
                {
                    continue;
                }

                var description = entry.State == EntityState.Modified
                    ? await DescribeChangesAsync(entry, cancellationToken)
                    : DescribeRecord(entry);

                if (string.IsNullOrEmpty(description))
                {
                    continue;
                }

                var id = entry.Properties.FirstOrDefault(property => property.Metadata.Name == "Id");

                context.Add(new AuditLog
                {
                    UserEmail = userEmail,
                    Action = entry.State switch
                    {
                        EntityState.Added => "Ekleme",
                        EntityState.Deleted => "Silme",
                        _ => "Güncelleme"
                    },
                    RecordName = entry.Entity is ApplicationUser user
                        ? $"{recordName} ({user.Email})"
                        : entry.State == EntityState.Added || id == null ? recordName : $"{recordName} #{id.CurrentValue}",
                    Description = description.Length <= 1000 ? description : description[..1000]
                });
            }
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static string? GetRecordName(object entity)
    {
        return entity switch
        {
            Reservation => "Rezervasyon",
            RecurringReservationSeries => "Ders Serisi",
            Equipment => "Cihaz Grubu",
            EquipmentUnit => "Fiziksel Cihaz",
            MaintenancePeriod => "Bakım",
            Laboratory => "Laboratuvar",
            Building => "Bina",
            PrioritySettings => "Öncelik Ayarları",
            ApplicationUser => "Kullanıcı",
            IdentityUserRole<string> => "Kullanıcı Rolü",
            _ => null
        };
    }

    private static async Task<string> DescribeChangesAsync(EntityEntry entry, CancellationToken cancellationToken)
    {
        //Formdan gelen kayıtta eski değer yok, o yüzden veritabanından okunuyor.
        var previousValues = entry.Entity is Equipment or Laboratory or Building
            ? await entry.GetDatabaseValuesAsync(cancellationToken)
            : entry.OriginalValues;

        if (previousValues == null)
        {
            return string.Empty;
        }

        var changes = entry.Properties
            .Where(property => property.IsModified && PropertyNames.ContainsKey(property.Metadata.Name))
            .Select(property => new
            {
                Name = PropertyNames[property.Metadata.Name],
                Previous = previousValues[property.Metadata.Name],
                Current = property.CurrentValue
            })
            .Where(change => !Equals(change.Previous, change.Current))
            .Select(change => $"{change.Name}: {Format(change.Previous)} → {Format(change.Current)}");

        return string.Join(", ", changes);
    }

    private static string DescribeRecord(EntityEntry entry)
    {
        return entry.Entity switch
        {
            Reservation reservation => $"Cihaz #{reservation.EquipmentId}, {reservation.StartTime:dd.MM.yyyy HH:mm} - {reservation.EndTime:HH:mm}",
            RecurringReservationSeries series => series.CourseName,
            Equipment equipment => $"{equipment.Code} - {equipment.Name}",
            EquipmentUnit unit => unit.AssetCode,
            MaintenancePeriod period => $"Cihaz #{period.EquipmentId}, {period.StartTime:dd.MM.yyyy HH:mm} - {period.EndTime:dd.MM.yyyy HH:mm}",
            Laboratory laboratory => laboratory.Name,
            Building building => $"{building.Code} - {building.Name}",
            ApplicationUser user => user.Email ?? string.Empty,
            IdentityUserRole<string> userRole => DescribeRole(entry.Context, userRole),
            PrioritySettings => "Varsayılan ayarlar kaydedildi.",
            _ => string.Empty
        };
    }

    private static string DescribeRole(DbContext context, IdentityUserRole<string> userRole)
    {
        var user = context.ChangeTracker.Entries<ApplicationUser>()
            .FirstOrDefault(entry => entry.Entity.Id == userRole.UserId)?.Entity.Email ?? userRole.UserId;
        var role = context.ChangeTracker.Entries<IdentityRole>()
            .FirstOrDefault(entry => entry.Entity.Id == userRole.RoleId)?.Entity.Name ?? userRole.RoleId;

        return $"{user}: {role}";
    }

    private static string Format(object? value)
    {
        return value switch
        {
            null => "-",
            true => "Evet",
            false => "Hayır",
            DateTime date => date.ToString("dd.MM.yyyy HH:mm"),
            DateTimeOffset date => date.LocalDateTime.ToString("dd.MM.yyyy HH:mm"),
            TimeSpan time => time.ToString(@"hh\:mm"),
            Enum option => option.GetType().GetField(option.ToString())?.GetCustomAttribute<DisplayAttribute>()?.Name ?? option.ToString(),
            _ => value.ToString() ?? "-"
        };
    }
}
