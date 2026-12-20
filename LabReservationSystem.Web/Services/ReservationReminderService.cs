using LabReservationSystem.Web.Data;
using LabReservationSystem.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace LabReservationSystem.Web.Services;

//Rezervasyona 24 saatten az kalınca bir kere hatırlatma bildirimi gönderir.
public class ReservationReminderService : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ReminderWindow = TimeSpan.FromHours(24);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReservationReminderService> _logger;

    public ReservationReminderService(
        IServiceScopeFactory scopeFactory,
        ILogger<ReservationReminderService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SendRemindersAsync(stoppingToken);
                await Task.Delay(CheckInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Rezervasyon hatırlatmaları gönderilemedi.");
                await Task.Delay(CheckInterval, stoppingToken);
            }
        }
    }

    private async Task SendRemindersAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        var reminderLimit = now.Add(ReminderWindow);

        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var reservations = await context.Reservations
            .Include(reservation => reservation.Equipment)
            .Include(reservation => reservation.AssignedUnits)
            .Where(reservation => reservation.Status == ReservationStatus.Approved &&
                                  !reservation.RecurringReservationSeriesId.HasValue &&
                                  reservation.ReminderSentAt == null &&
                                  reservation.StartTime > now &&
                                  reservation.StartTime <= reminderLimit)
            .ToListAsync(cancellationToken);

        foreach (var reservation in reservations)
        {
            reservation.ReminderSentAt = DateTime.UtcNow;

            context.Notifications.Add(new Notification
            {
                UserId = reservation.UserId,
                ReservationId = reservation.Id,
                Type = NotificationType.UpcomingReservation,
                Title = "Rezervasyonunuz Yaklaşıyor",
                Message = $"{reservation.Equipment.Name} cihazı için {reservation.StartTime:dd.MM.yyyy HH:mm} - {reservation.EndTime:HH:mm} rezervasyonunuz yaklaşıyor. Size ayrılan cihazlar: {reservation.AssignedUnitCodes}. Katılamayacaksanız lütfen rezervasyonunuzu iptal edin."
            });
        }

        if (reservations.Count > 0)
        {
            await context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("{Count} rezervasyon hatırlatması oluşturuldu.", reservations.Count);
        }
    }
}
