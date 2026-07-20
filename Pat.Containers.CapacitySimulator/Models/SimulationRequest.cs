namespace Pat.Containers.CapacitySimulator.Models;

public sealed class SimulationRequest
{
    public string ScenarioName { get; init; } = "default";
    public int CpuTargetPercent { get; init; } = 60;
    public int MemoryTargetMb { get; init; } = 0;
    public int RampUpSeconds { get; init; } = 10;
    public int DurationSeconds { get; init; } = 300;
    public bool AutoStop { get; init; } = true;
}