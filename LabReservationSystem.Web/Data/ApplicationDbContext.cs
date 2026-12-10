using LabReservationSystem.Web.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LabReservationSystem.Web.Data
{
    public class ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : IdentityDbContext<ApplicationUser>(options)
    {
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
        }
    }
}