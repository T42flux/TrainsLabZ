using System.Text;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static partial class ClassicRawRouteNative98
{
    internal static IReadOnlyDictionary<string, byte[]> ProjectEditorBanks(
        string stock, NativePair pair, CancellationToken cancellation)
    {
        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var route = new Dictionary<string, byte[]>(pair.Route.Files, StringComparer.Ordinal);
        if (!route.ContainsKey("mapfile.trc")) route.Add("mapfile.trc", VersionedEmpty(0, 9, 1)[4..]);
        if (!route.ContainsKey("mapfile.lyr")) route.Add("mapfile.lyr", Layer(stock, session: false, []));
        var layers = new SurveyorNativeLayers(route["mapfile.lyr"], 1).Layers;
        foreach (var profile in pair.Profiles)
        {
            cancellation.ThrowIfCancellationRequested();
            string bundle = "surveyor/bundles/" + profile.Session + "/";
            foreach (var (name, bytes) in route) result.Add(bundle + "route/" + name, bytes);
            var banks = new Dictionary<string, byte[]>(profile.Source.Files, StringComparer.Ordinal);
            if (!banks.ContainsKey("profile.lyr")) banks.Add("profile.lyr", Layer(stock, session: true, layers));
            if (!banks.ContainsKey("profile.obs")) banks.Add("profile.obs", profile.Objects.Encode());
            if (!banks.ContainsKey("profile.trk")) banks.Add("profile.trk", profile.Track.Encode());
            _ = new SurveyorNativeLayers(banks["profile.lyr"], 2);
            foreach (var (name, bytes) in banks) result.Add(bundle + "session/" + name, bytes);
        }
        return result;
    }

    private static byte[] Layer(string stock, bool session, IReadOnlyList<SurveyorNativeLayer> route)
    {
        string scope = session ? "session" : "route";
        string token = "$grps_layers_default_" + scope;
        string path = Path.Combine(stock, "backend", "script-global-strings-v1.json");
        UserSessionRegistry93.NoLinks(path);
        using var file = File.OpenRead(path);
        if (file.Length is < 1 or > 32 * 1024 * 1024)
            throw new InvalidDataException("The Classic default layer strings exceed their original source bounds.");
        using var config = JsonDocument.Parse(file);
        var tables = config.RootElement.GetProperty("tables");
        string? title = tables.GetProperty("InterfaceText.txt").GetProperty(token).GetString();
        if (string.IsNullOrEmpty(title) || title.Contains('\0') ||
            title != tables.GetProperty("InterfaceTextHandheld.txt").GetProperty(token).GetString())
            throw new InvalidDataException("Desktop and handheld default " + scope + " layer names differ.");
        byte[] name = Encoding.UTF8.GetBytes(title + "\0");
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write(2u);
        if (session)
        {
            writer.Write((byte)route.Count);
            foreach (var row in route.OrderBy(layer => layer.Slot))
            {
                writer.Write(row.Slot);
                writer.Write((byte)(row.Flags & 4));
            }
        }
        writer.Write((byte)1);
        writer.Write(session ? (byte)128 : (byte)0);
        writer.Write(name.Length);
        writer.Write(name);
        writer.Write((byte)1);
        return output.ToArray();
    }
}
