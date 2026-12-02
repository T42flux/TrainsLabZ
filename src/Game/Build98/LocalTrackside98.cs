#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static InstalledSignals98.Entry ReadLocalTrackside98(JsonElement row, SurveyorNativeKuid key,
        string name, int meshStart, int meshCount, LocalTrackSignal98? signal)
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
            // ANG1 reads visual eligibility independently of the rail-end blocking threshold.
            if (declaredVisibility.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                signal is not null && bufferSpeed is null)
                throw new InvalidDataException("A local Track Object visibility flag requires a Boolean and a passive object or rail buffer.");
            surveyorOnly = declaredVisibility.GetBoolean();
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

        // The original factory at 0x1b32b4 emits this frame for ordinary
        // MOTrackside2 and default MOSignal actors, using their distinct tags.
        // The shared placement writer fills the ID, pose, layer, and rail coordinate.
        const int headerBytes = 20, actor = 29, suffix = 64, coordinate = 69;
        byte[] frame = new byte[87];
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
        NativeBytes.U32(frame, coordinate + 12, 1);
        var template = new SurveyorTracksideTemplate97(key, tag, name, false,
            frame, new(actor, 1, suffix, -1, coordinate))
        {
            InstalledOffset98 = offset, InstalledMeshes98 = Enumerable.Range(meshStart, meshCount).ToArray()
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
            BufferSpeed98 = bufferSpeed, SurveyorOnly98 = surveyorOnly
        };
    }
}
#endif
