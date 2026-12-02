#if TRAINZLAB_SURVEYOR_90S1
using System.IO.Compression;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed class SurveyorSignalLamps98
{
    internal readonly record struct Occurrence(SurveyorEditorActor Actor, SurveyorNativeKuid Resource, SceneryBatch Batch, int Slot);
    private sealed record Emitter(int Index, Vector3 Position, Vector3 Facing, string Texture);
    private readonly Dictionary<string, Emitter[]> _emitters = new(StringComparer.Ordinal);
    private readonly Dictionary<(SurveyorEditorActor Actor, SurveyorNativeKuid Resource, int Index), NativeCoronaState> _coronas = new();

    internal SurveyorSignalLamps98(SceneAssets assets)
    {
        var (catalogue, _) = InstalledTrackObjects98.CatalogueContext(assets.AssetsDir);
        string root = Path.GetDirectoryName(catalogue)!;
        using var raw = new MemoryStream(Convert.FromBase64String(SurveyorSignalLampData98.GzipBase64), writable: false);
        using var source = new GZipStream(raw, CompressionMode.Decompress);
        using var document = JsonDocument.Parse(source);
        var json = document.RootElement;
        if (json.GetProperty("schema").GetString() != "surveyor-signal-lamps/1")
            throw new InvalidDataException("Unknown original Surveyor signal lamp pack.");
        foreach (var entry in json.GetProperty("entries").EnumerateObject())
        {
            var points = new List<Emitter>();
            foreach (var point in entry.Value.GetProperty("points").EnumerateArray())
            {
                var xyz = point.GetProperty("position");
                var position = new Vector3(xyz[0].GetSingle(), xyz[1].GetSingle(), xyz[2].GetSingle());
                var orientation = point.GetProperty("orientation").EnumerateArray().Select(x => x.GetSingle()).ToArray();
                string relative = point.GetProperty("texture").GetString()!;
                if (orientation.Length != 9 || !float.IsFinite(position.LengthSquared) || orientation.Any(v => !float.IsFinite(v)) ||
                    relative.Split('/').Any(part => part is "" or "." or ".." || part.Contains('\\') || part.Contains(':')))
                    throw new InvalidDataException("Invalid original Surveyor signal lamp source.");
                string texture = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(texture))
                    points.Add(new(point.GetProperty("index").GetInt32(), position,
                        NativeLighting.AttachmentFacing(position, orientation), texture));
            }
            if (points.Count > 0) _emitters.Add(entry.Name, points.ToArray());
        }
        // Original cold MOSignal state is aspect zero with the lamp receiver enabled.
        foreach (var (resource, entry) in assets.LocalAddons98.Trackside)
        {
            if (entry.LocalSignal98 is not { } signal) continue;
            if (signal.LegacyFlares98 is { } flares)
                _emitters.TryAdd(resource.ToString(), DriverMode0SignalLamps98.FromLocal(assets.AssetsDir, flares)
                    .Where(lamp => lamp.Policy == 0)
                    .Select(lamp => new Emitter(0, lamp.Position, lamp.Facing, lamp.Texture)).ToArray());
            else if (signal.Aspects.TryGetValue(0, out var mask))
                _emitters.TryAdd(resource.ToString(), signal.Lamps.Where(lamp => mask.Contains(lamp.Index))
                    .Select(lamp => new Emitter(lamp.Index, lamp.Position, lamp.Facing, signal.TexturePath(lamp))).ToArray());
        }
    }

    internal void Append(IReadOnlyList<Occurrence> slots, List<SignalLampDraw> output)
    {
        foreach (var occurrence in slots)
        {
            var batch = occurrence.Batch;
            int slot = occurrence.Slot;
            if (batch.SurveyorReplacedSlots21?[slot] == true || batch.SurveyorOriginalHiddenSlots26?[slot] == true ||
                batch.HiddenSlots89?[slot] == true || !_emitters.TryGetValue(occurrence.Resource.ToString(), out var points))
                continue;
            var (world, _, _) = SurveyorTracksideDraw98.Resolve(batch, slot);
            foreach (var point in points)
            {
                var key = (occurrence.Actor, occurrence.Resource, point.Index);
                if (!_coronas.TryGetValue(key, out var state))
                    _coronas.Add(key, state = NativeLighting.SignalCorona());
                output.Add(new(Vector3.TransformPosition(point.Position, world), Vector3.One, .15f,
                    Vector3.Normalize(Vector3.TransformNormal(point.Facing, world)), point.Texture,
                    SurfaceLight: false, Corona: state));
            }
        }
    }
}

internal sealed partial class SurveyorEditorScene
{
    private SurveyorSignalLamps98? _signalLamps98;
    private SurveyorSignalLamps98.Occurrence[] _signalSlots98 = [];

    internal void AppendSignalLamps98(List<SignalLampDraw> output)
    {
        if (_signalSlots98.Length == 0 && _originalLayers26.SignalLampSlots98.Count == 0) return;
        _signalLamps98 ??= new(_scene.Assets);
        _signalLamps98.Append(_originalLayers26.SignalLampSlots98, output);
        _signalLamps98.Append(_signalSlots98, output);
    }
}

public sealed partial class SurveyorEditorSession
{
    internal void AppendSignalLamps98(List<SignalLampDraw> output) => _scene.AppendSignalLamps98(output);
}
#endif
