#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

public sealed partial class PlacedSceneryPfx27
{
    private readonly IReadOnlyDictionary<SurveyorNativeKuid, PlacedSceneryPfxCatalog27.Resource>? _importedResources98;
    private readonly string? _importedTexture98;
    private readonly int _pinnedEmitters98;

    private static bool IsOrdinaryImportedActor98(uint tag) => tag is 0x6d4f424a or 0x6d6f6273;

    private EmitterOwner[]? ReadImportedEmitterOwners98(IEnumerable<SurveyorNativeRecord> records)
    {
        if (_importedResources98 is not { Count: > 0 } resources) return null;
        var previous = _emitters.Skip(_pinnedEmitters98).ToDictionary(owner => (owner.Identity, owner.Definition.ScriptIndex));
        var updated = _emitters.Take(_pinnedEmitters98).ToList();
        foreach (var record in records)
        {
            if (!IsOrdinaryImportedActor98(record.Tag) || !resources.TryGetValue(record.Asset, out var resource)) continue;
            var identity = new Identity(_source, record.Id, record.Tag, record.Asset);
            foreach (var emitter in resource.Emitters)
                updated.Add(previous.TryGetValue((identity, emitter.ScriptIndex), out var owner) ? owner :
                    new() { Identity = identity, Definition = emitter, Enabled = emitter.Enabled });
        }
        return updated.ToArray();
    }

    private PlacedSceneryPfx27(object source, string sprite, NativeOriginalRandom random)
    {
        _source = source;
        _texture = sprite;
        _random = random;
    }

    internal static PlacedSceneryPfx27? ImportedDriver98(NativeObsSceneProjection93 projection,
        IReadOnlyDictionary<SurveyorNativeKuid, PlacedSceneryPfxCatalog27.Resource> resources,
        string sprite, NativeOriginalRandom random)
    {
        var particles = new PlacedSceneryPfx27(projection, sprite, random);
        foreach (var (key, instance) in projection.Actors)
        {
            var actor = instance.Actor;
            if (instance.PlacementIndices.Count == 0 || !IsOrdinaryImportedActor98(actor.Tag) ||
                !resources.TryGetValue(actor.Resource, out var resource)) continue;
            if (actor.Rotation1Bits != 0 || actor.Rotation2Bits != 0)
                throw new InvalidDataException("Imported scenery smoke requires the same rigid yaw-only actor as its body.");
            var identity = new Identity(key.Member, key.Id, actor.Tag, actor.Resource);
            var pose = new Pose(identity, actor.Position, actor.YawBits, actor.Rotation1Bits, actor.Rotation2Bits, actor.Layer);
            Matrix4 body = Matrix4.CreateRotationY(BitConverter.UInt32BitsToSingle(pose.Yaw)) *
                Matrix4.CreateTranslation(instance.RenderPosition);
            foreach (var emitter in resource.Emitters)
            {
                Matrix4 frame = emitter.LocalFrame * body;
                Validate(frame);
                particles._emitters.Add(new() { Identity = identity, Definition = emitter, Enabled = emitter.Enabled,
                    Frame = frame, Pose28 = pose, Visible = !instance.Hidden });
            }
        }
        if (particles.Emitters == 0) return null;
        particles._published = true;
        return particles;
    }
}

public sealed partial class TrainzLabWindow
{
    private PlacedSceneryPfx27? _importedDriverSmoke98;
    private IDisposable? _importedDriverSmokeDraw98;

    private void ResetImportedDriverSmoke98()
    {
        _importedDriverSmokeDraw98?.Dispose();
        _importedDriverSmokeDraw98 = null;
        _importedDriverSmoke98?.Dispose();
        _importedDriverSmoke98 = null;
    }

    private void BindImportedDriverSmoke98(Scene scene, Renderer renderer, EngineSmokeCatalog sprites)
    {
        if (scene.Assets.LocalAddons98.Smoke98 is not { Count: > 0 } definitions ||
            scene.Assets.NativeRemainingPlan93?.Scenery is not { } projection) return;
        if (!projection.Actors.Values.Any(owner => owner.PlacementIndices.Count != 0 && definitions.ContainsKey(owner.Actor.Resource)))
            return;
        InitializeSurveyorApplicationEnvironment28();
        string texture = sprites.SteamTexturePath ?? throw new InvalidDataException("Original -1:6329 scenery smoke sprite is absent.");
        var particles = PlacedSceneryPfx27.ImportedDriver98(projection, definitions, texture,
            _surveyorApplicationEnvironment28!.BorrowSharedRandom());
        if (particles is null) return;
        try { _importedDriverSmokeDraw98 = renderer.BindPlacedParticleProducer27(() => particles.DrawBatches()); }
        catch { particles.Dispose(); throw; }
        _importedDriverSmoke98 = particles;
    }
}
#endif
