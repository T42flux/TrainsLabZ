using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class NorthbayWaterFilling98
{
    internal const string DirectoryName = "northbay-water-filling";
    internal const string Water = "-3:10004";
    internal const string Profile = "NorthbayGarrattWater98";
    private const string ReceiptSha = "83016db15a9b29c89aed74400f2a3770dc4844b6af63f7523ed3211a6fc9a1da";

    internal static bool CanFill(TrainVehicle vehicle) =>
        vehicle.Spec.Traincar == PreparedGarrattSteam98.Traincar && vehicle.Spec.PreparedSteam98 is not null;

    internal static JsonDocument? Open(string mapDirectory)
    {
        string directory = Path.Combine(mapDirectory, DirectoryName);
        if (!Directory.Exists(directory)) return null;
        return JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(directory, "receipt.json"),
            32 * 1024, ReceiptSha));
    }

    internal static NativeIndustrySource83.Attachment SoundAttachment(JsonElement bank)
    {
        var entry = bank.GetProperty("soundAttachment");
        return new(entry.GetProperty("name").GetString()!,
            entry.GetProperty("position").EnumerateArray().Select(x => x.GetSingle()).ToArray(),
            entry.GetProperty("orientation").EnumerateArray().Select(x => x.GetSingle()).ToArray());
    }

    internal static string? ValidateReport(NativeIndustrySource83.Industry owner, TrainVehicle vehicle,
        bool loading, string queue, IndustrySide922 side) =>
        owner.NorthbayWaterFilling98 && CanFill(vehicle) && loading && queue == "water_out" &&
        side == IndustrySide922.Default ? Profile : null;
}

public sealed partial class AudioEngine
{
    internal void BindNorthbayTankAudio98(string mapDirectory, JsonElement members)
    {
        foreach (string file in new[] { "5_08.wav", "drwropen.wav" })
        {
            string voice = "northbay-watertank/" + file;
            if (_files.ContainsKey(voice)) continue;
            byte[] bytes = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory,
                NorthbayWaterFilling98.DirectoryName, file), 512 * 1024, members.GetProperty(file).GetString());
            _preparedWaves98.Add(voice, bytes);
            _files.Add(voice, file);
            _gains.Add(voice, 1);
            _logical.Add(voice, voice);
        }
    }
}

public sealed partial class TrainzLabWindow
{
    private JsonDocument? northbayTankSoundSource98;

    private int ApplyNorthbayTankSound98(NativeIndustrySource83.Industry owner, string message)
    {
        if (_scene is null || _audio is null) return 0;
        bool stop = message.StartsWith('/');
        string trigger = stop ? message[1..] : message;
        var declarations = owner.Config.GetProperty("soundscript");
        foreach (var entry in declarations.EnumerateObject())
        {
            var source = entry.Value;
            if (source.GetProperty("trigger").GetString() != trigger) continue;
            string tag = $"industry922:{owner.RecordOffset}:{entry.Name}";
            if (stop) { _audio.Stop(tag); return 0; }
            string map = Path.Combine(_scene.Assets.AssetsDir, "maps", NorthbayFreeDrive98.MapId);
            northbayTankSoundSource98 ??= NorthbayWaterFilling98.Open(map)
                ?? throw new InvalidDataException("Active Northbay water tank has no original soundscript source.");
            _audio.BindNorthbayTankAudio98(map, northbayTankSoundSource98.RootElement.GetProperty("members"));
            var attachment = owner.Attachments[source.GetProperty("attachment").GetString()!].Position;
            var p = owner.Position;
            var origin = new Vector3(p.X,p.Z,-p.Y);
            float yaw = (float)owner.Rotation;
            var local = new Vector3(attachment[0],attachment[2],-attachment[1]);
            var position = origin + Vector3.TransformVector(local, Matrix4.CreateRotationY(yaw));
            var distance = source.GetProperty("distance");
            var repeat = source.GetProperty("repeat-delay");
            string id = "northbay-watertank/" + source.GetProperty("sound").GetProperty("0").GetString();
            return _audio.Play(id, position, 1, repeat[1].GetSingle() <= 0, tag,
                AudioEngine.VoiceClass.Driving, distance[0].GetSingle(), distance[1].GetSingle(), true, 1) ? 1 : 0;
        }
        return 0;
    }
}
