using Microsoft.Extensions.DependencyInjection;
using WebApi.Application.Interfaces;
using WebApi.Application.Models;
using WebApi.Domain.Entities;

namespace WebApi.Tests;

public class BookingProcessingServiceTests
{
    private static async Task<Guid> CreateEventAsync(TestDatabase database) =>
        (await database.CreateEventService().CreateAsync(new CreateEventRequest
        {
            Title = "Processing use case",
            StartAt = new DateTime(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc),
            EndAt = new DateTime(2026, 12, 10, 11, 0, 0, DateTimeKind.Utc),
            TotalSeats = 1
        })).Id;

    [Fact]
    public async Task Process_ShouldConfirmOnceAndIgnoreMissingOrCompletedBookings()
    {
        using var database = new TestDatabase();
        var eventId = await CreateEventAsync(database);
        var booking = await database.CreateBookingService().CreateBookingAsync(eventId);
        await using var scope = database.ScopeFactory.CreateAsyncScope();
        var processor = scope.ServiceProvider.GetRequiredService<IBookingProcessingService>();

        Assert.Contains(booking.Id, await processor.GetPendingIdsAsync());
        await processor.ProcessAsync(Guid.NewGuid());
        await processor.ProcessAsync(booking.Id);
        var confirmed = await database.CreateBookingService().GetBookingByIdAsync(booking.Id);
        await processor.ProcessAsync(booking.Id);
        await processor.RejectAfterFailureAsync(booking.Id);

        var result = await database.CreateBookingService().GetBookingByIdAsync(booking.Id);
        Assert.Equal(BookingStatus.Confirmed, result.Status);
        Assert.Equal(confirmed.ProcessedAt, result.ProcessedAt);
        Assert.Empty(await processor.GetPendingIdsAsync());
        Assert.Equal(0, (await database.CreateEventService().GetByIdAsync(eventId)).AvailableSeats);
    }

    [Fact]
    public async Task Process_WhenEventIsMissing_ShouldRejectBooking()
    {
        using var database = new TestDatabase();
        var eventId = await CreateEventAsync(database);
        var booking = await database.CreateBookingService().CreateBookingAsync(eventId);
        // InMemory сохраняет бронь после удаления события, в отличие от каскада PostgreSQL.
        await database.CreateEventService().DeleteAsync(eventId);
        await using var scope = database.ScopeFactory.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<IBookingProcessingService>().ProcessAsync(booking.Id);

        Assert.Equal(BookingStatus.Rejected,
            (await database.CreateBookingService().GetBookingByIdAsync(booking.Id)).Status);
    }

    [Fact]
    public async Task FailedProcessing_ShouldRejectInFreshScopeAndReleaseSeatOnlyOnce()
    {
        var interceptor = new BookingSaveFailureInterceptor();
        using var database = new TestDatabase(interceptor);
        var eventId = await CreateEventAsync(database);
        var booking = await database.CreateBookingService().CreateBookingAsync(eventId);
        interceptor.FailConfirmationFor = booking.Id;

        await using (var failedScope = database.ScopeFactory.CreateAsyncScope())
        {
            var processor = failedScope.ServiceProvider.GetRequiredService<IBookingProcessingService>();
            await Assert.ThrowsAsync<InvalidOperationException>(() => processor.ProcessAsync(booking.Id));
        }
        await using (var retryScope = database.ScopeFactory.CreateAsyncScope())
        {
            var processor = retryScope.ServiceProvider.GetRequiredService<IBookingProcessingService>();
            await processor.RejectAfterFailureAsync(booking.Id);
            await processor.RejectAfterFailureAsync(booking.Id);
            await processor.RejectAfterFailureAsync(Guid.NewGuid());
        }

        Assert.Equal(BookingStatus.Rejected,
            (await database.CreateBookingService().GetBookingByIdAsync(booking.Id)).Status);
        Assert.Equal(1, (await database.CreateEventService().GetByIdAsync(eventId)).AvailableSeats);
    }
}
