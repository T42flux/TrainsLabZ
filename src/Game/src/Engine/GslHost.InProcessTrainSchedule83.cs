using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectSchedulePage83(uint Manager,string Vehicle,int? Browser,bool Expanded,string LastName);
    private Dictionary<uint,DirectSchedulePage83> directSchedulePages83=[];
    private Dictionary<string,string>? directScheduleImages83;
    private string? directScheduleSourceSha83;
    private void EnsureInProcessTrainSchedule83()
    {
        if(directScheduleImages83 is not null)return;
        EnsureInProcessVehicleDetails83();
        string local=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..",".."));
        byte[] raw=File.ReadAllBytes(Path.Combine(local,"backend","direct-schedule-source83.json"));
        string sha=Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant();
        if(sha!="3a62d1c260c9bbecb102ab725f0e9662e9baad5f64825bb2ac06d2826d47b514")throw new InvalidDataException("Original Train schedule image/source manifest changed.");
        using var doc=JsonDocument.Parse(raw);var root=doc.RootElement;
        var images=new Dictionary<string,string>(directDetailsImages83,StringComparer.Ordinal);
        foreach(var item in root.GetProperty("images").EnumerateObject())images.Add(item.Name,item.Value.GetString()!);
        foreach(var item in root.GetProperty("industryImages").EnumerateObject())images[item.Name]=item.Value.GetString()!;
        using var commands=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(local,"ui","command_catalog.json")));
        images["-3:10149"]=commands.RootElement.GetProperty("-3:10149").GetProperty("Icon").GetString()!;
        foreach(string file in images.Values)if(!File.Exists(Path.Combine(local,"ui",file)))throw new InvalidDataException("Original schedule image is absent: "+file);
        directScheduleSourceSha83=sha;directScheduleImages83=images;
    }
    internal static string ScheduleTime83(float fraction)
    {
        // Unchanged Common.Get{Hours,Minutes,Seconds}FromFloat arithmetic,
        // including its original binary32 epsilon before truncation.
        float time=fraction-.5f;if(time<0)time+=1;
        time=time*24f+BitConverter.UInt32BitsToSingle(957457076);int hours=(int)time;
        time=(time-hours)*60f;int minutes=(int)time;int seconds=(int)((time-minutes)*60f);
        return hours.ToString(CultureInfo.InvariantCulture).PadLeft(2,'0')+":"+minutes.ToString(CultureInfo.InvariantCulture).PadLeft(2,'0')+":"+seconds.ToString(CultureInfo.InvariantCulture).PadLeft(2,'0');
    }
    private string ScheduleIndustryTrackName83(string destination,string track)
    {
        var industry=NativeServiceWorld!.IndustrySource83?.Industries.SingleOrDefault(i=>i.Name==destination);
        if(industry is null||!industry.HasTrack(track))return "";
        return IndustryDriverDestinations99(industry)
            .FirstOrDefault(row=>string.Equals(row.Track,track,StringComparison.OrdinalIgnoreCase)).Label ?? "";
    }
    private string RenderInProcessTrainSchedule83(NativeProductionWorld.Manager manager,bool expanded,string name)
    {
        var world=NativeServiceWorld!;
        var html=new StringBuilder("<html><body><p><b><font size=3 color=#FFFFFF>").Append(DetailsQuote83(name)).Append("</font></b></p>");
        html.Append("<font color=#FFFFFF><a href=live://property/toggleExpand>").Append(DetailsString83(expanded?"interface-train-schedule-update1":"interface-train-schedule-update0")).Append("</a></font><BR><BR>");
        html.Append("<table border=1 bordercolor=#000000 cellpadding=0 cellspacing=0 bgcolor=#66666633><tr>");
        foreach(var car in manager.Members.Take(7))html.Append("<td><img kuid='").Append(DetailsKuid83(car.Spec.Traincar)).Append("' width=48 height=24").Append(world.DirectDriverDirectionRelative83(car)?"":" hflip").Append("></td>");
        html.Append("</tr></table><table>");uint id=manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;
        if(GetInProcessTrainTimetable83(id)is{}table)
        {
            IEnumerable<InProcessTrainTimetableItem83> items=expanded?table.GetCurrentTimetable(16):table.Current is{}current?[current]:[];
            foreach(var item in items)
            {
                string image="";var industry=world.IndustrySource83?.Industries.SingleOrDefault(i=>i.Name==item.DestinationName);
                if(industry is not null)image=DetailsKuid83(industry.Kuid);
                else if(RouteObjects.Any(o=>o.Kind=="trackmark"&&(o.MapName??o.Name)==item.DestinationName))image=DetailsKuid83("-3:10149");
                html.Append("<tr><td width=5></td><td><img kuid='").Append(image).Append("' width=32 height=32> </td><td width=5></td><td><font color=#FFFFFF size=2>")
                    .Append(DetailsQuote83(item.DestinationName)).Append("</font></td><td width=5></td><td><font color=#FFFFFF>").Append(DetailsQuote83(ScheduleIndustryTrackName83(item.DestinationName,item.TrackName))).Append("</font></td><td width=5></td></tr><tr>");
                html.Append("<tr><td width=5></td><td width=32></td><td width=5></td><td><font color=#FFFFFF>").Append(DetailsString83("interface-train-schedule-arrival",DetailsQuote83(ScheduleTime83(item.ArrivalTime))))
                    .Append("</font></td><td width=5></td><td><font color=#FFFFFF>").Append(DetailsString83("interface-train-schedule-departure",DetailsQuote83(ScheduleTime83(item.DepartureTime)))).Append("</font></td><td width=5></td></tr>");
                html.Append("<tr><td width=5></td><td colspan=2>");
                foreach(var status in new[]{(item.MsgLateSent,"imgLate.tga",0),(item.ArrivedAtDestination,"imgArrived.tga",1),(item.ArriveEarly,"imgArrivedEarly.tga",2),
                    (item.ArrivedLate,"imgArrivedLate.tga",3),(item.DepartEarly,"imgDepartEarly.tga",4),(item.DepartOnTime,"imgDepartOnTime.tga",5)})
                    if(status.Item1)html.Append("<a href='' tooltip='").Append(DetailsString83("interface-train-schedule-output"+status.Item3,name)).Append("' ><img src='").Append(status.Item2).Append("' width=32 height=32></a>");
                html.Append("</td></tr>");
            }
        }
        else html.Append(DetailsString83("vehicle_view_schedule",DetailsQuote83(name)));
        return html.Append("</table></body></html>").ToString();
    }
    public void ToggleInProcessTrainSchedule83(string vehicle)
    {
        EnsureInProcessTrainSchedule83();var actual=RequestRestoreCar83(vehicle);uint identity=actual.Manager;
        if(directSchedulePages83.TryGetValue(identity,out var prior)&&prior.Browser is{}old&&directBrowsers83.TryGetValue(old,out var browser)&&browser.View.Visible)
        {CloseDirectBrowser83(old);return;}
        var manager=NativeServiceWorld!.ResolveNativePriorityManager(identity);
        var page=new DirectSchedulePage83(identity,vehicle,null,prior?.Expanded??false,manager.Name);
        int id=OpenDirectSessionBrowser83("-3:10185","live-train-schedule",RenderInProcessTrainSchedule83(manager,page.Expanded,page.LastName),
            page.Expanded?[100,100,460,285]:[100,100,560,385],0,[0,0],owner:"TrainSchedule");
        directSchedulePages83[identity]=page with{Browser=id};
        ChangeDirectBrowser83(id,v=>v with{Images=directScheduleImages83!,Grow=[460,285,460,page.Expanded?685:285]});
    }
    public void UpdateInProcessTrainSchedule83(uint identity)
    {
        if(!directSchedulePages83.TryGetValue(identity,out var page)||page.Browser is not{}id)return;
        var manager=NativeServiceWorld!.ResolveNativePriorityManager(identity);string name=manager.Name.Length>0?manager.Name:page.LastName;
        string html=RenderInProcessTrainSchedule83(manager,page.Expanded,name);directSchedulePages83[identity]=page with{LastName=name};
        ChangeDirectBrowser83(id,v=>v with{Html=html,Rect=page.Expanded?v.Rect:[v.Rect[0],v.Rect[1],v.Rect[0]+460,v.Rect[1]+285],Grow=[460,285,460,page.Expanded?685:285]});
    }
    private bool ApplyInProcessScheduleUrl83(int browser,string url)
    {
        var page=directSchedulePages83.Values.SingleOrDefault(p=>p.Browser==browser);if(page is null)return false;
        if(url!="live://property/toggleExpand"&&url!="")throw new InvalidDataException("No original Train schedule link owner.");
        directSchedulePages83[page.Manager]=page with{Expanded=!page.Expanded};UpdateInProcessTrainSchedule83(page.Manager);return true;
    }
    private void ObserveInProcessScheduleClose83(int browser)
    {foreach(var pair in directSchedulePages83.Where(p=>p.Value.Browser==browser).ToArray())directSchedulePages83[pair.Key]=pair.Value with{Browser=null};}
    private void ObserveInProcessScheduleEvent83(CompiledRuleEvent83 message)
    {
        if (message.Major != "TrainTimetable" || message.Minor != "Touch" ||
            !directSchedulePages83.TryGetValue(message.Destination,out var page)) return;
        if (ConditionManagers83().Any(manager => ConditionManagerIdentity83(manager) == message.Destination))
        {
            UpdateInProcessTrainSchedule83(message.Destination);
            return;
        }
        directSchedulePages83.Remove(message.Destination);
        if (page.Browser is {} browser) CloseDirectBrowser83(browser);
    }
    private bool IsDirectScheduleBrowser83(SourceSessionBrowser83 view)=>view.Owner=="TrainSchedule"&&view.Asset=="-3:10185"&&view.File=="live-train-schedule";
}
