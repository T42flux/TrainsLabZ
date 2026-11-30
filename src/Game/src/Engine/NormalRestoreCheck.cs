using System;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Focused headless check for the normal restore path's shared cores: the
/// NormalSavedIdentities rules and NativeSnapshotRestore manager-state restore (validation,
/// apply, refusal, legacy policy and unchanged live state). It uses the real loaded scene,
/// network and TrainSim managers; it does not mutate the scene or network on refusal.</summary>
public static class NormalRestoreCheck
{
    public static int Run(string assetsDir, string outDir, string? mapId)
    {
        Directory.CreateDirectory(outDir);
        var results = new List<object>();
        int failed = 0;
        void Check(string name, bool pass, object detail)
        {
            results.Add(new { name, pass, detail });
            if (!pass) failed++;
            Console.WriteLine((pass ? "PASS " : "FAIL ") + name);
        }
        SceneAssets assets = AssetLoader.Load(assetsDir, mapId);
        TrackNetwork network = TrackNetwork.CreateSimNetwork(assets);
        TrainSim sim = TrainSim.Build(network,
            ConsistLayout.Resolve(assets.Consists, assets.Meshes));
        Train train = sim.Trains[0];
        var graph = train.Physics.EngineControls.Graph;

        // identity rules
        SessionSnapshotDoc Doc(params (uint Car, uint Manager)[] rows)
        {
            var d = new SessionSnapshotDoc();
            foreach (var row in rows)
            {
                var t = new SnapshotTrain { Name = "fixture", ConsistIndex = 0 };
                t.Vehicles.Add(new SnapshotVehicle { Name = "car", NativeIdentity = row.Car });
                if (row.Manager != 0 || row.Car == 0)
                    t.NativeManager = new SnapshotNativeManagerState { ManagerId = row.Manager };
                d.Trains.Add(t);
            }
            return d;
        }
        bool Refused(Action action, string needle)
        {
            try { action(); return false; }
            catch (InvalidDataException e) { return e.Message.Contains(needle); }
        }
        var ok = Doc((7, 100001), (8, 100002));
        ok.IdentityCeiling = 200000;
        bool validIds = NormalSavedIdentities.Validate(ok).Identities.Count == 4;
        var ceilingSet = NormalSavedIdentities.Validate(ok);
        Check("normal restore: valid IDs validate with their ceiling",
            validIds && ceilingSet.Ceiling == 200000 && ceilingSet.Identities.Contains(100001),
            new { validIds, ceiling = ceilingSet.Ceiling });
        var dup = Doc((7, 0), (7, 100002));
        dup.IdentityCeiling = 200000;
        Check("normal restore: repeated car/manager identity refused",
            Refused(() => NormalSavedIdentities.Validate(dup), "reused"), new { });
        var sentinel = Doc((uint.MaxValue, 0));
        sentinel.IdentityCeiling = 200000;
        Check("normal restore: sentinel identity refused",
            Refused(() => NormalSavedIdentities.Validate(sentinel), "Invalid saved native identity"), new { });
        var lowCeiling = Doc((7, 100001));
        lowCeiling.IdentityCeiling = 100;
        Check("normal restore: ceiling below the highest ID refused",
            Refused(() => NormalSavedIdentities.Validate(lowCeiling), "below the highest"), new { });
        var noCeiling = Doc((7, 100001));
        Check("normal restore: identities without a ceiling refused",
            Refused(() => NormalSavedIdentities.Validate(noCeiling), "without a ceiling"), new { });
        var ceilingOnly = new SessionSnapshotDoc { IdentityCeiling = 200000 };
        Check("normal restore: ceiling without identities refused",
            Refused(() => NormalSavedIdentities.Validate(ceilingOnly), "ceiling without"), new { });
        var legacy = new SessionSnapshotDoc();
        Check("normal restore: legacy zero-identity save is supported",
            NormalSavedIdentities.Validate(legacy).Identities.Count == 0, new { });

        // manager-state restore rules against the real train graph
        var snapshot = new SnapshotNativeManagerState
        {
            ManagerId = 0, FrontBlockSeen = 1, FrontBlockDistance = 17.5,
            FrontBlockObject = 100000, RearBlockSeen = 0, RearBlockDistance = 0,
            RearBlockObject = 0, MembershipSerial = 44, DeclaredMemberCount = 1,
            TrainLength = 21.5f
        };
        train.NativeIdentity = 100001;
        NativeSnapshotRestore.Apply(train, snapshot);
        bool applied = graph.State.FrontBlockSeen == 1 &&
            Math.Abs(graph.State.FrontBlockDistance - 17.5) < 1e-9 &&
            graph.State.FrontBlockObject == 100000 && graph.State.MembershipSerial == 44 &&
            graph.State.DeclaredMemberCount == 1 &&
            Math.Abs(graph.State.TrainLength - 21.5f) < 1e-6f &&
            ReferenceEquals(train.NativeManager, graph);
        Check("normal restore: manager rows/serial/count/length restore into the real graph",
            applied, new { applied });
        var badCount = new SnapshotNativeManagerState { DeclaredMemberCount = traincars(train) + 1 };
        Check("normal restore: declared count above the restored membership refused",
            Refused(() => NativeSnapshotRestore.Apply(train, badCount), "Invalid saved native manager state"),
            new { });
        var badId = new SnapshotNativeManagerState { ManagerId = 100002 };
        Check("normal restore: manager identity must match the restored train identity",
            Refused(() => NativeSnapshotRestore.Apply(train, badId), "manager identity"), new { });
        train.NativeIdentity = 0;
        var legacyManager = new SnapshotNativeManagerState { ManagerId = 0, MembershipSerial = 7 };
        NativeSnapshotRestore.Apply(train, legacyManager);
        Check("normal restore: legacy manager state loads without inventing an identity",
            graph.State.MembershipSerial == 7 && train.NativeIdentity == 0, new { });
        string before = JsonSerializer.Serialize(new
        {
            serial = graph.State.MembershipSerial,
            front = graph.State.FrontBlockObject,
            count = graph.State.DeclaredMemberCount
        });
        try { NativeSnapshotRestore.Apply(train, badCount); } catch (InvalidDataException) { }
        string after = JsonSerializer.Serialize(new
        {
            serial = graph.State.MembershipSerial,
            front = graph.State.FrontBlockObject,
            count = graph.State.DeclaredMemberCount
        });
        Check("normal restore: refused manager restore leaves the live graph unchanged",
            before == after, new { before, after });

        File.WriteAllText(Path.Combine(outDir, "normal-restore-check.json"),
            JsonSerializer.Serialize(new { pass_ = failed == 0, checks = results.Count, failed, results },
                new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine(failed == 0
            ? "normal-restore-check: " + results.Count + " passed, 0 failed"
            : "normal-restore-check: " + failed + " FAILED");
        return failed == 0 ? 0 : 1;
    }

    private static int traincars(Train train) => train.Vehicles.Count;
}
