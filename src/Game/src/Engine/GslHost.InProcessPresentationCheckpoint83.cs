using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record PresentationCheckpointBinding83(Func<JsonElement> Capture,
        Func<JsonElement, object> Prepare, Func<object> ReadLive, Action<object> Publish);
    private PresentationCheckpointBinding83? inProcessPresentationCheckpoint83;

    /// <summary>Bind the actual window-owned presentation state before profile
    /// startup. Prepare must allocate and validate a detached candidate; publish
    /// assigns that prepared state without effects or validation. ReadLive retains
    /// the previous owner so the shared checkpoint transaction can roll it back.
    /// No window or JSON placeholder is manufactured for a headless host.</summary>
    public void BindInProcessPresentationCheckpoint83(Func<JsonElement> capture,
        Func<JsonElement, object> prepare, Func<object> readLive, Action<object> publish)
    {
        if (!IsInProcess83) throw new InvalidOperationException("Direct presentation requires the actual C# host.");
        ArgumentNullException.ThrowIfNull(capture); ArgumentNullException.ThrowIfNull(prepare);
        ArgumentNullException.ThrowIfNull(readLive); ArgumentNullException.ThrowIfNull(publish);
        if (inProcessPresentationCheckpoint83 is not null)
            throw new InvalidOperationException("The actual presentation owner is already bound.");
        inProcessPresentationCheckpoint83 = new(capture, prepare, readLive, publish);
    }

    private void EnsureInProcessPresentationCheckpoint83()
    {
        var binding = inProcessPresentationCheckpoint83 ?? throw new InvalidOperationException(
            "The actual window presentation checkpoint owner must be bound before save/restore.");
        static JsonElement Packet(JsonElement value)
        {
            if (value.ValueKind != JsonValueKind.Object || value.GetRawText().Length > 2 * 1024 * 1024)
                throw new InvalidDataException("Presentation checkpoint requires its bounded typed object packet.");
            return value.Clone();
        }
        BindCheckpointOwner83<JsonElement, object>("presentation", "trainzlab-direct-presentation/1",
            () => Packet(binding.Capture()), saved => binding.Prepare(Packet(saved)) ??
                throw new InvalidDataException("The presentation owner prepared no candidate."),
            () => binding.ReadLive() ?? throw new InvalidOperationException("The presentation owner has no live state."),
            binding.Publish);
    }
}
