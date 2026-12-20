using LabReservationSystem.Web.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LabReservationSystem.Web.Data
{
    public class ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : IdentityDbContext<ApplicationUser>(options)
    {
        public DbSet<LabReservationSystem.Web.Models.Building> Building { get; set; } = default!;
        public DbSet<Laboratory> Laboratories { get; set; } = null!;

        public DbSet<Equipment> Equipment { get; set; } = null!;

        public DbSet<MaintenancePeriod> MaintenancePeriods { get; set; }
            = null!;

        public DbSet<Reservation> Reservations { get; set; } = null!;

        public DbSet<WaitlistEntry> WaitlistEntries { get; set; } = null!;

        public DbSet<Notification> Notifications { get; set; } = null!;

        public DbSet<RecurringReservationSeries> RecurringReservationSeries
        { get; set; } = null!;

        public DbSet<PrioritySettings> PrioritySettings { get; set; } = null!;

        public DbSet<PurposeAllocation> PurposeAllocations { get; set; }
            = null!;

        public DbSet<EquipmentUnit> EquipmentUnits { get; set; } = null!;

        public DbSet<AuditLog> AuditLogs { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Her cihaz kodu benzersiz olmalıdır.
            modelBuilder.Entity<Equipment>()
                .HasIndex(equipment => equipment.Code)
                .IsUnique();

            // Aynı cihaz ve kullanım amacı için yalnızca bir kayıt olabilir.
            modelBuilder.Entity<PurposeAllocation>()
                .HasIndex(allocation => new
                {
                    allocation.EquipmentId,
                    allocation.Purpose
                })
                .IsUnique();

            // Öncelik puanı virgülden sonra iki basamakla saklanır.
            modelBuilder.Entity<Reservation>()
                .Property(reservation => reservation.PriorityScore)
                .HasPrecision(10, 2);

            // Bir laboratuvarın birden fazla cihazı olabilir.
            modelBuilder.Entity<Equipment>()
                .HasOne(equipment => equipment.Laboratory)
                .WithMany(laboratory => laboratory.EquipmentItems)
                .HasForeignKey(equipment => equipment.LaboratoryId)
                .OnDelete(DeleteBehavior.Restrict);

            // Bir kullanıcının birden fazla rezervasyonu olabilir.
            modelBuilder.Entity<Reservation>()
                .HasOne(reservation => reservation.User)
                .WithMany(user => user.Reservations)
                .HasForeignKey(reservation => reservation.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Bir cihazın birden fazla rezervasyonu olabilir.
            modelBuilder.Entity<Reservation>()
                .HasOne(reservation => reservation.Equipment)
                .WithMany(equipment => equipment.Reservations)
                .HasForeignKey(reservation => reservation.EquipmentId)
                .OnDelete(DeleteBehavior.Restrict);

            // Bir rezervasyonun en fazla bir bekleme kaydı olabilir.
            modelBuilder.Entity<Reservation>()
                .HasOne(reservation => reservation.WaitlistEntry)
                .WithOne(waitlist => waitlist.Reservation)
                .HasForeignKey<WaitlistEntry>(
                    waitlist => waitlist.ReservationId)
                .OnDelete(DeleteBehavior.Cascade);

            // Kullanıcının bildirimleri kullanıcı silinirse silinir.
            modelBuilder.Entity<Notification>()
                .HasOne(notification => notification.User)
                .WithMany(user => user.Notifications)
                .HasForeignKey(notification => notification.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // Rezervasyon silinirse bildirim korunur ve bağlantısı boş yapılır.
            modelBuilder.Entity<Notification>()
                .HasOne(notification => notification.Reservation)
                .WithMany()
                .HasForeignKey(notification => notification.ReservationId)
                .OnDelete(DeleteBehavior.SetNull);

            // Tekrarlanan seriyi oluşturan öğretim üyesi.
            modelBuilder.Entity<RecurringReservationSeries>()
                .HasOne(series => series.FacultyUser)
                .WithMany(user => user.RecurringSeries)
                .HasForeignKey(series => series.FacultyUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Tekrarlanan serinin kullanılacağı cihaz.
            modelBuilder.Entity<RecurringReservationSeries>()
                .HasOne(series => series.Equipment)
                .WithMany(equipment => equipment.RecurringSeries)
                .HasForeignKey(series => series.EquipmentId)
                .OnDelete(DeleteBehavior.Restrict);

            // Seriden üretilen normal rezervasyonlar.
            modelBuilder.Entity<Reservation>()
                .HasOne(reservation =>
                    reservation.RecurringReservationSeries)
                .WithMany(series => series.Reservations)
                .HasForeignKey(reservation =>
                    reservation.RecurringReservationSeriesId)
                .OnDelete(DeleteBehavior.SetNull);

            //İşlem geçmişi tarihe göre sıralandığı için tarihe index konuldu.
            modelBuilder.Entity<AuditLog>()
                .HasIndex(log => log.CreatedAt);

            // Her bina kodu benzersiz olmalıdır.
            modelBuilder.Entity<Building>()
                .HasIndex(building => building.Code)
                .IsUnique();

            // Bir binada birden fazla laboratuvar bulunabilir.
            modelBuilder.Entity<Laboratory>()
                .HasOne(laboratory => laboratory.Building)
                .WithMany(building => building.Laboratories)
                .HasForeignKey(laboratory => laboratory.BuildingId)
                .OnDelete(DeleteBehavior.Restrict);

            // Cihaz silinirse ona ait bakım kayıtları da silinir.
            modelBuilder.Entity<MaintenancePeriod>()
                .HasOne(maintenance => maintenance.Equipment)
                .WithMany(equipment => equipment.MaintenancePeriods)
                .HasForeignKey(maintenance => maintenance.EquipmentId)
                .OnDelete(DeleteBehavior.Cascade);

            // Cihaz silinirse ona ait kontenjan kayıtları da silinir.
            modelBuilder.Entity<PurposeAllocation>()
                .HasOne(allocation => allocation.Equipment)
                .WithMany(equipment => equipment.PurposeAllocations)
                .HasForeignKey(allocation => allocation.EquipmentId)
                .OnDelete(DeleteBehavior.Cascade);

            // Her fiziksel cihazın envanter kodu benzersiz olmalıdır.
            modelBuilder.Entity<EquipmentUnit>()
                .HasIndex(unit => unit.AssetCode)
                .IsUnique();

            // Bir cihaz grubuna birden fazla fiziksel cihaz bağlı olabilir.
            modelBuilder.Entity<EquipmentUnit>()
                .HasOne(unit => unit.Equipment)
                .WithMany(equipment => equipment.Units)
                .HasForeignKey(unit => unit.EquipmentId)
                .OnDelete(DeleteBehavior.Restrict);

            //Bir rezervasyona birden fazla fiziksel cihaz verilebilir.
            modelBuilder.Entity<Reservation>()
                .HasMany(reservation => reservation.AssignedUnits)
                .WithMany(unit => unit.Reservations)
                .UsingEntity(join => join.ToTable("ReservationUnits"));

            // Mevcut ve yeni rezervasyonlarda varsayılan olarak bir fiziksel cihaz istenir.
            modelBuilder.Entity<Reservation>()
                .Property(reservation => reservation.RequestedUnitCount)
                .HasDefaultValue(1);

            modelBuilder.Entity<RecurringReservationSeries>()
                .Property(series => series.RequestedUnitCount)
                .HasDefaultValue(1);

        }
    }
}