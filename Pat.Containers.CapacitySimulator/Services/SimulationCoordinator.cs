using Pat.Containers.CapacitySimulator.Models;

namespace Pat.Containers.CapacitySimulator.Services;

public sealed class SimulationCoordinator
{
    private readonly object _lock = new();

    private SimulationRequest? _activeRequest;
    private DateTimeOffset? _startedAtUtc;
    private DateTimeOffset? _stopRequestedAtUtc;
    private string _state = "Idle";
    private string _message = "Idle";
    private int _currentCpuPercent;
    private int _currentMemoryMb;

    public StartStopResult TryStart(SimulationRequest request)
    {
        if (request.CpuTargetPercent is < 0 or > 100)
            return StartStopResult.Fail("CpuTargetPercent must be between 0 and 100.", GetStatus());

        if (request.MemoryTargetMb < 0)
            return StartStopResult.Fail("MemoryTargetMb must be 0 or greater.", GetStatus());

        if (request.RampUpSeconds < 0 || request.DurationSeconds <= 0)
            return StartStopResult.Fail("RampUpSeconds must be >= 0 and DurationSeconds must be > 0.", GetStatus());

        lock (_lock)
        {
            if (_state is "Starting" or "Running" or "Stopping")
                return StartStopResult.Fail("A simulation is already active.", BuildStatusUnsafe());

            _activeRequest = request;
            _startedAtUtc = DateTimeOffset.UtcNow;
            _stopRequestedAtUtc = null;
            _state = "Starting";
            _message = "Simulation accepted.";
            _currentCpuPercent = 0;
            _currentMemoryMb = 0;

            return StartStopResult.Ok(BuildStatusUnsafe());
        }
    }

    public StartStopResult TryStop()
    {
        lock (_lock)
        {
            if (_state is "Idle" or "Completed" or "Failed")
                return StartStopResult.Fail("No active simulation to stop.", BuildStatusUnsafe());

            _stopRequestedAtUtc = DateTimeOffset.UtcNow;
            _state = "Stopping";
            _message = "Stop requested.";

            return StartStopResult.Ok(BuildStatusUnsafe());
        }
    }

    public SimulationSnapshot GetSnapshot()
    {
        lock (_lock)
        {
            return new SimulationSnapshot(
                _activeRequest,
                _startedAtUtc,
                _stopRequestedAtUtc,
                _state,
                _message,
                _currentCpuPercent,
                _currentMemoryMb);
        }
    }

    public SimulationStatusDto GetStatus()
    {
        lock (_lock)
        {
            return BuildStatusUnsafe();
        }
    }

    public void ReportProgress(int currentCpuPercent, int currentMemoryMb, string message, string? state = null)
    {
        lock (_lock)
        {
            _currentCpuPercent = currentCpuPercent;
            _currentMemoryMb = currentMemoryMb;
            _message = message;

            if (!string.IsNullOrWhiteSpace(state))
                _state = state;
        }
    }

    public void MarkCompleted(string message = "Simulation completed.")
    {
        lock (_lock)
        {
            _state = "Completed";
            _message = message;
            _activeRequest = null;
            _startedAtUtc = null;
            _stopRequestedAtUtc = null;
            _currentCpuPercent = 0;
            _currentMemoryMb = 0;
        }
    }

    public void MarkFailed(string message)
    {
        lock (_lock)
        {
            _state = "Failed";
            _message = message;
            _activeRequest = null;
            _startedAtUtc = null;
            _stopRequestedAtUtc = null;
            _currentCpuPercent = 0;
            _currentMemoryMb = 0;
        }
    }

    private SimulationStatusDto BuildStatusUnsafe()
    {
        var elapsedSeconds = _startedAtUtc.HasValue
            ? Math.Max(0, (int)(DateTimeOffset.UtcNow - _startedAtUtc.Value).TotalSeconds)
            : 0;

        return new SimulationStatusDto
        {
            State = _state,
            ScenarioName = _activeRequest?.ScenarioName,
            StartedAtUtc = _startedAtUtc,
            StopRequestedAtUtc = _stopRequestedAtUtc,
            ElapsedSeconds = elapsedSeconds,
            CpuTargetPercent = _activeRequest?.CpuTargetPercent ?? 0,
            CurrentCpuPercent = _currentCpuPercent,
            MemoryTargetMb = _activeRequest?.MemoryTargetMb ?? 0,
            CurrentMemoryMb = _currentMemoryMb,
            RampUpSeconds = _activeRequest?.RampUpSeconds ?? 0,
            DurationSeconds = _activeRequest?.DurationSeconds ?? 0,
            Message = _message
        };
    }
}

public sealed record SimulationSnapshot(
    SimulationRequest? Request,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? StopRequestedAtUtc,
    string State,
    string Message,
    int CurrentCpuPercent,
    int CurrentMemoryMb);

public sealed class StartStopResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = "";
    public SimulationStatusDto Status { get; init; } = new();

    public static StartStopResult Ok(SimulationStatusDto status) =>
        new() { Success = true, Message = "Ok", Status = status };

    public static StartStopResult Fail(string message, SimulationStatusDto status) =>
        new() { Success = false, Message = message, Status = status };
}