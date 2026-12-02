using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

public enum CompiledSessionEffectKind83
{
    Drivers, Commands, QuickDrive, Hud, Browser, Camera, Fade, Sound,
    Junctions, Signals, TrainControl, Physics, Map, Flash, EndSession,
    TimeRate, Weather, Variable, Cleanup, ConsistData, TutorialProgress, WorldMode, Objectives, Navigation,
}

public sealed record CompiledSessionEffectRequest83(
    string SessionId, int RuleIndex, string ClassName, string MethodSignature,
    JsonElement Properties, CompiledSessionEffectKind83 Kind, SourceCameraCall89? CameraCall = null)
{
    internal string? SourceProgramSha25698 { get; init; }
}

public sealed record CompiledSessionEffectResult83(
    bool Applied, double WaitSeconds = 0, string? AwaitCheckpoint = null, string? Error = null, SourceCameraReply89? CameraReply = null, bool RemainsActive = false);

public sealed record CompiledSessionConditionRequest83(
    string SessionId, int RuleIndex, string ClassName, string MethodSignature,
    JsonElement Properties, IReadOnlyList<CompiledRuleEvent83> Events,
    ulong ActivatedAfter = 0,long ActivationSerial = 0);

/// <summary>Direct compiled class services, distinct from the diagnostic opcode host.
/// Null/false means no effect owner and is a real fault, never successful slot dispatch.</summary>
public interface ICompiledAuthoredSessionHost83
{
    bool UseDirectAuthoredPrograms { get; }
    CompiledSessionEffectResult83 ApplyAuthoredEffect(CompiledSessionEffectRequest83 request);
    bool? EvaluateAuthoredCondition(CompiledSessionConditionRequest83 request);
    bool TryAuthoredRandomRange(float minimum, float maximum, out float result);
    double AuthoredTimeOfDaySeconds { get; }
}

public static class CompiledSessionProperties83
{
    public static JsonElement Object(CompiledSessionRuleDescriptor83 descriptor)
        => JsonSerializer.SerializeToElement(descriptor.Properties ?? new Dictionary<string, JsonElement>());

    public static JsonElement? Find(JsonElement properties, string key)
    {
        if (properties.ValueKind != JsonValueKind.Object) return null;
        if (properties.TryGetProperty(key, out var direct)) return direct;
        foreach (var property in properties.EnumerateObject())
            if (property.Name.Equals(key, StringComparison.OrdinalIgnoreCase)) return property.Value;
        return null;
    }

    public static string Scalar(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array)
            return value.GetArrayLength() == 0 ? "" : Scalar(value[0]);
        if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty("kuid", out var kuid))
            return Scalar(kuid);
        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.ToString();
    }

    public static string Text(JsonElement properties, string key, string fallback = "")
        => Find(properties, key) is { } value ? Scalar(value) : fallback;

    public static double Number(JsonElement properties, string key, double fallback = 0)
    {
        if (Find(properties, key) is not { } value) return fallback;
        return double.TryParse(Scalar(value), NumberStyles.Float, CultureInfo.InvariantCulture, out double result)
            && double.IsFinite(result) ? result : throw new InvalidDataException("Invalid authored property: " + key);
    }

    public static bool Flag(JsonElement properties, string key, bool fallback = false)
        => Number(properties, key, fallback ? 1 : 0) != 0;
}
