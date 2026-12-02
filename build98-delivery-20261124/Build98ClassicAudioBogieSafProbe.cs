internal static partial class Build98AndroidClassicSafProbe
{
    private const System.Reflection.BindingFlags ReceiverMember = System.Reflection.BindingFlags.Instance |
        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
    private const System.Reflection.BindingFlags ReceiverMethod = System.Reflection.BindingFlags.Static |
        System.Reflection.BindingFlags.NonPublic;

    private static object? ReceiverValue(object owner, string name) =>
        owner.GetType().GetProperty(name, ReceiverMember)!.GetValue(owner);

    private static System.Collections.IEnumerable LoadReceiverVehicle(string stock, string root)
    {
        var load = typeof(TrainzLab.Assets.AssetLoader).GetMethod("LoadPreparedVehicles98", ReceiverMethod)!;
        TrainzLab.Engine.TrainPhysicsCatalog.Load(stock);
        return (System.Collections.IEnumerable)load.Invoke(null, [null, stock,
            new List<TrainzLab.Assets.MeshData>(), new List<TrainzLab.Assets.MaterialData>(),
            new Dictionary<string, TrainzLab.Assets.TextureImage>(StringComparer.Ordinal), root])!;
    }

    private static object VerifyDieselAudio(string stock, string state, JsonNode row)
    {
        string key = ProbeText(row, "kuid"), passive = ProbeText(row, "passive");
        string root = ExactVehicle(stock, state, key, 2);
        string passiveRoot = ExactVehicle(stock, state, passive, 2);
        string host = ProbeText(row, "host");
        Require(BakedSnapshot(Path.Combine(root, "original")).SequenceEqual(BakedSnapshot(Path.Combine(host, "original"))) &&
            FileHash(Path.Combine(root, "meshes.bin")) == FileHash(Path.Combine(host, "meshes.bin")),
            "The selected diesel changed original body, truck, engine or sound members.");
        var loaded = LoadReceiverVehicle(stock, root).Cast<object>().Single();
        var oracle = LoadReceiverVehicle(stock, host).Cast<object>().Single();
        var quiet = LoadReceiverVehicle(stock, passiveRoot).Cast<object>().Single();
        Require(((TrainzLab.Engine.QuickDriveVehicleTemplate)ReceiverValue(loaded, "Template")!).Spec.Powered &&
            ReceiverValue(quiet, "DieselAudio") is null && ReceiverValue(quiet, "HornAudio") is null,
            "The ordinary prepared receiver lost diesel power or gave the passive sibling diesel audio.");
        object? engine = ReceiverValue(loaded, "DieselAudio");
        object? horn = ReceiverValue(loaded, "HornAudio");
        string? expectedEngine = row["engineAudio"]?.GetValue<string>(), expectedHorn = row["hornAudio"]?.GetValue<string>();
        bool twoPart = row["twoPart"]!.GetValue<bool>();
        Require((engine is null) == (expectedEngine is null) && (horn is null) == (expectedHorn is null),
            "The ordinary prepared receiver added or lost an authored audio provider.");

        Dictionary<string, string> CompareSamples(object bank, string property)
        {
            var samples = (IReadOnlyDictionary<string, byte[]>)ReceiverValue(bank, "Samples")!;
            var expected = (IReadOnlyDictionary<string, byte[]>)ReceiverValue(ReceiverValue(oracle, property)!, "Samples")!;
            Require(samples.Count == expected.Count && samples.All(item => expected.TryGetValue(item.Key, out var bytes) &&
                item.Value.AsSpan().SequenceEqual(bytes)), "Decoded sample role or WAV source bytes changed for " + property);
            return samples.ToDictionary(item => item.Key,
                item => Convert.ToHexString(SHA256.HashData(item.Value)).ToLowerInvariant(), StringComparer.Ordinal);
        }

        Dictionary<string, string> powerSamples = [], hornSamples = [];
        if (engine is not null)
        {
            object profile = ReceiverValue(engine, "Profile")!;
            Require((string)ReceiverValue(profile, "Kuid")! == expectedEngine &&
                Convert.ToInt32(ReceiverValue(profile, "Style")) == 0 && (bool)ReceiverValue(profile, "IsRamping")! &&
                (bool)ReceiverValue(profile, "IsFading")! && Convert.ToSingle(ReceiverValue(profile, "Speedup")) == 1.25f,
                "The native diesel ramp style, provider or speed-up differs.");
            powerSamples = CompareSamples(engine, "DieselAudio");
            Require(powerSamples.Count == 24, "The parsed diesel sound bank dropped some idle or transition samples.");
        }
        if (horn is not null)
        {
            Require((string)ReceiverValue(horn, "SourceKey")! == expectedHorn &&
                (bool)ReceiverValue(horn, "TwoPart")! == twoPart, "The exact horn provider or phase policy moved.");
            hornSamples = CompareSamples(horn, "HornAudio");
            Require(hornSamples.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(twoPart ? ["start", "loop", "end", "bell"] : ["main"]),
                "The native horn lost an authored phase or bell.");
        }
        return new { key, passive, engine = expectedEngine, horn = expectedHorn, twoPart, powerSamples, hornSamples };
    }

    private static object VerifyAnimatedBogie(string stock, string state, JsonNode row)
    {
        string key = ProbeText(row, "kuid");
        string root = ExactVehicle(stock, state, key, 1);
        var manifest = ReadProbeJson(Path.Combine(root, "vehicle.json"));
        foreach (var source in manifest["sources"]!.AsObject())
        {
            string asset = "kuid2 " + WagonManifestKey(source.Value!["kuid"]).Replace(':', ' ');
            string original = Directory.EnumerateDirectories(ProbeText(row, "owners"), asset, SearchOption.AllDirectories).Single();
            Require(BakedSnapshot(Path.Combine(root, "original", source.Key)).SequenceEqual(BakedSnapshot(original)),
                "A body, engine, model or KIN member changed for " + source.Key);
        }
        bool explicitReverse = row["explicitReverse"]!.GetValue<bool>();
        var rearSource = manifest["bogeys"]![1]!["reversed"];
        Require((rearSource?.GetValue<int>() ?? 0) == (explicitReverse ? 1 : 0),
            "The portable truck lost the distinction between authored reversal and a turned source mount.");

        var list = LoadReceiverVehicle(stock, root);
        var receiver = list.Cast<object>().Single();
        var template = (TrainzLab.Engine.QuickDriveVehicleTemplate)ReceiverValue(receiver, "Template")!;
        var rig = (TrainzLab.Assets.VehicleAnimationCatalogue.Vehicle)ReceiverValue(receiver, "Animation")!;
        var include = typeof(TrainzLab.Assets.VehicleAnimationCatalogue).GetMethod("IncludePrepared98", ReceiverMethod)!;
        var catalogue = (TrainzLab.Assets.VehicleAnimationCatalogue)include.Invoke(null, [null, list])!;
        catalogue.BindOriginalParts(rig, template.Parts);
        var model = new TrainzLab.Engine.NativeVehicleAnimationModel(catalogue, rig, null, template.Parts);
        model.AdmitResources();
        Require(rig.Bogies.Count() == 2, "The receiver did not mount both exact authored trucks.");
        var rest = rig.Bogies.Select(truck => model.PartPose(truck.Parts.Single())!.Value.ExtractTranslation()).ToArray();
        const float speed = 1.25f, elapsed = .375f;
        model.PublishControls(0, 0, speed);
        model.Advance(elapsed, elapsed);
        var trucks = new List<object>();
        foreach (var (expected, truck) in row["trucks"]!.AsArray().Zip(rig.Bogies))
        {
            var clip = model.Bogies[truck.Ordinal].Resource!;
            float phase = model.Bogies[truck.Ordinal].Animation!.Phase;
            var part = template.Parts[truck.Parts.Single()];
            var shift = expected!["translation"]!.AsArray().Select(value => value!.GetValue<float>()).ToArray();
            var mount = new OpenTK.Mathematics.Vector3(shift[0], shift[2], -shift[1]);
            float distance = expected["distance"]!.GetValue<float>();
            float unsignedPhase = speed * elapsed / distance;
            float expectedPhase = truck.Ordinal == 1 ? 1 - unsignedPhase : unsignedPhase;
            float component = expected["displacement"]!.GetValue<float>();
            float sample = expectedPhase * (clip.FrameCount - 1);
            float[] displacements = [0, component, -component / 2, 0];
            int frame = (int)sample;
            float expectedY = mount.Y + displacements[frame] + (sample - frame) * (displacements[frame + 1] - displacements[frame]);
            float y = model.PartPose(truck.Parts.Single())!.Value.ExtractTranslation().Y;
            Require(truck.SourceAsset == ProbeText(expected, "kuid") && truck.AnimationDistance == distance &&
                rest[truck.Ordinal] == mount && part.BoneBinding!.Parent == ProbeText(expected, "parent") &&
                part.YawDeg == (truck.Ordinal == 1 ? 180f : 0f) && clip.Sha256 == ProbeText(expected, "kinSha256") &&
                clip.FrameCount == expected["frames"]!.GetValue<int>() && clip.FramesPerSecond == expected["fps"]!.GetValue<int>() &&
                Math.Abs(phase - expectedPhase) < .0001f && Math.Abs(y - expectedY) < .0001f,
                "The authored truck KUID, mount, KIN identity or signed phase and pose differs.");
            trucks.Add(new { truck.SourceAsset, part.YawDeg, clip.Sha256, distance, phase, expectedPhase, y, expectedY });
        }
        return new { key, explicitReverse, speed, elapsed, trucks };
    }

    private static object VerifyElectricVehicle(string stock, string state, JsonNode row)
    {
        string key = ProbeText(row, "kuid");
        string root = ExactVehicle(stock, state, key, 1);
        string host = ProbeText(row, "host");
        Require(BakedSnapshot(root).SequenceEqual(BakedSnapshot(host)),
            "The Android prepared locomotive differs from the exact host package.");
        var list = LoadReceiverVehicle(stock, root);
        var receiver = list.Cast<object>().Single();
        var template = (TrainzLab.Engine.QuickDriveVehicleTemplate)ReceiverValue(receiver, "Template")!;
        var rig = (TrainzLab.Assets.VehicleAnimationCatalogue.Vehicle)ReceiverValue(receiver, "Animation")!;
        Require(template.Spec.Powered && template.Spec.Engine is not null && rig.Bogies.Count() == 2,
            "The prepared locomotive lost its original power and bogey owners.");
        var electric = ReceiverValue(receiver, "ElectricAudio")!;
        var bank = (IReadOnlyDictionary<string, byte[]>)ReceiverValue(electric, "Samples")!;
        Require(bank.Count == row["engineSamples"]!.GetValue<int>(), "Electric engine/horn sample count differs.");

        bool authored = row["authored"]!.GetValue<bool>();
        var horn = ReceiverValue(receiver, "HornAudio");
        var numbers = ReceiverValue(receiver, "AlphaNumbers98");
        var cab = ReceiverValue(receiver, "ClassicElectricCab98");
        Require((horn is not null) == authored && (cab is not null) == authored,
            "Original and retained legacy electric branches differ.");
        if (!authored)
        {
            string? prefix = row["legacyFonts"]?.GetValue<string>();
            if (prefix is null) return new { key, samples = bank.Count, authored };
            Require(numbers is not null, "The original pre-2.5 number bank was lost.");
            var legacyFonts = (TrainzLab.Assets.TextureImage?[][])ReceiverValue(numbers!, "Fonts")!;
            Require(legacyFonts.Length == 2 && legacyFonts.All(font => font.Length == 10),
                "The original pre-2.5 number font extents differ.");
            for (int i = 0; i < legacyFonts.Length; i++)
                for (int digit = 0; digit < legacyFonts[i].Length; digit++)
                    Require(legacyFonts[i][digit]?.Path == FormattableString.Invariant($"{prefix}/alphanumber_{digit}{(char)('a' + i)}.tga"),
                        "The original pre-2.5 glyph was lost or replaced.");
            var legacySurfaces = (System.Collections.IEnumerable)ReceiverValue(numbers!, "Surfaces")!;
            var names = legacySurfaces.Cast<object>().Select(pair => ReceiverValue(pair, "Value")!)
                .Select(surface => $"{ReceiverValue(surface, "Position")}:{ReceiverValue(surface, "Font")}").Order().ToArray();
            Require(names.SequenceEqual(new[] { "4:0", "4:1", "5:0", "5:1", "6:0", "6:1" }),
                "The original pre-2.5 number surface selection differs.");
            return new { key, samples = bank.Count, authored, glyphs = legacyFonts.Sum(font => font.Length), slots = names };
        }
        Require(numbers is not null, "The original Class 87 number bank was lost.");

        Require((string)ReceiverValue(horn!, "SourceKey")! == ProbeText(row, "hornKuid") &&
            (bool)ReceiverValue(horn!, "TwoPart")!, "Original two-part horn identity differs.");
        var hornSamples = (IReadOnlyDictionary<string, byte[]>)ReceiverValue(horn!, "Samples")!;
        foreach (var sample in row["hornSamples"]!.AsObject())
            Require(Convert.ToHexString(SHA256.HashData(hornSamples[sample.Key])).ToLowerInvariant() ==
                sample.Value!.GetValue<string>(), "An authored horn phase changed.");

        var surfaces = (System.Collections.IEnumerable)ReceiverValue(numbers!, "Surfaces")!;
        var textureFor = numbers!.GetType().GetMethod("TextureFor", ReceiverMember)!;
        var expectedDigits = row["digits"]!.AsObject();
        var digits = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in surfaces)
        {
            var surface = ReceiverValue(pair, "Value")!;
            string slot = $"{ReceiverValue(surface, "Position")}:{ReceiverValue(surface, "Font")}";
            var actual = (TrainzLab.Assets.TextureImage)textureFor.Invoke(numbers, [surface, ProbeText(row, "number")])!;
            var blank = (TrainzLab.Assets.TextureImage)textureFor.Invoke(numbers, [surface, ""])!;
            string digest = Convert.ToHexString(SHA256.HashData(actual.Rgba)).ToLowerInvariant();
            Require(digest == expectedDigits[slot]!.GetValue<string>() && blank.HasAlpha &&
                Enumerable.Range(0, blank.Width * blank.Height).All(i => blank.Rgba[i * 4 + 3] == 0),
                "The authored running number chose a different glyph or missing-glyph fallback.");
            digits.Add(slot, digest);
        }
        Require(digits.Count == expectedDigits.Count, "The exact prepared vehicle lost a number surface.");

        var cabSource = (TrainzLab.Assets.CabControlSources.Interior)cab!.GetType().GetField("Item1")!.GetValue(cab)!;
        var interior = (TrainzLab.Assets.CabCatalogue)ReceiverValue(receiver, "Interior")!;
        Require(cabSource.Controls.Count == row["cabControls"]!.GetValue<int>() &&
            interior.Parts.Count == row["cabParts"]!.GetValue<int>() &&
            interior.CameraEntry == ProbeText(row, "camera") &&
            interior.Parts.Any(part => part.ControlName == "window" && part.Opacity == .2f),
            "The original cab controls, selected camera, exact indexed geometry or window opacity differ.");
        int attachmentCount = 0;
        if (row["cabAttachments"] is JsonObject authoredAttachments)
            foreach (var (control, authoredFrame) in authoredAttachments)
            {
                var attached = interior.Parts.Where(part => part.ControlName == control).ToArray();
                Require(attached.Length != 0, "Missing original RC4 cab attachment: " + control);
                foreach (var part in attached)
                {
                    var m = part.Local;
                    float[] actual = [m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33, m.M41, m.M42, m.M43];
                    Require(actual.SequenceEqual(authoredFrame!.AsArray().Select(value => value!.GetValue<float>())),
                        "Original RC4 cab position or orientation differs: " + control);
                }
                attachmentCount++;
            }
        var cabAudio = ReceiverValue(receiver, "ClassicElectricCabAudio98")
            ?? throw new InvalidDataException("The original cab sound table was lost.");
        var cabSounds = (TrainzLab.Assets.CabSoundSources.Interior)ReceiverValue(cabAudio, "Source")!;
        var waves = (IReadOnlyDictionary<string, byte[]>)ReceiverValue(cabAudio, "Waves")!;
        var expectedRows = row["cabinRows"]!.AsArray();
        var expectedWaves = row["cabinWaves"]!.AsObject();
        Require((string)ReceiverValue(cabAudio, "Digest")! == ProbeText(row, "cabinTable") &&
            cabSounds.ConfigSha256 == cabSource.ConfigSha256 && cabSounds.Rows.Count == expectedRows.Count &&
            waves.Count == expectedWaves.Count, "The authored RC4 sound ownership or file order differs.");
        for (int index = 0; index < cabSounds.Rows.Count; index++)
        {
            var sound = cabSounds.Rows[index];
            var expected = expectedRows[index]!.AsArray();
            string member = expected[2]!.GetValue<string>();
            Require(sound.Control == expected[0]!.GetValue<string>() && sound.Event == expected[1]!.GetValue<string>() &&
                sound.Sample.EndsWith(":" + member, StringComparison.Ordinal) &&
                Convert.ToHexString(SHA256.HashData(waves[sound.Sample])).ToLowerInvariant() ==
                    expectedWaves[member]!.GetValue<string>(), "An authored cab event or its original PCM differs.");
        }
        Require(cabSounds.Match("throttle_lever", "change-notch")?.Sample.EndsWith(":lever_5.wav", StringComparison.Ordinal) == true &&
            cabSounds.Match("switch_1", "switch")?.Sample.EndsWith(":switch_6.wav", StringComparison.Ordinal) == true,
            "The original exact and wildcard cab event selection differs.");
        var rigidParts = rig.Bogies.Select(truck => truck.Parts.Select(index => template.Parts[index]).ToArray()).ToArray();
        Require(rigidParts.All(parts => parts.Count(part => part.BoneBinding is not null) ==
            row["animatedPartsPerTruck"]!.GetValue<int>()) && rigidParts[0].All(part => part.YawDeg == 0) &&
            rigidParts[1].All(part => part.YawDeg == 180), "The original rigid truck ownership or reversal differs.");
        return new { key, samples = bank.Count, authored, hornSamples = hornSamples.Count, digits,
            cabControls = cabSource.Controls.Count, cabParts = interior.Parts.Count, interior.CameraEntry,
            cabSoundRows = cabSounds.Rows.Count, cabWaves = waves.Count, cabAttachments = attachmentCount };
    }
}
