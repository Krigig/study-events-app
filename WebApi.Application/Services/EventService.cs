using WebApi.Application.Exceptions;
using WebApi.Application.Interfaces;
using WebApi.Application.Models;
using WebApi.Application.Ports;
using WebApi.Domain.Entities;
using WebApi.Domain.Exceptions;

namespace WebApi.Application.Services;

/// <summary>Сервис для работы с событиями.</summary>
internal sealed class EventService : IEventService
{
    private readonly IWriteLock _writeLock;
    private readonly IEventRepository _events;

    public EventService(IEventRepository events, IWriteLock writeLock)
    {
        _writeLock = writeLock;
        _events = events;
    }

    public async Task<PaginatedResult<EventResponse>> GetAllAsync(
        string? title, DateTime? from, DateTime? to, int page = 1, int pageSize = 10)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
        {
            throw new InvalidPaginationException();
        }

        var result = await _events.GetAllAsync(title, from, to, page, pageSize);
        return new PaginatedResult<EventResponse>
        {
            Items = result.Items.Select(ToResponse).ToList(),
            Page = result.Page,
            PageSize = result.PageSize,
            TotalItems = result.TotalItems,
            TotalPages = result.TotalPages
        };
    }

    public async Task<EventResponse> GetByIdAsync(Guid id)
    {
        var @event = await _events.GetByIdAsync(id)
            ?? throw new NotFoundException($"Событие с id = {id} не найдено.");
        return ToResponse(@event);
    }

    public async Task<bool> TryReserveSeatAsync(Guid id)
    {
        using var lease = await _writeLock.AcquireAsync();
        var @event = await FindForUpdateAsync(id);
        if (!@event.TryReserveSeats())
        {
            return false;
        }

        await _events.SaveChangesAsync();
        return true;
    }

    public async Task ReleaseSeatAsync(Guid id)
    {
        using var lease = await _writeLock.AcquireAsync();
        var @event = await FindForUpdateAsync(id);
        @event.ReleaseSeats();
        await _events.SaveChangesAsync();
    }

    public async Task<EventResponse> CreateAsync(CreateEventRequest request)
    {
        var @event = Event.Create(request.Title, request.Description,
            request.StartAt!.Value, request.EndAt!.Value, request.TotalSeats!.Value);
        _events.Add(@event);
        await _events.SaveChangesAsync();
        return ToResponse(@event);
    }

    public async Task<EventResponse> UpdateAsync(Guid id, EventRequest request)
    {
        using var lease = await _writeLock.AcquireAsync();
        var @event = await FindForUpdateAsync(id);
        @event.Title = request.Title;
        @event.Description = request.Description;
        @event.StartAt = request.StartAt!.Value;
        @event.EndAt = request.EndAt!.Value;
        _events.Update(@event);
        await _events.SaveChangesAsync();
        return ToResponse(@event);
    }

    public async Task DeleteAsync(Guid id)
    {
        using var lease = await _writeLock.AcquireAsync();
        var @event = await FindForUpdateAsync(id);
        _events.Remove(@event);
        await _events.SaveChangesAsync();
    }

    private async Task<Event> FindForUpdateAsync(Guid id) =>
        await _events.GetByIdAsync(id)
            ?? throw new NotFoundException($"Событие с id = {id} не найдено.");

    private static EventResponse ToResponse(Event @event) => new()
    {
        Id = @event.Id,
        Title = @event.Title,
        Description = @event.Description,
        StartAt = @event.StartAt,
        EndAt = @event.EndAt,
        TotalSeats = @event.TotalSeats,
        AvailableSeats = @event.AvailableSeats
    };
}
