using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>
/// Record 83 P1 coupler scaffolding checks. Pure model tests: no route is
/// loaded and no native force is applied. They prove the opt-in graph state,
/// transactional reciprocal edges and identity-based save round trip while the
/// default mode stays the rigid fallback.
/// </summary>
public static class CouplerScaffoldCheck
{
    public static int Run(string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        var results = new List<Dictionary<string, object>>();
        int passed = 0, failed = 0;

        void Check(string name, bool ok, string detail = "")
        {
            results.Add(new Dictionary<string, object>
            {
                ["name"] = name,
                ["pass"] = ok,
                ["detail"] = detail,
            });
            if (ok)
                passed++;
            else
                failed++;
            Console.WriteLine($"coupler-scaffold: {(ok ? "PASS" : "FAIL")} {name}" +
                (ok || detail.Length == 0 ? "" : " - " + detail));
        }

        var graph = new CouplerGraphState();
        Check("default mode is rigid fallback",
            graph.Mode == CouplerStateMode.RigidFallback && !graph.Enabled,
            $"mode={graph.Mode}");

        var a = graph.AddVehicle("1:0:Loco", "Loco", 1, 0, 20, 100000, 1);
        var b = graph.AddVehicle("1:1:Wagon", "Wagon", 1, 1, 15, 50000, 1);
        var c = graph.AddVehicle("1:2:Brake", "Brake", 1, 2, 12, 25000, -1);
        bool duplicateRefused = false;
        try { graph.AddVehicle("1:0:Loco", "Loco", 1, 0, 20, 100000, 1); }
        catch (InvalidOperationException) { duplicateRefused = true; }
        Check("duplicate stable identity is refused", duplicateRefused);

        Check("reciprocal link accepted", graph.TryLink("1:0:Loco", 2, "1:1:Wagon", 1)
            && graph.TryLink("1:1:Wagon", 2, "1:2:Brake", 1));
        (int pairCount, List<string> pairErrors) = graph.ValidateReciprocal();
        Check("link validation finds both pairs",
            pairCount == 2 && pairErrors.Count == 0,
            string.Join("; ", pairErrors));
        Check("reciprocal partner pointers agree",
            a.Rear.PartnerId == b.StableId && a.Rear.PartnerEnd == 1 &&
            b.Front.PartnerId == a.StableId && b.Front.PartnerEnd == 2);

        bool occupiedRefused = !graph.TryLink("1:0:Loco", 2, "1:2:Brake", 1);
        bool selfRefused = !graph.TryLink("1:0:Loco", 1, "1:0:Loco", 2);
        Check("occupied and self links are refused transactionally",
            occupiedRefused && selfRefused &&
            a.Rear.PartnerId == b.StableId && c.Front.PartnerId == b.StableId,
            graph.LastDiagnostic);

        Check("unlink clears both sides",
            graph.TryUnlink("1:0:Loco", 2) &&
            a.Rear.PartnerId.Length == 0 && b.Front.PartnerId.Length == 0 &&
            !graph.TryUnlink("1:0:Loco", 2));
        graph.TryLink("1:0:Loco", 2, "1:1:Wagon", 1);

        graph.Observe(new double[] { 3, 3, 3 }, 100, 0.1, k => k * 17.5);
        Check("rigid mode records coordinates but no momentum",
            graph.Find("1:0:Loco")!.GraphCoordinate == 100 &&
            graph.Find("1:1:Wagon")!.GraphCoordinate == 82.5 &&
            graph.Find("1:0:Loco")!.MomentumKgMps == 0);

        graph.EnableScaffold();
        graph.Observe(new double[] { 2, 2, 2 }, 100, 0.5, k => k * 17.5);
        CouplerVehicleState loco = graph.Find("1:0:Loco")!;
        CouplerVehicleState brake = graph.Find("1:2:Brake")!;
        Check("scaffold momentum is mass*speed*orientation",
            Math.Abs(loco.MomentumKgMps - 200000) < 1e-9 &&
            loco.PreviousMomentumKgMps == 0 &&
            Math.Abs(brake.MomentumKgMps + 50000) < 1e-9);
        double coordBefore = loco.GraphCoordinate;
        graph.Observe(new double[] { 3, 3, 3 }, 101, 0.5, k => k * 17.5);
        Check("scaffold integrator advances coordinate and keeps previous momentum",
            Math.Abs(loco.GraphCoordinate - (coordBefore + 1.5)) < 1e-9 &&
            Math.Abs(loco.PreviousMomentumKgMps - 200000) < 1e-9 &&
            Math.Abs(loco.MomentumKgMps - 300000) < 1e-9 &&
            Math.Abs(loco.SubstepRemainderMeters) < 1e-9);

        SnapshotCouplerGraph snap = graph.ToSnapshot();
        string json = JsonSerializer.Serialize(snap);
        SnapshotCouplerGraph? parsed = JsonSerializer.Deserialize<SnapshotCouplerGraph>(json);
        Check("coupler snapshot json round trip",
            parsed is not null && CouplerGraphState.ValidateSnapshot(parsed) is null &&
            parsed.Vehicles.Count == 3 && parsed.Mode == (int)CouplerStateMode.AuthoritativeScaffold);

        var graph2 = new CouplerGraphState();
        graph2.AddVehicle("1:2:Brake", "Brake", 1, 2, 12, 25000, -1);
        graph2.AddVehicle("1:1:Wagon", "Wagon", 1, 1, 15, 50000, 1);
        graph2.AddVehicle("1:0:Loco", "Loco", 1, 0, 20, 100000, 1);
        graph2.RestoreFromSnapshot(snap);
        (int pairCount2, List<string> pairErrors2) = graph2.ValidateReciprocal();
        Check("restore rebinds edges by identity, not list position",
            graph2.Enabled && pairCount2 == 2 && pairErrors2.Count == 0 &&
            graph2.Find("1:0:Loco")!.Rear.PartnerId == "1:1:Wagon" &&
            graph2.Find("1:1:Wagon")!.Front.PartnerId == "1:0:Loco" &&
            graph2.Find("1:1:Wagon")!.Rear.PartnerId == "1:2:Brake" &&
            Math.Abs(graph2.Find("1:0:Loco")!.MomentumKgMps - 300000) < 1e-9 &&
            graph2.LastDiagnostic.Length == 0,
            graph2.LastDiagnostic);

        snap.Vehicles.Single(v => v.StableId == "1:0:Loco").Rear.PartnerId = "9:9:Missing";
        var graph3 = new CouplerGraphState();
        graph3.AddVehicle("1:0:Loco", "Loco", 1, 0, 20, 100000, 1);
        graph3.RestoreFromSnapshot(snap);
        (_, List<string> missingErrors) = graph3.ValidateReciprocal();
        Check("missing saved partner is reported, not silent",
            missingErrors.Count > 0 && graph3.LastDiagnostic.Contains("missing partner"),
            graph3.LastDiagnostic);

        snap.Vehicles[0].MomentumKgMps = double.NaN;
        Check("non-finite snapshot is refused",
            CouplerGraphState.ValidateSnapshot(snap) is not null);

        var badMode = new SnapshotCouplerGraph { Mode = 99 };
        Check("newer/unknown mode is refused",
            CouplerGraphState.ValidateSnapshot(badMode) is not null);

        var resultsDoc = new Dictionary<string, object>
        {
            ["schema"] = "record83-coupler-scaffold-check/1",
            ["passed"] = passed,
            ["failed"] = failed,
            ["defaultMode"] = nameof(CouplerStateMode.RigidFallback),
            ["checks"] = results,
            ["qualification"] = "Pure model checks. No route loaded, no native " +
                "force applied, no pose moved; save-by-identity round trip only.",
        };
        File.WriteAllText(Path.Combine(outputDir, "coupler-scaffold-results.json"),
            JsonSerializer.Serialize(resultsDoc,
                new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"coupler-scaffold-check: {passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }
}
