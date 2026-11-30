using System.Text.Json;
using TrainzLab.Assets;
namespace TrainzLab.Engine;
public static class ParkedStockCheck
{
    public static int Run(string assetsDir,string outDir,string? map)
    {
        Directory.CreateDirectory(outDir);
        var assets=AssetLoader.Load(assetsDir,map);
        var network=TrackNetwork.CreateSimNetwork(assets);
        var sim=TrainSim.Build(network,ConsistLayout.Resolve(assets.Consists,assets.Meshes));
        var initial=sim.Trains.Select(t=>t.FrontPosition).ToArray();
        for(int frame=0;frame<3600;frame++)sim.Advance(1f/60);
        var rows=sim.Trains.Select((t,i)=>new {t.Name,t.ConsistIndex,powered=t.Physics.HasTraction,
            distance=t.Distance,speed=t.Speed,displacement=(t.FrontPosition-initial[i]).Length,
            grade=t.Physics.LastGradientPermille,brake=t.Physics.TrainBrake.ToString(),
            ok=Math.Abs(t.Distance)<.001 && t.Speed<.001}).ToArray();
        File.WriteAllText(Path.Combine(outDir,"parked-stock.json"),JsonSerializer.Serialize(new {
            map=assets.MapId,seconds=60,failed=rows.Count(r=>!r.ok),rows},new JsonSerializerOptions{WriteIndented=true}));
        foreach(var r in rows)Console.WriteLine($"{r.Name}: powered={r.powered}, distance={r.distance:F4}m, speed={r.speed:F4}m/s, grade={r.grade:F2}, held={r.ok}");
        return rows.Any(r=>!r.ok)?1:0;
    }
}
