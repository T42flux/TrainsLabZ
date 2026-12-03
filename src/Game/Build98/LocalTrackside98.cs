#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static ClassicSourceGroundTextures98.RawScenery.Owner ReadLocalTracksideSource98(string root,
        SurveyorNativeKuid key, out string original)
    {
        original = PortablePath98(root, PortableOriginalFolder98(key));
        string configPath = Path.Combine(original, "config.chump");
        if (!File.Exists(configPath)) configPath = Path.Combine(original, "config.txt");
        byte[] config = PreparedLocalVehicleStore98.Read(configPath, 1024 * 1024);
        return ClassicSourceGroundTextures98.RawScenery.ReadOwner(Path.GetFileName(configPath), config, key);
    }

    private static ClassicSourceGroundTextures98.RawTrackside.BoundJunctionAttachment? RequireLocalJunctionSource98(
        JsonElement asset, JsonElement row, string root,
        SurveyorNativeKuid key, string name, bool packagePreview)
    {
        var owner = ReadLocalTracksideSource98(root, key, out string original);
        int width = row.GetProperty("junctionPartsPerMode").GetInt32();
        if (owner.SourceKind != "mojunction" || owner.Trackside is not { } trackside ||
            owner.Name != name || width is < 1 or > 256 ||
            BitConverter.SingleToInt32Bits(trackside.Offset) != BitConverter.SingleToInt32Bits(row.GetProperty("offset").GetSingle()))
            throw new InvalidDataException("The local junction descriptor differs from its original owner.");
        var files = row.GetProperty("meshFiles").EnumerateArray().Select(file => file.GetString()).ToArray();
        var declaredAttachment = trackside.SurveyorJunctionAttachment98;
        if (files.Length != width * (declaredAttachment is null ? 2 : 1) || !files.Take(width).All(file =>
                string.Equals(file, owner.MeshReferences[0], StringComparison.OrdinalIgnoreCase)) ||
            !files.Skip(width).All(file => string.Equals(file, owner.MeshReferences[1], StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("The local junction mode parts differ from their original file references.");
        ClassicSourceGroundTextures98.RawTrackside.BoundJunctionAttachment? attachment = null;
        if (declaredAttachment is not null)
        {
            var points = new List<ClassicStaticIm98.Attachment>();
            byte[] sourceMesh = PreparedLocalVehicleStore98.Read(PortablePath98(original, declaredAttachment.Mesh),
                ClassicStaticIm98.MaximumMemberBytes);
            _ = ClassicStaticIm98.ReadBounded(sourceMesh, declaredAttachment.Mesh, ClassicStaticIm98.MaximumMemberBytes,
                default, points);
            attachment = ClassicSourceGroundTextures98.RawTrackside.BindJunctionAttachment(declaredAttachment, points);
        }
        bool ambientOnly = row.TryGetProperty("ambientOnly", out var light) && light.GetBoolean();
        if (row.TryGetProperty("unlit", out _) || trackside.AmbientOnly98 != ambientOnly)
            throw new InvalidDataException("The local junction lighting differs from its authored light value.");
        var sound = ReadLocalScenerySound98(asset, root, key, "mojunction");
        if (owner.Sound98 is null && sound is null) return attachment;
        if (owner.Sound98 is null || sound is null ||
            sound.Definition.GetProperty("missingSamples").GetArrayLength() != 0)
            throw new InvalidDataException("The local junction SoundScript differs from its original owner.");
        var toggle = owner.Sound98.Groups.Single();
        var groups = sound.Definition.GetProperty("groups");
        var prepared = groups.GetProperty(toggle.Name);
        if (groups.EnumerateObject().Count() != 1 ||
            !prepared.GetProperty("samples").EnumerateArray().Select(sample => sample.GetString()).SequenceEqual(toggle.Samples) ||
            !JsonNode.DeepEquals(JsonNode.Parse(prepared.GetProperty("parameters").GetRawText()), toggle.Parameters))
            throw new InvalidDataException("The local junction toggle policy differs from its authored SoundScript.");
        if (packagePreview)
        {
            string sample = toggle.Samples.Single();
            var sources = sound.Samples.Where(item => item.Sample == sample).ToArray();
            if (sources.Length != 1 || !sources[0].Path.Equals(Path.GetFullPath(PortablePath98(original, sample)),
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The local junction toggle recording differs from its original member.");
            _ = PreparedLocalVehicleStore98.Read(sources[0].Path, 16 * 1024 * 1024, sources[0].Sha256);
        }
        return attachment;
    }

    private static InstalledSignals98.Entry ReadLocalTrackside98(JsonElement row, SurveyorNativeKuid key,
        string root, string name, int meshStart, int meshCount, LocalTrackSignal98? signal,
        ClassicSourceGroundTextures98.RawTrackside.BoundJunctionAttachment? junctionAttachment)
    {
        float offset = row.GetProperty("offset").GetSingle();
        if (!float.IsFinite(offset) || string.IsNullOrWhiteSpace(name) || SurveyorTrackside97.IsMark(key))
            throw new InvalidDataException("Invalid passive Track Object identity or lateral offset.");
        float? bufferSpeed = null;
        if (row.TryGetProperty("bufferSpeedMps", out var authoredBuffer))
        {
            float threshold = authoredBuffer.GetSingle();
            if (!float.IsFinite(threshold) || threshold <= 0 || signal is null || row.TryGetProperty("speedMps", out _))
                throw new InvalidDataException("A local rail buffer needs its own positive authored threshold and default Signal.");
            bufferSpeed = threshold;
        }
        bool surveyorOnly = false;
        if (row.TryGetProperty("surveyorOnly", out var declaredVisibility))
        {
            // ANG1 MapObject visibility controls the drawable, independently of signal traversal.
            if (declaredVisibility.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidDataException("A local Track Object visibility flag requires a Boolean.");
            surveyorOnly = declaredVisibility.GetBoolean();
        }
        bool followGradient = false;
        if (row.TryGetProperty("followGradient", out var gradient))
        {
            if (gradient.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidDataException("A local Track Object follow-gradient flag requires a Boolean.");
            followGradient = gradient.GetBoolean();
        }
        var declaredFiles = row.GetProperty("meshFiles");
        if (declaredFiles.GetArrayLength() != meshCount)
            throw new InvalidDataException("Passive Track Object mesh names differ from its drawable parts.");
        string[] files = new string[meshCount];
        int index = 0;
        foreach (var part in declaredFiles.EnumerateArray())
        {
            string file = part.GetString() ?? "";
            if (!PortableMemberPath98(file) ||
                !(file.EndsWith(".im", StringComparison.Ordinal) || file.EndsWith(".pm", StringComparison.Ordinal)))
                throw new InvalidDataException("Invalid passive Track Object source mesh name.");
            if (signal is not null && bufferSpeed is null && Path.GetFileName(file).StartsWith("rail_end", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("A local rail-end signal requires its own buffer runtime support.");
            files[index++] = file;
        }

        var night = LocalNightParts98(row, meshCount);
        if (row.TryGetProperty("nightMode", out var lampMode) || night is not null)
        {
            if (lampMode.ValueKind != JsonValueKind.String || lampMode.GetString() != "lamp" || night is null ||
                signal is not null || row.TryGetProperty("speedMps", out _) || junctionAttachment is not null ||
                row.TryGetProperty("junctionPartsPerMode", out _) || row.TryGetProperty("nameEffect", out _) ||
                ReadLocalTracksideSource98(root, key, out _) is not { Night98: { Mode: "lamp", References.Count: 1 } } source ||
                source.MeshReferences.Count != 1 ||
                files.Where((_, index) => !night.Contains(index)).Any(file =>
                    !file.Equals(source.MeshReferences[0], StringComparison.OrdinalIgnoreCase)) ||
                files.Where((_, index) => night.Contains(index)).Any(file =>
                    !file.Equals(source.Night98.References[0], StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Classic linked Track Object lamp parts differ from their authored day and night mounts.");
        }

        bool autoName = row.TryGetProperty("autoname", out var autoNameValue);
        bool hasName = row.TryGetProperty("nameEffect", out var nameEffect);
        if ((autoName || hasName) && (signal is not null || row.TryGetProperty("speedMps", out _) ||
            row.TryGetProperty("junctionPartsPerMode", out _) ||
            autoName && autoNameValue.ValueKind != JsonValueKind.True))
            throw new InvalidDataException("A local passive name needs an ordinary Track Object and a Boolean automatic naming flag.");
        var worldName = hasName ? TracksideWorldName98.ReadPassive(nameEffect) : null;

        bool signalTrigger = row.TryGetProperty("signalTrigger", out var trigger);
        if (signalTrigger)
        {
            if (trigger.ValueKind != JsonValueKind.True || signal is null || signal.LegacyFlares98 is not null ||
                bufferSpeed is not null ||
                ReadLocalTracksideSource98(root, key, out _).Trackside is not { SignalTrigger98: true })
                throw new InvalidDataException("The local Signal trigger differs from its original indexed signal owner.");
        }

        if (row.TryGetProperty("junctionPartsPerMode", out var modeSize))
        {
            int width = modeSize.GetInt32();
            if (width is < 1 or > 256 || meshCount != width * (junctionAttachment is null ? 2 : 1) || signal is not null ||
                row.TryGetProperty("speedMps", out _) || row.TryGetProperty("surveyorOnly", out _) ||
                row.TryGetProperty("bufferSpeedMps", out _) || row.TryGetProperty("followGradient", out _))
                throw new InvalidDataException("A local junction requires two equally sized rigid modes and no signal, speed or visibility fields.");
            int[] first = Enumerable.Range(meshStart, width).ToArray();
            int[] second = junctionAttachment is null ? Enumerable.Range(meshStart + width, width).ToArray() : first;
            int[][] modes = [first, second];
            byte[] junctionFrame = SurveyorManualJunctionWire98.Create(key, 0, default, 0, 0, 0, true);
            return new(new(key, SurveyorManualJunctionWire98.Tag, name, false, junctionFrame, new(29, 1, 64, -1, 69))
            {
                InstalledOffset98 = offset,
                InstalledMeshes98 = modes[1],
                SurveyorJunctionAttachment98 = junctionAttachment
            }, new JsonObject
            {
                ["kuid"] = SurveyorTrackside97.Wire(key), ["tag"] = "bOnj", ["assetName"] = name,
                ["positionSource"] = "saved-track-coordinate-and-asset-offset"
            }, [])
            {
                MeshFiles98 = files,
                JunctionModeParts98 = modes
            };
        }

        // The original factory and OBS writer supply an optional primary window
        // between the version-2 suffix and the rail coordinate.
        const int headerBytes = 20, actor = 29, suffix = 64, windowFlag = suffix + 4;
        int window = signalTrigger ? windowFlag + 1 : -1;
        int coordinate = windowFlag + 1 + (signalTrigger ? 8 : 0);
        byte[] frame = new byte[coordinate + 18];
        uint tag = signal is null ? SurveyorTrackside97.Trackside2 : SurveyorTrackside97.Signal;
        NativeBytes.U32(frame, 4, tag);
        NativeBytes.U32(frame, 8, key.Content);
        NativeBytes.U32(frame, 12, key.PackedUser);
        NativeBytes.U32(frame, 16, (uint)(frame.Length - headerBytes));
        NativeBytes.U32(frame, 20, 4);
        NativeBytes.U32(frame, 24, 0xff000000);
        frame[actor] = 1;
        NativeBytes.U32(frame, actor + 30, 1);
        NativeBytes.U32(frame, suffix, 2);
        if (signalTrigger)
        {
            frame[windowFlag] = 1;
            // ANG1 0x4b9e1c initializes an empty inner window and a 20 m outer window.
            NativeBytes.U32(frame, window + 4, BitConverter.SingleToUInt32Bits(20f));
        }
        NativeBytes.U32(frame, coordinate + 12, 1);
        var template = new SurveyorTracksideTemplate97(key, tag, name, false,
            frame, new(actor, 1, suffix, window, coordinate))
        {
            InstalledOffset98 = offset, InstalledMeshes98 = Enumerable.Range(meshStart, meshCount).ToArray(),
            FollowGradient98 = followGradient, AutoName98 = autoName, PassiveName98 = worldName,
            InstalledNightMeshes98 = night?.Select(part => meshStart + part).ToHashSet()
        };
        var attachment = new JsonObject
        {
            ["kuid"] = SurveyorTrackside97.Wire(key), ["tag"] = signal is null ? "2Ost" : "bOgs",
            ["assetName"] = name,
            ["positionSource"] = "saved-track-coordinate-and-asset-offset"
        };
        JsonObject? speedboard = null;
        if (row.TryGetProperty("speedMps", out var declaredSpeed))
        {
            if (signal is not null) throw new InvalidDataException("A local signal cannot also be a speedboard.");
            float speed = declaredSpeed.GetSingle();
            if (!float.IsFinite(speed) || speed <= 0)
                throw new InvalidDataException("Speedboard needs a positive finite limit in metres per second.");
            speedboard = new JsonObject
            {
                ["kind"] = "speedboard",
                ["asset"] = new JsonObject { ["kuid"] = SurveyorTrackside97.Wire(key), ["username"] = name },
                ["speedLimitKmh"] = 3.6d * speed,
                ["speedMps"] = speed
            };
        }
        JsonObject[] scripts = signal is null ? [] : [
            new JsonObject
            {
                ["kind"] = "signal", ["class"] = "Signal", ["fresh_mosignal98"] = true,
                ["asset"] = new JsonObject
                {
                    ["kuid"] = SurveyorTrackside97.Wire(key), ["asset_kind"] = "mosignal", ["username"] = name
                },
                ["script"] = new JsonObject
                {
                    ["library"] = "signal.gsl", ["libId"] = "50538d7025ecad98",
                    ["compiledSha256"] = "240361e544666d222e7696e5157d0ce457c8349e5ae2115b14e827896090d166"
                }
            }
        ];
        return new(template, attachment, scripts)
        {
            MeshFiles98 = files, Speedboard98 = speedboard, LocalSignal98 = signal,
            BufferSpeed98 = bufferSpeed, SurveyorOnly98 = surveyorOnly, SignalTrigger98 = signalTrigger
        };
    }
}
#endif
