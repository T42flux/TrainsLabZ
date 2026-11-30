using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1
{
    /// <summary>build97-fix10 (user: "cant place trains, objects, trees" in the Surveyor on mobile): the original Surveyor's
    /// Objects list offers every installed scenery asset. The port only listed the objects already on the open map, so a blank
    /// New Route had an EMPTY list (nothing could be placed) and the built-in routes offered a fraction (British 85).
    /// Every map shares the one mesh catalog (assets/catalog/meshes.bin: the same meshId for the same asset in every map's
    /// scenery_assembly.json), so this embedded list (gen_global97f10.py: the union of the maps' assets whose original config
    /// kind is "scenery", 415 objects) makes every one of them placeable on any map, drawn from its day meshes at the object
    /// origin exactly like SurveyorWideCatalog97's assembly fallback. TRAINZLAB_SV_GLOBAL97F10=0 disables it.</summary>
    internal static class SurveyorGlobalPalette97f10
    {
        internal sealed record Entry(SurveyorNativeKuid Key,string Name,uint YawStep,int[] Meshes);
        private static Entry[]? _entries;
        private static Dictionary<SurveyorNativeKuid,Entry>? _byKey;
        internal static bool Enabled=>Environment.GetEnvironmentVariable("TRAINZLAB_SV_GLOBAL97F10")!="0";
        internal static IReadOnlyList<Entry> Entries=>_entries??=Load();
        internal static bool TryGet(SurveyorNativeKuid key,out Entry entry)
        {
            _byKey??=Entries.GroupBy(e=>e.Key).ToDictionary(g=>g.Key,g=>g.First());
            return _byKey.TryGetValue(key,out entry!);
        }
        private static Entry[] Load()
        {
            try
            {
                using var stream=typeof(SurveyorGlobalPalette97f10).Assembly.GetManifestResourceStream("TrainzLab.SurveyorGlobalPalette97f10.json");
                if(stream is null)return Array.Empty<Entry>();
                using var doc=JsonDocument.Parse(stream);
                var list=new List<Entry>();
                foreach(var row in doc.RootElement.GetProperty("entries").EnumerateArray())
                {
                    string raw=row.GetProperty("k").GetString()!;int colon=raw.LastIndexOf(':');
                    if(colon<=0||!int.TryParse(raw[..colon],out int user)||!uint.TryParse(raw[(colon+1)..],out uint content))continue;
                    var meshes=row.GetProperty("m").EnumerateArray().Select(m=>m.GetInt32()).ToArray();
                    list.Add(new(new SurveyorNativeKuid(content,unchecked((uint)user)),row.GetProperty("n").GetString()??raw,row.GetProperty("y").GetUInt32(),meshes));
                }
                return list.ToArray();
            }
            catch(Exception e)when(e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or IOException){return Array.Empty<Entry>();}
        }
        /// <summary>A placeable resource for the entry: its day meshes at the object origin (null when a mesh is not in this catalog).</summary>
        internal static SurveyorS1Resource? Resource(Entry entry,IReadOnlyList<MeshData> meshes)
        {
            var pieces=new List<(int MeshId,MeshData Mesh,Matrix4 Local)>();
            foreach(int id in entry.Meshes){if(id<0||id>=meshes.Count)return null;pieces.Add((id,meshes[id],Matrix4.Identity));}
            if(pieces.Count==0)return null;
            try{return SurveyorS1Resource.FromScenePrototype97(entry.Key,entry.Name,entry.YawStep,pieces);}
            catch(Exception e)when(e is NotSupportedException or InvalidDataException or ArgumentException){return null;}
        }
        // Embedded IDs belong to the shared stock mesh prefix. Appended meshes from other
        // catalogues can reuse an index unavailable in the British stock mesh block.
        internal static SurveyorS1Resource? BuiltInResource98(Entry entry, IReadOnlyList<MeshData> meshes,
            int builtInMeshCount) => entry.Meshes.All(id => (uint)id < (uint)builtInMeshCount) ? Resource(entry, meshes) : null;

        /// <summary>Adds every global object this map does not list yet (the original's full Objects list).</summary>
        internal static int Append(List<SurveyorS1Resource> result, HashSet<SurveyorNativeKuid> have,
            IReadOnlyList<MeshData> meshes, int builtInMeshCount)
        {
            if(!Enabled)return 0;int added=0;
            foreach(var entry in Entries)
            {
                if(have.Contains(entry.Key))continue;
#if TRAINZLAB_SURVEYOR_90S1
                if (SurveyorTrackside97.IsMark(entry.Key)) continue;
#endif
                if (BuiltInResource98(entry, meshes, builtInMeshCount) is not { } resource) continue;
                result.Add(resource);have.Add(entry.Key);added++;
            }
            return added;
        }
    }
}
