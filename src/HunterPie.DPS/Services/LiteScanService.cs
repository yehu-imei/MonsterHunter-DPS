using HunterPie.Core.Architecture;
using HunterPie.Core.Domain;
using HunterPie.Core.Observability.Logging;
using HunterPie.Core.Scan.Service;
using System.Collections.Immutable;
using System.Diagnostics;

namespace HunterPie.DPS.Services;

/// <summary>
/// Minimal polling scan scheduler that runs only the active game context scanners.
/// </summary>
internal sealed class LiteScanService(Func<double> pollingRateProvider) : IScanService, IDisposable
{
    private readonly ILogger _logger = LoggerFactory.Create();
    private readonly HashSet<Scannable> _scannables = new();
    private readonly ReaderWriterLockSlim _lock = new(LockRecursionPolicy.SupportsRecursion);
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
    private readonly Func<double> _pollingRateProvider = pollingRateProvider;
    private Task? _task;

    public Observable<long> ElapsedTime { get; } = 0;

    public void Start(CancellationToken cancellationToken)
    {
        _task = Task.Factory.StartNew(
            () => RunLoop(cancellationToken),
            cancellationToken,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default
        );
    }

    private void RunLoop(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                _stopwatch.Restart();
                ScanOnce(cancellationToken);
                _stopwatch.Stop();
                ElapsedTime.Value = _stopwatch.ElapsedTicks / TimeSpan.TicksPerMicrosecond;

                double delayMs = Math.Clamp(_pollingRateProvider(), 16, 1000);
                Thread.Sleep(TimeSpan.FromMilliseconds(delayMs));
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.Error(ex.ToString());
            }
        }

        _lock.EnterWriteLock();
        try
        {
            _scannables.Clear();
        }
        finally
        {
            _lock.ExitWriteLock();
        }
    }

    private void ScanOnce(CancellationToken cancellationToken)
    {
        _lock.EnterReadLock();
        ImmutableArray<Scannable> snapshot;
        try
        {
            snapshot = _scannables.ToImmutableArray();
        }
        finally
        {
            _lock.ExitReadLock();
        }

        if (snapshot.Length == 0)
            return;

        Task[] tasks = snapshot.Select(s => s.ScanAsync()).ToArray();
        Task.WaitAll(tasks, cancellationToken);
    }

    public void Add(Scannable scannable)
    {
        _lock.EnterWriteLock();
        try
        {
            _scannables.Add(scannable);
        }
        finally
        {
            _lock.ExitWriteLock();
        }
    }

    public void Remove(Scannable scannable)
    {
        _lock.EnterWriteLock();
        try
        {
            _scannables.Remove(scannable);
        }
        finally
        {
            _lock.ExitWriteLock();
        }
    }

    public void Dispose()
    {
        _lock.Dispose();
        _task?.Dispose();
    }
}
