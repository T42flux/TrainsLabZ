#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenTK.Mathematics;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>build96: Surveyor data the original keeps outside the GND/OBS/TRK cohort that the port's strict native
/// save validates: rulers, placed cameras (with type), object/spline names, track-stretch names and the editor's
/// texture-scale choices. Saved as <c>surveyor96.json</c> next to the saved bundle and reloaded with it; Driver
/// reads the cameras from the same file.</summary>
public sealed class SurveyorExtras96
{
    public sealed class Ruler { public float[] A { get; set; } = new float[3]; public float[] B { get; set; } = new float[3]; }
    public sealed class CameraPoint
    {
        public float[] Position { get; set; } = new float[3];
        public float Yaw { get; set; }
        public float Pitch { get; set; }
        public int Type { get; set; }
        public string Name { get; set; } = "";
        internal uint? NativeId { get; init; }
        internal bool NativeSession { get; init; }
        internal byte NativeLayer { get; init; }
        internal Native.SurveyorNativeCoordinate NativeEye { get; init; }
        internal Native.SurveyorNativeCoordinate NativeTarget { get; init; }
    }
    public List<Ruler> Rulers { get; set; } = new();
    public List<CameraPoint> Cameras { get; set; } = new();
    /// <summary>"r:ID" / "s:ID" (route/session OBS actor) and "t:ID" (track stretch) -> name.</summary>
    public Dictionary<string, string> Names { get; set; } = new(StringComparer.Ordinal);
    public int Version { get; set; } = 1;
    [JsonIgnore] public long Revision { get; private set; }
    public void Touch() => Revision++;

    internal SurveyorExtras96 CopyCameraRulerEdit96()
    {
        var candidate = (SurveyorExtras96)MemberwiseClone();
        candidate.Rulers = new(Rulers);
        candidate.Cameras = new(Cameras);
        candidate.Names = new(Names, StringComparer.Ordinal);
        return candidate;
    }

    public static readonly string[] CameraTypes = { "Static", "Tracking", "Junction" };
    public const string FileName = "surveyor96.json";

    public static SurveyorExtras96 Load(string? directory)
    {
        try
        {
            if (directory is null) return new();
            string path = Path.Combine(directory, FileName);
            if (!File.Exists(path)) return new();
            return JsonSerializer.Deserialize<SurveyorExtras96>(File.ReadAllBytes(path)) ?? new();
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }
    public void Save(string directory)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, FileName), temp = path + ".tmp";
        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, true);
    }
    public bool Empty => Rulers.Count == 0 && Cameras.Count == 0 && Names.Count == 0;
    public static Vector3 V(float[] a) => a.Length >= 3 ? new(a[0], a[1], a[2]) : Vector3.Zero;
    public static float[] A(Vector3 v) => new[] { v.X, v.Y, v.Z };

    internal static Vector3 RulerRun96(Vector3 start, Vector3 end) => new(end.X - start.X, 0f, end.Z - start.Z);

    // ANG1 0x483738 compares the raw hit to the opposite ruler end at its
    // stored zero height. Both ends are rendered against the terrain later.
    internal static bool CanMoveRulerEnd96(Vector3 opposite, Vector3 hit) =>
        RulerRun96(opposite, hit).LengthSquared + hit.Y * hit.Y > 1f;
}

/// <summary>A displacement map: heights relative to the plane through the corners of the area it was taken from,
/// on a regular grid (10 m cells). Saved by "Save displacement" in the user's state folder.</summary>
public sealed class SurveyorDisplacement96
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public float[] Values { get; set; } = Array.Empty<float>();
    internal OriginalSurveyorDisplacement98? Original98 { get; init; }

    public float Sample(float u, float v)
    {
        if (Width < 1 || Height < 1 || Values.Length < Width * Height) return 0;
        float x = Math.Clamp(u, 0, 1) * (Width - 1), y = Math.Clamp(v, 0, 1) * (Height - 1);
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y), x1 = Math.Min(Width - 1, x0 + 1), y1 = Math.Min(Height - 1, y0 + 1);
        float fx = x - x0, fy = y - y0;
        float a = Values[y0 * Width + x0], b = Values[y0 * Width + x1], c = Values[y1 * Width + x0], d = Values[y1 * Width + x1];
        return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy;
    }

    public static string Folder(string stateRoot) => Path.Combine(stateRoot, "displacements96");
    public static List<SurveyorDisplacement96> LoadAll(string stateRoot) => LoadAll(stateRoot, null);

    private static string SavedName06(string name) =>
        "map-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(name))) + ".json";

    internal static List<SurveyorDisplacement96> LoadAll(string stateRoot, string? installedAssets)
    {
        var saved = new Dictionary<string, SurveyorDisplacement96>(StringComparer.Ordinal);
        try
        {
            string folder = Folder(stateRoot);
            if (Directory.Exists(folder))
                foreach (var file in Directory.GetFiles(folder, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    try
                    {
                        if (JsonSerializer.Deserialize<SurveyorDisplacement96>(File.ReadAllBytes(file)) is not { Name: { }, Values: { } } map ||
                            map.Width < 1 || map.Height < 1 || map.Values.LongLength != (long)map.Width * map.Height ||
                            map.Values.Any(value => !float.IsFinite(value))) continue;
                        if (!saved.TryAdd(map.Name, map) &&
                            string.Equals(Path.GetFileName(file), SavedName06(map.Name), StringComparison.Ordinal))
                            saved[map.Name] = map;
                    }
                    catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException) { }
                }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        var result = saved.Values.ToList();
        if (installedAssets is not null)
        {
            try { result.AddRange(OriginalSurveyorDisplacement98.Load(installedAssets)); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { }
        }
        return result;
    }
    public void Save(string stateRoot)
    {
        string folder = Folder(stateRoot); Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, SavedName06(Name));
        string pending = Path.Combine(folder, "." + Guid.NewGuid().ToString("N") + ".pending");
        try
        {
            using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(stream, this);
            File.Move(pending, path, overwrite: true);
        }
        finally
        {
            try { File.Delete(pending); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}

/// <summary>Clipboard of the Tools "Select area": heights (relative to the box's lowest corner), texture of every
/// 10 m vertex, the objects and the track points/stretches inside the box (offsets from the box centre).</summary>
public sealed class SurveyorClipboard96
{
    public float CentreEast, CentreNorth, BaseHeight;
    public readonly List<(int Dx, int Dy, float Height)> Heights = new();
    public readonly List<(int Dx, int Dy, (Native.SurveyorNativeKuid Resource, byte Weight, byte Rotation)[] Layers)> Textures = new();
    public readonly List<(Native.SurveyorNativeKuid Asset, float Dx, float Dy, float Height, uint Yaw, uint[] CarriedSpans, (uint Knot,byte? Side)[]? CarriedKnots)> Objects = new();
    public readonly List<(uint Id, float Dx, float Dy, float Height)> TrackPoints = new();
    public readonly List<(uint Id, uint Start, uint End, Native.SurveyorNativeKuid Resource, byte StartSide, byte EndSide, bool Straight)> TrackStretches = new();
    internal readonly HashSet<uint> ElevatedTrack98 = new();
    internal Dictionary<uint,(uint Knot,byte Side)>? MatchFactorySockets04(uint[] carriedSpans,
        (uint Knot,byte? Side)[] oldKnots,(uint Knot,byte? Side)[] newKnots,
        Func<uint,Native.SurveyorNativeKuid,byte,bool> canAttach)
    {
        if(oldKnots.Length!=newKnots.Length)return null;
        var match=oldKnots.Zip(newKnots).ToDictionary(row=>row.First.Knot);
        var carried=carriedSpans.ToHashSet();
        var used=new Dictionary<uint,(uint Knot,byte Side)>();
        foreach(var stretch in TrackStretches)
        {
            if(carried.Contains(stretch.Id))continue;
            if(!Bind(stretch.Start,stretch.Resource,stretch.StartSide)||!Bind(stretch.End,stretch.Resource,stretch.EndSide))
                return null;
        }
        return used;

        bool Bind(uint source,Native.SurveyorNativeKuid resource,byte side)
        {
            if(!match.TryGetValue(source,out var slot))return true;
            if(slot.First.Side is not byte oldCarriedSide||slot.Second.Side is not byte newCarriedSide||
                oldCarriedSide==side)return false;
            // Normal spline Add takes the opposite group at an occupied end.
            // The fresh factory's group can differ from its later installed group.
            byte freeSide=newCarriedSide==0?(byte)1:(byte)0;
            return canAttach(slot.Second.Knot,resource,freeSide)&&used.TryAdd(source,(slot.Second.Knot,freeSide));
        }
    }

    internal bool HasExternalJoin98(uint[] carriedSpans)
    {
        var carried = carriedSpans.ToHashSet();
        var endpoints = new HashSet<uint>();
        foreach (var stretch in TrackStretches)
        {
            if (!carried.Contains(stretch.Id)) continue;
            endpoints.Add(stretch.Start);
            endpoints.Add(stretch.End);
        }
        return TrackStretches.Any(stretch => !carried.Contains(stretch.Id) &&
            (endpoints.Contains(stretch.Start) || endpoints.Contains(stretch.End)));
    }

    public bool Empty => Heights.Count == 0 && Objects.Count == 0 && TrackPoints.Count == 0;
}
#endif
