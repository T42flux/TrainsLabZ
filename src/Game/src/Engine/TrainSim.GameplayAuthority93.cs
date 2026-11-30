namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Physical derail authority follows current membership after joins/splits
    /// and uses the restored native derail store, never a UI latch.</summary>
    public bool CanPlayerControlMembers93(IReadOnlyList<TrainVehicle> members)
    {
        if (members.Count == 0) return false;
        if (NativeWorld is null) return true;
        foreach (var member in members)
            if (!_derailStates.TryGetValue(member, out var state) || state.Read()) return false;
        return true;
    }
}
