namespace WebApi.Application.Ports;

/// <summary>Синхронизирует операции, изменяющие брони и доступные места.</summary>
public interface IWriteLock
{
    Task<IDisposable> AcquireAsync(CancellationToken cancellationToken = default);
}
