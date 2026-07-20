namespace Pat.Containers.CapacitySimulator.Models;

public sealed class SimulationStatusDto
{
    public string State { get; init; } = "Idle";
    public string? ScenarioName { get; init; }
    public DateTimeOffset? StartedAtUtc { get; init; }
    public DateTimeOffset? StopRequestedAtUtc { get; init; }
    public int ElapsedSeconds { get; init; }
    public int CpuTargetPercent { get; init; }
    public int CurrentCpuPercent { get; init; }
    public int MemoryTargetMb { get; init; }
    public int CurrentMemoryMb { get; init; }
    public int RampUpSeconds { get; init; }
    public int DurationSeconds { get; init; }
    public string Message { get; init; } = "Idle";
}