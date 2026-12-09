using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WebApi.Application.Interfaces;

namespace WebApi.Infrastructure.BackgroundServices;

/// <summary>Запускает сценарии обработки броней параллельно в отдельных scopes.</summary>
internal sealed class BookingProcessingBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<BookingProcessingBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ProcessingDelay = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    IReadOnlyCollection<Guid> pendingIds;
                    await using (var scope = scopeFactory.CreateAsyncScope())
                    {
                        var processor = scope.ServiceProvider.GetRequiredService<IBookingProcessingService>();
                        pendingIds = await processor.GetPendingIdsAsync(stoppingToken);
                    }

                    await Task.WhenAll(pendingIds.Select(id => ProcessBookingAsync(id, stoppingToken)));
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Ошибка получения или обработки ожидающих броней.");
                }

                await Task.Delay(PollingInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Штатная остановка приложения.
        }
    }

    private async Task ProcessBookingAsync(Guid bookingId, CancellationToken stoppingToken)
    {
        await Task.Delay(ProcessingDelay, stoppingToken);
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<IBookingProcessingService>();
            await processor.ProcessAsync(bookingId, stoppingToken);
            logger.LogInformation("Обработка брони {BookingId} завершена.", bookingId);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Ошибка обработки брони {BookingId}.", bookingId);
            try
            {
                // После ошибки используем новый scope без несохранённых изменений.
                await using var scope = scopeFactory.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<IBookingProcessingService>();
                await processor.RejectAfterFailureAsync(bookingId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception rejectionException)
            {
                logger.LogError(rejectionException, "Не удалось отклонить бронь {BookingId}.", bookingId);
            }
        }
    }
}
