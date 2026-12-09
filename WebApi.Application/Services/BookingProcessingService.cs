using WebApi.Application.Interfaces;
using WebApi.Application.Ports;
using WebApi.Domain.Entities;

namespace WebApi.Application.Services;

internal sealed class BookingProcessingService(
    IBookingRepository bookings, IEventRepository events, IWriteLock writeLock) : IBookingProcessingService
{
    public Task<IReadOnlyCollection<Guid>> GetPendingIdsAsync(CancellationToken cancellationToken = default)
        => bookings.GetPendingIdsAsync(cancellationToken);

    public async Task ProcessAsync(Guid bookingId, CancellationToken cancellationToken = default)
    {
        var booking = await bookings.GetByIdAsync(bookingId, cancellationToken);
        if (booking is null || booking.BookingStatus != BookingStatus.Pending)
        {
            return;
        }

        var @event = await events.GetByIdAsync(booking.EventId, cancellationToken);
        bookings.Update(@event is not null ? booking.Confirm() : booking.Reject());
        await bookings.SaveChangesAsync(cancellationToken);
    }

    public async Task RejectAfterFailureAsync(Guid bookingId, CancellationToken cancellationToken = default)
    {
        using var lease = await writeLock.AcquireAsync(cancellationToken);
        var booking = await bookings.GetByIdAsync(bookingId, cancellationToken);
        if (booking is null || booking.BookingStatus != BookingStatus.Pending)
        {
            return;
        }

        bookings.Update(booking.Reject());
        var @event = await events.GetByIdAsync(booking.EventId, cancellationToken);
        @event?.ReleaseSeats();
        await bookings.SaveChangesAsync(cancellationToken);
    }
}
