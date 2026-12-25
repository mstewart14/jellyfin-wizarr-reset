using Jellyfin.Plugin.WizarrReset.Wizarr;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WizarrReset.Reset;

/// <summary>Works through queued requests one at a time, so a burst never runs in parallel.</summary>
internal sealed partial class ResetWorker(IResetQueue queue, IResetProcessor processor, ILogger<ResetWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var request in queue.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await processor.ProcessAsync(request, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (WizarrException ex)
            {
                LogWizarrFailed(request.Username, ex.Message);
            }
#pragma warning disable CA1031 // One failed request must not stop the worker for everyone else.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogFailed(ex, request.Username);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Wizarr reset for {User} failed: {Reason}")]
    private partial void LogWizarrFailed(string user, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Wizarr reset for {User} failed.")]
    private partial void LogFailed(Exception ex, string user);
}
