#if TRAINZLAB_SURVEYOR_90S1
using System.Diagnostics;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed class ClassicSceneryDetailInstance98(ClassicSceneryDetail98 detail,
    int prior = ClassicSceneryDetail98.Unselected)
{
    internal ClassicSceneryDetail98 Detail { get; } = detail;
    internal int Level { get; private set; } = prior;
    private SceneryBatch? _originBatch;
    private int _originSlot;

    internal readonly record struct Slot(ClassicSceneryDetailInstance98 Owner, ClassicSceneryDetail98.Part Part)
    {
        internal bool IsVisible => Part.Includes(Owner.Level);
    }

    internal void Bind(SceneryBatch batch, int slot, ClassicSceneryDetail98.Part part)
    {
        if (_originBatch is null && !part.Night)
        {
            _originBatch = batch;
            _originSlot = slot;
        }
        batch.ClassicDetailSlots98 ??= new Slot?[batch.Count];
        batch.ClassicDetailSlots98[slot] = new(this, part);
    }

    internal void Advance(Vector3 eye, float observerMinimum, int preset, bool night)
    {
        var actor = _originBatch ?? throw new InvalidDataException("Classic scenery detail has no day body placement.");
        Level = Detail.Advance(Level, preset, actor.Models[_originSlot].ExtractTranslation(), eye, observerMinimum, night);
    }
}

public sealed partial class Scene
{
    private readonly List<ClassicSceneryDetailInstance98> _placedClassicDetails98 = [];
    internal ClassicSceneryDetailInstance98[] EditorClassicDetails98 { get; set; } = [];

    private Dictionary<int, (ClassicSceneryDetailInstance98 Owner, ClassicSceneryDetail98.Part Part)> PrepareClassicDetails98()
    {
        var result = new Dictionary<int, (ClassicSceneryDetailInstance98, ClassicSceneryDetail98.Part)>();
        var resources = Assets.LocalAddons98.ClassicDetailMeshes98;
        if (resources.Count == 0 || Assets.NativeRemainingPlan93?.Scenery is not { } scenery) return result;
        foreach (var actor in scenery.Actors.Values)
        {
            ClassicSceneryDetailInstance98? instance = null;
            foreach (int placement in actor.PlacementIndices)
            {
                if (!resources.TryGetValue(Assets.Placements[placement].MeshId, out var resource)) continue;
                instance ??= new(resource.Detail);
                if (!ReferenceEquals(instance.Detail, resource.Detail))
                    throw new InvalidDataException("An imported scenery occurrence has inconsistent mesh detail owners.");
                result.Add(placement, (instance, resource.Part));
            }
            if (instance is not null) _placedClassicDetails98.Add(instance);
        }
        return result;
    }

    internal int ClassicNamePlacement98(IEnumerable<int> placements)
    {
        var details = Assets.LocalAddons98.ClassicDetailMeshes98;
        foreach (int placement in placements)
            if (!details.TryGetValue(Assets.Placements[placement].MeshId, out var part) || part.Part.NameMount)
                return placement;
        return -1;
    }

    internal bool HasClassicDetails98 => _placedClassicDetails98.Count != 0 || EditorClassicDetails98.Length != 0;

    internal void PrepareClassicDetailFrame98(Vector3 eye, float observerMinimum, int preset, bool night)
    {
        foreach (var owner in _placedClassicDetails98) owner.Advance(eye, observerMinimum, preset, night);
        foreach (var owner in EditorClassicDetails98) owner.Advance(eye, observerMinimum, preset, night);
    }
}

public sealed partial class Renderer
{
    private Scene? _classicDetailCameraScene98;
    private Vector3 _classicDetailEye98;
    private long _classicDetailSample98;

    private void PrepareClassicSceneryDetail98(Scene scene, Vector3 eye)
    {
        if (!scene.HasClassicDetails98)
        {
            _classicDetailCameraScene98 = null;
            return;
        }

        long now = Stopwatch.GetTimestamp();
        float speed = ReferenceEquals(_classicDetailCameraScene98, scene) && now > _classicDetailSample98
            ? (eye - _classicDetailEye98).Length / (float)Stopwatch.GetElapsedTime(_classicDetailSample98, now).TotalSeconds
            : 0;
        _classicDetailCameraScene98 = scene;
        _classicDetailEye98 = eye;
        _classicDetailSample98 = now;

        var view = ExternalSplineLodView98.FromObserver(eye, 0, SceneryDetail94 * .5f, speed);
        scene.PrepareClassicDetailFrame98(eye, view.MinimumDistanceSquared, 2 - SceneryDetail94,
            Environment.NightFactor > NightMeshThreshold);
    }
}
#endif
