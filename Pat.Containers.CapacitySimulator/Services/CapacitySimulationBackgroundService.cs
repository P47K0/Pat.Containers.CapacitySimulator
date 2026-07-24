using Pat.Containers.CapacitySimulator.Models;
using System.Diagnostics;

namespace Pat.Containers.CapacitySimulator.Services;

public sealed class CapacitySimulationBackgroundService : BackgroundService
{
    private readonly SimulationCoordinator _coordinator;
    private readonly ILogger<CapacitySimulationBackgroundService> _logger;

    public CapacitySimulationBackgroundService(
        SimulationCoordinator coordinator,
        ILogger<CapacitySimulationBackgroundService> logger)
    {
        _coordinator = coordinator;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Capacity simulation background service started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            var snapshot = _coordinator.GetSnapshot();

            if (snapshot.State == "Starting" && snapshot.Request is not null && snapshot.StartedAtUtc.HasValue)
            {
                try
                {
                    await RunSimulationAsync(snapshot.Request, snapshot.StartedAtUtc.Value, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    _logger.LogInformation("Background service is shutting down.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Simulation failed.");
                    _coordinator.MarkFailed($"Simulation failed: {ex.Message}");
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), stoppingToken);
        }
    }

    private async Task RunSimulationAsync(
        SimulationRequest request,
        DateTimeOffset startedAtUtc,
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Starting simulation {ScenarioName} with CPU {CpuTargetPercent}% and memory {MemoryTargetMb} MB.",
            request.ScenarioName,
            request.CpuTargetPercent,
            request.MemoryTargetMb);

        _coordinator.ReportProgress(0, 0, "Simulation running.", "Running");

        var memoryBlocks = new List<byte[]>();
        var tick = TimeSpan.FromSeconds(1);

        while (!stoppingToken.IsCancellationRequested)
        {
            var status = _coordinator.GetStatus();

            if (status.State == "Stopping")
            {
                _logger.LogInformation("Stop requested for simulation {ScenarioName}.", request.ScenarioName);
                break;
            }

            var elapsedSeconds = (int)(DateTimeOffset.UtcNow - startedAtUtc).TotalSeconds;

            if (elapsedSeconds >= request.DurationSeconds)
            {
                _logger.LogInformation("Simulation {ScenarioName} completed by duration.", request.ScenarioName);
                break;
            }

            var currentCpuTarget = CalculateCurrentCpuTarget(
                request.CpuTargetPercent,
                request.RampUpSeconds,
                elapsedSeconds);

            var currentMemoryTargetMb = CalculateCurrentMemoryTarget(
                request.MemoryTargetMb,
                request.RampUpSeconds,
                elapsedSeconds);

            AdjustMemory(memoryBlocks, currentMemoryTargetMb);
            await BurnCpuForIntervalAsync(currentCpuTarget, tick, stoppingToken);

            var phase = elapsedSeconds < request.RampUpSeconds ? "Ramp-up phase" : "Steady phase";

            _coordinator.ReportProgress(
                currentCpuTarget,
                currentMemoryTargetMb,
                phase,
                "Running");
        }

        memoryBlocks.Clear();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        _coordinator.MarkCompleted("Simulation stopped.");
    }

    private static int CalculateCurrentCpuTarget(int cpuTargetPercent, int rampUpSeconds, int elapsedSeconds)
    {
        if (rampUpSeconds <= 0)
            return cpuTargetPercent;

        var progress = Math.Min(1.0, elapsedSeconds / (double)rampUpSeconds);
        var scaled = (int)Math.Round(cpuTargetPercent * progress);

        if (elapsedSeconds > 0 && scaled > 0)
            return Math.Max(10, scaled);

        return scaled;
    }

    private static int CalculateCurrentMemoryTarget(int memoryTargetMb, int rampUpSeconds, int elapsedSeconds)
    {
        if (memoryTargetMb <= 0)
            return 0;

        if (rampUpSeconds <= 0)
            return memoryTargetMb;

        var progress = Math.Min(1.0, elapsedSeconds / (double)rampUpSeconds);
        return (int)Math.Round(memoryTargetMb * progress);
    }

    private static async Task BurnCpuForIntervalAsync(int cpuPercent, TimeSpan interval, CancellationToken cancellationToken)
    {
        if (cpuPercent <= 0)
        {
            await Task.Delay(interval, cancellationToken);
            return;
        }

        var boundedCpu = Math.Clamp(cpuPercent, 0, 100);
        var logicalProcessors = Math.Max(1, Environment.ProcessorCount);
        var desiredWorkers = Math.Max(1, (int)Math.Ceiling((boundedCpu / 100.0) * logicalProcessors));
        desiredWorkers = Math.Min(logicalProcessors, desiredWorkers);

        var workerLoadPercent = Math.Min(100, Math.Max(1, boundedCpu / (double)desiredWorkers));

        var tasks = Enumerable.Range(0, desiredWorkers)
            .Select(_ => Task.Run(() => BurnSingleWorker(workerLoadPercent, interval, cancellationToken), cancellationToken))
            .ToArray();

        await Task.WhenAll(tasks);
    }

    private static void BurnSingleWorker(double cpuPercent, TimeSpan interval, CancellationToken cancellationToken)
    {
        var busyTime = TimeSpan.FromMilliseconds(interval.TotalMilliseconds * (cpuPercent / 100.0));
        var idleTime = interval - busyTime;

        var sw = Stopwatch.StartNew();
        double value = 0;

        while (sw.Elapsed < busyTime && !cancellationToken.IsCancellationRequested)
        {
            for (var i = 0; i < 10_000; i++)
            {
                value += Math.Sqrt((i + Environment.TickCount) & 1023);
            }
        }

        GC.KeepAlive(value);

        if (idleTime > TimeSpan.Zero && !cancellationToken.IsCancellationRequested)
        {
            Thread.Sleep(idleTime);
        }
    }

    private static void AdjustMemory(List<byte[]> memoryBlocks, int targetMemoryMb)
    {
        const int blockSizeMb = 10;
        var requiredBlocks = targetMemoryMb <= 0
            ? 0
            : (int)Math.Ceiling(targetMemoryMb / (double)blockSizeMb);

        while (memoryBlocks.Count < requiredBlocks)
        {
            var block = new byte[blockSizeMb * 1024 * 1024];
            for (var i = 0; i < block.Length; i += 4096)
            {
                block[i] = 1;
            }

            memoryBlocks.Add(block);
        }

        while (memoryBlocks.Count > requiredBlocks)
        {
            memoryBlocks.RemoveAt(memoryBlocks.Count - 1);
        }
    }
}