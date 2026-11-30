using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private string? _portalTestPath;
    private double _portalTestStart;
    private double _portalTestProgress;
    private void StartPortalTest()
    {
        _portalTestPath = Environment.GetEnvironmentVariable("TRAINZLAB_PORTAL_TEST");
        if (string.IsNullOrEmpty(_portalTestPath)) return;
        Directory.CreateDirectory(_portalTestPath);
        ToggleSimForCrossingRun();
        if (_sim is null || _scene is null) throw new InvalidOperationException("portal test needs sim");
        var portal = _scene.Assets.Portals[0];
        Vector3 axis = portal.TubeDirection;
        var train = _sim.Trains[0];
        // The second lane of the approach deck is an authored dead-end stub.
        // h141 is the source rail continuation into the portal, so start on it.
        var approach = _scene.Assets.LinkHandles.First(h => h.Handle == 141);
        Vector3 start = new(approach.A[0], approach.A[1], approach.A[2]);
        TrackPose pose = _sim.Network.Project(start, railOnly: true).Pose;
        pose.Dir = 1;
        Vector3 dir = _sim.Network.DirectionAt(pose);
        pose.Dir = (sbyte)((Vector3.Dot(dir, axis) > 0 ? 1 : -1) * train.Direction);
        train.PlaceFrontAt(pose);
        _consistIndex = 0;
        _portalDepth.Clear(); _portalEntered.Clear();
        _portalTestStart = _clock;
        _camera?.TeleportTo(portal.Position, new Vector3(25, 20, -65));
        SaveScreenshot(Path.Combine(_portalTestPath, "before.png"));
        Console.WriteLine($"portal-test: placed on source approach h141, dir {pose.Dir}, travel {train.Direction}");
    }
    private void PortalTestTick()
    {
        if (_portalTestPath is null || _sim is null) return;
        Train train = _sim.Trains[0];
        if (_clock - _portalTestProgress > 5)
        {
            _portalTestProgress = _clock;
            Console.WriteLine($"portal-test: t {_clock-_portalTestStart:F1}, front {train.FrontPosition}, speed {train.Speed:F2}, dcc {train.VmDccThrottle}, blocked {train.BlockedFrames}");
            if (!train.Consumed && train.VmDccThrottle is null or <= 0)
                _gslHost?.SendControl(0, dcc: 0.5f);
        }
        bool consumed = _sim.Trains[0].Consumed;
        if (!consumed && _clock - _portalTestStart < 150) return;
        SaveScreenshot(Path.Combine(_portalTestPath, "after.png"));
        bool emptyFeed = _gslState.GslTrains[0].Vehicles.Count == 0;
        bool pass = consumed && emptyFeed && _scene!.Consists[0].Hidden && _portalEntered.Count == 1;
        File.WriteAllText(Path.Combine(_portalTestPath, "summary.txt"),
            $"portal run {(pass ? "PASS" : "FAIL")}\nentered {_portalEntered.Count}, consumed {consumed}, empty feed {emptyFeed}\n");
        Console.WriteLine($"portal-test: {(pass ? "PASS" : "FAIL")}");
        Close();
    }
    private readonly Dictionary<(int Train, int Portal), float> _portalDepth = new();
    private readonly HashSet<(int Train, int Portal)> _portalEntered = new();

    /// <summary>Feed the native entry thread when the front crosses the mouth.
    /// Retire the consist once its full occupied extent is inside the tube.</summary>
    private void UpdatePortalPassages()
    {
        if (_sim is null || _scene is null) return;
        // The direct source owner consumes actual cars from the original
        // attached-track trigger packets. The historical mouth-plane fit
        // below must never independently hide or retire that same train.
        if(_gslHost is{IsInProcess83:true})return;
        for (int i = 0; i < _sim.Trains.Count; i++)
        {
            Train train = _sim.Trains[i];
            if (train.Consumed) continue;
            for (int p = 0; p < _scene.Assets.Portals.Count; p++)
            {
                var portal = _scene.Assets.Portals[p];
                Vector3 axis = portal.TubeDirection;
                Vector3 rel = train.FrontPosition - portal.Position;
                float depth = Vector3.Dot(rel, axis);
                var key = (i, p);
                bool had = _portalDepth.TryGetValue(key, out float previous);
                _portalDepth[key] = depth;
                Vector3 transverse = rel - axis * depth;
                if (!_portalEntered.Contains(key) && had && previous < 0 && depth >= 0 &&
                    new Vector2(transverse.X, transverse.Z).Length < 3.5f &&
                    MathF.Abs(rel.Y) < 2f)
                {
                    _portalEntered.Add(key);
                    _gslHost?.PortalEnter(i, train.FrontVehicleIndex);
                    // M7: stable authoring identity (KUID), never the Portals list index.
                    CompiledTriggerBridge83.NotifyPortalPassage(train,
                        "portal:" + portal.KuidUser.ToString(
                            System.Globalization.CultureInfo.InvariantCulture) + ":" +
                        portal.KuidContent.ToString(
                            System.Globalization.CultureInfo.InvariantCulture), "enter");
                    Console.WriteLine($"portal-entry: train {i} {train.Name}, native Object/InnerEnter");
                    if (_portalTestPath is not null)
                        SaveScreenshot(Path.Combine(_portalTestPath, "entry.png"));
                }
                if (!_portalEntered.Contains(key)) continue;
                float rear = float.MaxValue;
                foreach (TrainVehicle v in train.Vehicles)
                {
                    Vector3 centre = _sim.Network.PositionAt(v.Pose);
                    Vector3 dir = _sim.Network.DirectionAt(v.Pose);
                    rear = MathF.Min(rear, Vector3.Dot(centre - portal.Position, axis) -
                        MathF.Abs(Vector3.Dot(dir, axis)) * v.Length * 0.5f);
                }
                if (rear <= 0) continue;
                CompiledTriggerBridge83.NotifyPortalPassage(train,
                    "portal:" + portal.KuidUser.ToString(
                        System.Globalization.CultureInfo.InvariantCulture) + ":" +
                    portal.KuidContent.ToString(
                        System.Globalization.CultureInfo.InvariantCulture), "leave");
                train.Consumed = true;
                foreach(var v in train.Vehicles)_scene.SetConsistVehicleVisible(v.SourceConsistIndex,v.SourceVehicleIndex,false);
                // Preserve the legacy whole-consist flag only if all its source
                // vehicles still belong to this consumed train.
                foreach(var group in train.Vehicles.GroupBy(v=>v.SourceConsistIndex))
                    if(group.Count()==_scene.Consists[group.Key].VehicleCount)_scene.Consists[group.Key].Hidden=true;
                Console.WriteLine($"portal-consumed: train {i}, whole train inside ({rear:F2} m rear clearance)");
            }
        }
    }
}
