using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebApi.Application.Ports;
using WebApi.Infrastructure.BackgroundServices;
using WebApi.Infrastructure.DataAccess.Repositories;
using WebApi.Infrastructure.DataAccess;

namespace WebApi.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services, Action<DbContextOptionsBuilder> configureDatabase)
    {
        services.AddDbContext<AppDbContext>(configureDatabase);
        services.AddScoped<IEventRepository, EventRepository>();
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddSingleton<IWriteLock, WriteLock>();
        services.AddHostedService<BookingProcessingBackgroundService>();
        return services;
    }

    public static async Task ApplyInfrastructureMigrationsAsync(
        this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.MigrateAsync(cancellationToken);
    }
}
