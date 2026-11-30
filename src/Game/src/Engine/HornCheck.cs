using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// Report 72 A01 acceptance run: per-consist horn ledger for the installed
/// routes plus bounded in-process behaviour checks (hold/release, one-shot,
/// blast end, double press, train switching, pause, voice cleanup) and a
/// format probe for every staged clip. Works with or without an OpenAL
/// device: headless runs still record the event log.
/// </summary>
public static class HornCheck
{
    public static int Run(string assetsDir, string outDir, string? onlyMap)
    {
        Directory.CreateDirectory(outDir);
        string[] maps = onlyMap is not null
            ? new[] { onlyMap }
            : new[]
            {
                "british-midlands", "outback-australia",
                "usa-city-and-country",
            };
        using var audio = new AudioEngine(assetsDir);
        Console.WriteLine($"horn-audit: {audio.Status}");
        Console.WriteLine($"horn-audit: {audio.HornMappingStatus}");

        var rows = new List<object>();
        var failures = new List<string>();
        int resolved = 0, hornless = 0;
        foreach (string map in maps)
        {
            SceneAssets assets;
            try
            {
                assets = AssetLoader.Load(assetsDir, map);
            }
            catch (Exception e)
            {
                failures.Add($"{map}: scene load failed: {e.Message}");
                continue;
            }
            Console.WriteLine($"horn-audit: {map}: {assets.Consists.Count} " +
                              "consists");
            for (int i = 0; i < assets.Consists.Count; i++)
            {
                ConsistInfo c = assets.Consists[i];
                List<string> vehicles = c.Vehicles
                    .Select(v => v.Name).ToList();
                string? id = audio.ResolveHorn(c.Name, vehicles);
                string? loco = vehicles.FirstOrDefault(v =>
                    audio.ResolveHornForVehicle(v) is not null);
                AudioEngine.HornSpec? spec = audio.HornSpecFor(id);
                if (id is null)
                    hornless++;
                else
                    resolved++;
                var row = new
                {
                    map,
                    consistIndex = i,
                    consist = c.Name,
                    vehicleCount = vehicles.Count,
                    vehicles,
                    firstVehicle = vehicles.FirstOrDefault() ?? "",
                    locomotive = loco ?? "",
                    hornId = id ?? "",
                    hornsound = spec?.HornsoundKuid ?? "",
                    semantics = spec?.Semantics ?? "",
                    fallback = spec?.Fallback ?? false,
                    fallbackReason = spec?.FallbackReason ?? "",
                    sourceEntry = spec?.SourceEntry ?? "",
                };
                rows.Add(row);
                Console.WriteLine($"  [{i,2}] {c.Name,-28} " +
                    $"{(id ?? "(no horn)"),-22} {spec?.Semantics ?? ""}" +
                    $"{(spec?.Fallback == true ? " FALLBACK" : "")}");
            }
            if (assets.Consists.Count == 0)
                failures.Add($"{map}: no consists loaded");
        }
        if (!audio.HornMappingLoaded)
            failures.Add("horn_mapping.json was not loaded");

        var checks = new List<object>();
        void Check(string name, bool ok, string detail)
        {
            checks.Add(new { check = name, ok, detail });
            Console.WriteLine($"horn-check: {(ok ? "PASS" : "FAIL")} " +
                              $"{name} ({detail})");
            if (!ok)
                failures.Add(name + ": " + detail);
        }

        List<AudioEngine.HornSpec> specs = audio.Horns.Values
            .OrderBy(s => s.Id, StringComparer.Ordinal).ToList();
        // Test fade-only release separately from authored end clips, whose
        // device playback runs in wall-clock time. The old audit asserted
        // immediate deletion and therefore rejected the recovered fade.
        AudioEngine.HornSpec? loopHorn = specs.FirstOrDefault(s => s.Loop is not null && s.End is null);
        void DrainRelease(AudioEngine.HornSpec spec)
        {
            float Seconds(string? id) => id is null ? 0 :
                AudioEngine.ProbeWav(ResolveClipPath(assetsDir,id))?.Seconds ?? 0;
            float bound = Math.Max(.75f,Seconds(spec.Start)+.15f) +
                          spec.ReleaseCrossfadeSeconds + Seconds(spec.End) + .1f;
            int frames = (int)Math.Ceiling(bound*120);
            for(int i=0;i<frames && audio.ActiveHornVoices>0;i++)
            {
                audio.Tick(1f/120f);
                if(spec.End is not null)Thread.Sleep(9);
            }
        }
        AudioEngine.HornSpec? oneShot = specs.FirstOrDefault(
            s => s.Loop is null && s.Start is null);
        string firstConsist = rows.Count > 0
            ? (string)rows[0].GetType().GetProperty("consist")!
                .GetValue(rows[0])! : "";

        // format probe: every staged clip must decode as PCM in its original
        // bit depth/rate (8-bit 22050 included).
        var formats = new List<object>();
        int formatBad = 0;
        foreach (AudioEngine.HornSpec spec in specs)
        {
            foreach (string clipId in new[] { spec.Id, spec.Start, spec.Loop,
                         spec.End }.Where(c => c is not null)!
                     .Cast<string>())
            {
                string path = ResolveClipPath(assetsDir, clipId);
                var info = path.Length > 0
                    ? AudioEngine.ProbeWav(path) : null;
                if (info is null)
                    formatBad++;
                formats.Add(new
                {
                    horn = spec.Id, clip = clipId,
                    file = Path.GetFileName(path),
                    rate = info?.Rate ?? 0, channels = info?.Channels ?? 0,
                    bits = info?.Bits ?? 0,
                    seconds = info is null ? 0f
                        : MathF.Round(info.Value.Seconds, 3),
                    pcm = info is not null,
                });
            }
        }
        Check("original clip formats decode (no silent failure)",
            specs.Count > 0 && formatBad == 0,
            $"{formats.Count} clips, {formatBad} undecodable");

        if (loopHorn is not null)
        {
            audio.ClearHornEvents();
            bool started = audio.StartHorn(loopHorn.Id, null, 1f, "audit:hold",
                firstConsist);
            int voices = audio.ActiveHornVoices;
            audio.Tick(0.6f);
            bool stillHeld = audio.ActiveHornVoices == 1;
            audio.ReleaseHorn("audit:hold");
            bool fading = !audio.Enabled || audio.ActiveHornVoices == 1;
            DrainRelease(loopHorn);
            bool cleaned = audio.ActiveHornVoices == 0;
            Check("hold/release preserves fade then retires", started && voices == 1 &&
                stillHeld && fading && cleaned,
                $"{loopHorn.Id} voices {voices}->{audio.ActiveHornVoices}, " +
                $"events {audio.HornEvents.Count}");
            Check("hold release logs a release event",
                audio.HornEvents.Any(e => e.Action == "release"),
                string.Join(",", audio.HornEvents.Select(e => e.Action)));
        }
        else
        {
            Check("hold/release start-loop-end", false,
                "no loop horn in the mapping");
        }

        if (oneShot is not null)
        {
            audio.StartHorn(oneShot.Id, null, 1f, "audit:oneshot", "one-shot");
            audio.Tick(3.0f);
            audio.ReleaseHorn("audit:oneshot");
            Check("one-shot hornsound needs no release",
                audio.ActiveHornVoices == 0, oneShot.Id);
        }
        else
        {
            Check("one-shot hornsound needs no release", false,
                "no one-shot horn in the mapping");
        }

        if (loopHorn is not null)
        {
            audio.PlayHornBlast(loopHorn.Id, null, 1f, 0.4f, "audit:blast");
            audio.Tick(0.5f);
            bool ended = audio.HornEvents.Any(e=>e.Action=="blast-end");
            DrainRelease(loopHorn);
            Check("script blast ends by itself",
                ended && audio.ActiveHornVoices == 0,
                $"{loopHorn.Id} voices {audio.ActiveHornVoices}");
        }

        if (loopHorn is not null)
        {
            audio.StartHorn(loopHorn.Id, null, 1f, "audit:double", "double");
            audio.StartHorn(loopHorn.Id, null, 1f, "audit:double", "double");
            bool oneVoice = audio.ActiveHornVoices == 1;
            audio.ReleaseHorn("audit:double");
            DrainRelease(loopHorn);
            Check("a repeated press accumulates no voices", oneVoice &&
                audio.ActiveHornVoices == 0,
                $"voices {audio.ActiveHornVoices}");
        }

        // switching trains: the active locomotive's horn must change with it.
        if (specs.Count >= 2)
        {
            audio.ClearHornEvents();
            audio.StartHorn(specs[0].Id, null, 1f, "audit:switch", "train-a");
            audio.ReleaseHorn("audit:switch");
            DrainRelease(specs[0]);
            audio.StartHorn(specs.Last().Id, null, 1f, "audit:switch",
                "train-b");
            audio.ReleaseHorn("audit:switch");
            DrainRelease(specs.Last());
            var ids = audio.HornEvents
                .Where(e => e.Action is "down" or "oneshot" or "down-headless")
                .Select(e => e.Id).ToList();
            Check("switching trains switches horns", ids.Count >= 2 &&
                ids[0] != ids[^1], string.Join(" -> ", ids));
        }
        else
        {
            Check("switching trains switches horns", false,
                "fewer than two distinct horns in the mapping");
        }

        audio.PauseAll();
        bool paused = audio.HornPaused;
        audio.ResumeAll();
        Check("pause freezes and resume restores horn state",
            paused && !audio.HornPaused, $"paused={paused}");
        Check("voice cleanup leaves no active voices",
            audio.ActiveHornVoices == 0,
            $"active={audio.ActiveHornVoices}");

        var report = new
        {
            schema = "record72-horn-audit/1",
            generatedUtc = DateTime.UtcNow.ToString("o"),
            assetsDir,
            audioStatus = audio.Status,
            hornMappingStatus = audio.HornMappingStatus,
            hornMappingLoaded = audio.HornMappingLoaded,
            hornsMapped = audio.HornsMapped,
            enabled = audio.Enabled,
            resolvedConsists = resolved,
            hornlessConsists = hornless,
            consists = rows,
            matches = rows.Count(r =>
                (string)r.GetType().GetProperty("hornId")!.GetValue(r)! != ""),
            checks,
            formats,
            events = audio.HornEvents,
            failures,
        };
        int passedChecks = 0;
        foreach (object check in checks)
        {
            var prop = check.GetType().GetProperty("ok");
            if (prop is not null && prop.GetValue(check) is true)
                passedChecks++;
        }
        string auditPath = Path.Combine(outDir, "horn_audit.json");
        File.WriteAllText(auditPath,
            JsonSerializer.Serialize(report,
                new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"horn-audit: {resolved} horned / {hornless} " +
            "hornless consists, " + passedChecks + " checks passed, " +
            failures.Count + " failures");
        Console.WriteLine("horn-audit: wrote " + auditPath);
        return failures.Count == 0 ? 0 : 1;
    }

    private static string ResolveClipPath(string assetsDir, string clipId)
    {
        string path = Path.Combine(assetsDir, "sounds", clipId + ".wav");
        if (File.Exists(path))
            return path;
        // The mapping may point at an existing manifest file with another
        // stem; read the file name from the mapping document.
        string map = Path.Combine(assetsDir, "sounds", "horn_mapping.json");
        if (!File.Exists(map))
            return "";
        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(map));
            if (doc.RootElement.TryGetProperty("sounds", out var sounds) &&
                sounds.TryGetProperty(clipId, out var s) &&
                s.TryGetProperty("file", out var f))
            {
                string file = Path.Combine(assetsDir, "sounds",
                    f.GetString() ?? "");
                return File.Exists(file) ? file : "";
            }
        }
        catch { /* audit must not throw */ }
        return "";
    }
}
