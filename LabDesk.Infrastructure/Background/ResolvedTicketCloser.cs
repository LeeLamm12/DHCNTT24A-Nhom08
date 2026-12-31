using LabDesk.Application.Tickets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LabDesk.Infrastructure.Background;

public sealed class ResolvedTicketCloser(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<AutoCloseOptions> options,
    ILogger<ResolvedTicketCloser> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        var command = new AutoCloseResolvedTicketsCommand(TimeSpan.FromDays(options.Value.Days));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var handler = scope.ServiceProvider
                        .GetRequiredService<AutoCloseResolvedTicketsCommandHandler>();
                    await handler.HandleAsync(command, stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Failed to auto-close resolved tickets.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping; exit the timer loop cleanly.
        }
    }
}
