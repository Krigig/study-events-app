namespace WebApi.Application.Interfaces;

/// <summary>Сценарии обработки ожидающих броней; управление запуском находится в адаптере.</summary>
public interface IBookingProcessingService
{
    Task<IReadOnlyCollection<Guid>> GetPendingIdsAsync(CancellationToken cancellationToken = default);
    Task ProcessAsync(Guid bookingId, CancellationToken cancellationToken = default);
    Task RejectAfterFailureAsync(Guid bookingId, CancellationToken cancellationToken = default);
}
