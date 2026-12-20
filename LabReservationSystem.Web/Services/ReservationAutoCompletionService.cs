using LabReservationSystem.Web.Data;
using LabReservationSystem.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace LabReservationSystem.Web.Services;

public class ReservationAutoCompletionService : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan AttendanceWindow = TimeSpan.FromHours(24);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReservationAutoCompletionService> _logger;

    public ReservationAutoCompletionService(
        IServiceScopeFactory scopeFactory,
        ILogger<ReservationAutoCompletionService> logger)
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
                await CompleteExpiredReservationsAsync(stoppingToken);
                await Task.Delay(CheckInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Rezervasyonların otomatik tamamlama işlemi başarısız oldu.");
                await Task.Delay(CheckInterval, stoppingToken);
            }
        }
    }

    private async Task CompleteExpiredReservationsAsync(CancellationToken cancellationToken)
    {
        var cutoffTime = DateTime.Now.Subtract(AttendanceWindow);
        var decisionTime = DateTime.UtcNow;

        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var completedCount = await context.Reservations
            .Where(reservation => reservation.Status == ReservationStatus.Approved &&
                                  reservation.EndTime <= cutoffTime)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(reservation => reservation.Status, ReservationStatus.Completed)
                .SetProperty(reservation => reservation.DecisionAt, decisionTime)
                .SetProperty(reservation => reservation.DecisionNote, "Katılım kontrol süresi içinde gelmedi bildirimi yapılmadığı için otomatik tamamlandı."),
                cancellationToken);

        if (completedCount > 0)
        {
            _logger.LogInformation("{Count} rezervasyon otomatik olarak tamamlandı.", completedCount);
        }
    }
}
