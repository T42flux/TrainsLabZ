using OpenTK.Mathematics;
using TrainzLab.Assets;
namespace TrainzLab.Engine;
public static partial class TerrainOpenings
{
    public static (float[] Vertices,uint[] Indices) Cut(SceneAssets assets,float[] vertices,uint[] indices,int stride)
    {
        var volumes=new List<Volume>();
        foreach(var span in assets.Bridges2)
        {
            if(!assets.SplineAssets.TryGetValue(span.Kuid,out var asset)||!asset.SourceType.Equals("Tunnels",StringComparison.OrdinalIgnoreCase))continue;
            var path=new List<Vector3>();for(int i=0;i<span.VertexCount;i++)path.Add(assets.Track.Vertex(span.StartVertex+i));
            AppendTunnel21(volumes,assets,asset,path);
        }
        foreach(var table in TurntableRecord.LoadFromMap(assets))AppendPit21(volumes,table);
        return CutVolumes21(volumes,vertices,indices,stride);
    }
}
