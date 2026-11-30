using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Finite mapping of actual old Portal source coroutine frames to
/// typed phases. It does not reset Init, advance a bytecode PC or silently
/// discard another active frame.</summary>
internal sealed record LegacyPortalImport83(string HostKey,bool MissingConsumeFilter,float Interval,
    double Remaining,int MainThread,int ProductionThread)
{
    internal static IReadOnlyList<LegacyPortalImport83> Prepare(LegacyVmData83 data)
    {
        var root=data.Map(data.Root);var threads=data.Items(root["threads"]);
        var portalRoots=data.HostRoots.Where(v=>data.ClassName(v)=="PortalTunnel").ToArray();
        if(portalRoots.Length==0)
        {
            if(threads.Count!=0)throw new InvalidDataException("Legacy source has unconverted active threads.");
            return [];
        }
        if(portalRoots.Length!=1||threads.Count!=2||
            data.Libraries.GetValueOrDefault("portaltunnel")!="330741128e4f3284e6946cfb128a5664eae436187d2e17b6f5e92f831af22248"||
            data.Libraries.GetValueOrDefault("portaltunnelinfo")!="5b82411a8462c38546a42450f054882469d4ab928e5959f9128ffb22464e65ca")
            throw new InvalidDataException("Legacy Portal thread/provider inventory differs from the original source contract.");
        var portal=portalRoots[0];var members=data.Map(data.Fields(portal).GetProperty("members"));
        if(LegacyVmData83.Number(members["31"])!=0||LegacyVmData83.Number(members["32"])!=0||data.Items(members["23"]).Count!=0)
            throw new InvalidDataException("Legacy Portal contains an active unconverted consumption/emission recipe.");
        var info=members["30"];
        if(data.ClassName(info)!="PortalTunnelInfo")throw new InvalidDataException("Legacy PortalInfo source class differs.");
        var properties=data.Map(data.Fields(info).GetProperty("members"));
        if(LegacyVmData83.Number(properties["16"])!=1||LegacyVmData83.Number(properties["17"])!=0||
            LegacyVmData83.Number(properties["19"])!=1||data.ClassName(properties["15"])!="Asset")
            throw new InvalidDataException("Legacy Portal production/return properties differ from its saved source frames.");
        bool missing=!properties.TryGetValue("24",out var filter)||filter.ValueKind==JsonValueKind.Null||
            filter.ValueKind==JsonValueKind.Number&&LegacyVmData83.Number(filter)==0;
        if(!missing)throw new InvalidDataException("Legacy Portal has an unconverted source filter instance.");
        JsonElement Find(string name)=>threads.Single(t=>data.Fields(t).GetProperty("name").GetString()==name);
        var main=Find("Portal.ThreadMain");var production=Find("Portal.ProductionSchedule");
        bool Same(JsonElement a,JsonElement b)=>a.GetProperty("ref").GetInt32()==b.GetProperty("ref").GetInt32();
        JsonElement Frame(JsonElement thread,int entry,int pc)
        {
            var fields=data.Fields(thread);var frames=data.Items(fields.GetProperty("frames"));
            if(LegacyVmData83.Number(fields.GetProperty("state"))!=1||!Same(fields.GetProperty("owner"),portal)||frames.Count!=1||
                fields.GetProperty("pending_msg").ValueKind!=JsonValueKind.Null||fields.GetProperty("wait_target").ValueKind!=JsonValueKind.Null||
                fields.GetProperty("result").ValueKind!=JsonValueKind.Null)
                throw new InvalidDataException("Legacy Portal coroutine has another pending result/continuation.");
            var frame=data.Resolve(frames[0]);var ff=frame.GetProperty("fields");
            if(frame.GetProperty("type").GetString()!="Frame"||frame.GetProperty("library").GetString()!="portaltunnel"||
                frame.GetProperty("index").GetInt32()!=entry||ff.GetProperty("pc").GetInt32()!=pc||
                !Same(ff.GetProperty("this"),portal)||!Same(ff.GetProperty("thread"),thread)||data.Items(ff.GetProperty("stack")).Count!=0)
                throw new InvalidDataException("Legacy Portal source frame identity/phase differs.");
            return ff;
        }
        var mainFrame=Frame(main,4,27);var productionFrame=Frame(production,12,41);
        var mainSlots=data.Items(mainFrame.GetProperty("slots"));var productionSlots=data.Items(productionFrame.GetProperty("slots"));
        var mf=data.Fields(main);var pf=data.Fields(production);var waits=data.Items(mf.GetProperty("wait_table"));
        var expected=new[]{("Object","InnerEnter",27),("MapObject","View-Details",116),("Browser-Closed","",135)};
        if(mainSlots.Count!=1||!Same(mainSlots[0],portal)||productionSlots.Count!=2||!Same(productionSlots[0],portal)||
            mf.GetProperty("sleep_remaining").ValueKind!=JsonValueKind.Null||waits.Count!=3||data.Items(pf.GetProperty("wait_table")).Count!=0)
            throw new InvalidDataException("Legacy Portal source wait/slot inventory differs.");
        for(int i=0;i<expected.Length;i++)
        {
            var row=data.Items(waits[i]);var target=expected[i];
            if(row.Count!=3||data.Text(row[0])!=target.Item1||data.Text(row[1])!=target.Item2||LegacyVmData83.Number(row[2])!=target.Item3)
                throw new InvalidDataException("Legacy Portal wait dispatch target differs from its original source body.");
        }
        double interval=LegacyVmData83.Number(productionSlots[1]);double remaining=LegacyVmData83.Number(pf.GetProperty("sleep_remaining"));
        if(interval!=60||remaining<0||remaining>interval)throw new InvalidDataException("Invalid original Portal production sleep interval.");
        return new[]{new LegacyPortalImport83(data.HostKey(portal)??throw new InvalidDataException("Legacy Portal lacks its canonical host key."),missing,(float)interval,remaining,
            mf.GetProperty("id").GetInt32(),pf.GetProperty("id").GetInt32())};
    }
}
