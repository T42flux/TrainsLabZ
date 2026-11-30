using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrainzLab.Engine;

public sealed record InProcessVehicleSchedule83(int State,string Description);

public sealed partial class GslHost
{
    private sealed record DirectDetailsProduct83(string Kuid,int Revision,string Name,string Icon);
    private sealed record DirectDetailsPage83(uint Manager,string Vehicle);
    private Dictionary<uint,DirectDetailsPage83> directDetailsPages83=[];
    private Dictionary<string,string>? directDetailsStrings83;
    private Dictionary<string,string> directDetailsImages83=new(StringComparer.Ordinal);
    private Dictionary<string,DirectDetailsProduct83> directDetailsProducts83=new(StringComparer.Ordinal);
    private Dictionary<string,int> directDetailsRevisions83=new(StringComparer.Ordinal);
    private string? directDetailsSourceSha83,directDetailsProductsSha83;
    /// <summary>The exact current AITrainScope stack top, owned by source AI
    /// command progression. A running source schedule cannot be replaced with
    /// an invented UI status enum.</summary>
    public Func<uint,InProcessVehicleSchedule83>? InProcessVehicleDetailsSchedule83 {get;set;}

    private void EnsureInProcessVehicleDetails83()
    {
        if(directDetailsStrings83 is not null)return;
        string local=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..")),backend=Path.Combine(local,"backend");
        byte[] raw=File.ReadAllBytes(Path.Combine(backend,"vehicle-details-source78.json"));
        using var doc=JsonDocument.Parse(raw);var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="original-vehicle-details-source/1"||root.GetProperty("core").GetString()!="-3:10126")
            throw new InvalidDataException("Original vehicle Details source catalogue differs.");
        var strings=root.GetProperty("assets").GetProperty("-3:10126:127").GetProperty("config").GetProperty("string-table")
            .EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetString()!,StringComparer.Ordinal);
        byte[] productRaw=File.ReadAllBytes(Path.Combine(backend,"vehicle-details-products78.json"));using var products=JsonDocument.Parse(productRaw);
        if(products.RootElement.GetProperty("schema").GetString()!="original-vehicle-details-products/1")throw new InvalidDataException("Original vehicle Details product catalogue differs.");
        var productRows=new Dictionary<string,DirectDetailsProduct83>(StringComparer.Ordinal);
        var images=new Dictionary<string,string>(StringComparer.Ordinal);var revisions=new Dictionary<string,int>(StringComparer.Ordinal);
        foreach(var p in products.RootElement.GetProperty("assets").EnumerateObject())
        {
            var r=p.Value;string kuid=r.GetProperty("kuid").GetString()!;var config=r.GetProperty("config");
            var item=new DirectDetailsProduct83(kuid,r.GetProperty("revision").GetInt32(),config.GetProperty("username").GetString()!,r.GetProperty("icon").GetString()!);
            productRows[kuid]=item;images[kuid]=item.Icon;revisions[kuid]=item.Revision;
        }
        if(products.RootElement.TryGetProperty("aliases",out var aliases))foreach(var alias in aliases.EnumerateObject())
        {
            string current=alias.Value.GetString()!;
            if(!productRows.TryGetValue(current,out var replacement))throw new InvalidDataException("Original Details obsolete product provider is absent.");
            productRows[alias.Name]=replacement;
        }
        using var iconDoc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(local,"ui","hud_train_icons.json")));
        using var namesDoc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(backend,"asset_names.json")));
        using var vehicles=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(local,"catalog","railyard_vehicle_metadata.json")));
        foreach(var v in vehicles.RootElement.GetProperty("vehicles").EnumerateArray())
        {
            string kuid=v.GetProperty("kuid").GetString()!;var metadata=v.GetProperty("metadata");string? name=null;
            if(namesDoc.RootElement.GetProperty("assets").TryGetProperty(kuid,out var sourceName))
                name=sourceName.ValueKind==JsonValueKind.String?sourceName.GetString():sourceName.TryGetProperty("name",out var named)?named.GetString():null;
            name??=metadata.TryGetProperty("username",out var user)?user.GetString():metadata.TryGetProperty("name",out var generic)?generic.GetString():null;
            var matches=iconDoc.RootElement.EnumerateObject().Where(x=>name is not null&&x.Name.Trim()==name.Trim()).Select(x=>x.Value.GetString()!).Distinct(StringComparer.Ordinal).ToArray();
            if(matches.Length!=1)throw new InvalidDataException("Original Details vehicle icon identity is ambiguous: "+kuid);
            images[kuid]=matches[0];
            if(metadata.TryGetProperty("kuid",out var value)&&value.ValueKind==JsonValueKind.Object&&value.TryGetProperty("version",out var revision))revisions[kuid]=revision.GetInt32();
        }
        using var drivers=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(local,"catalog","quickdrive_driver_assets.json")));
        foreach(var d in drivers.RootElement.GetProperty("drivers").EnumerateArray())images[d.GetProperty("kuid").GetString()!]=d.GetProperty("portrait").GetString()!;
        // HTML renders <kuid:...>/<kuid2:...>, while this catalogue's
        // source identities are bare author:content keys. Publish both exact
        // spellings from the SAME admitted asset/revision, never a guessed icon.
        foreach(var pair in images.ToArray())
        {
            int revision=revisions.GetValueOrDefault(pair.Key);bool negative=pair.Key.StartsWith('-');
            string key=revision==0||revision==127&&negative?"<kuid:"+pair.Key+">":"<kuid2:"+pair.Key+":"+revision+">";
            if(!images.TryAdd(key,pair.Value)&&images[key]!=pair.Value)
                throw new InvalidDataException("Conflicting original Details KUID image: "+key);
        }
        foreach(string file in images.Values)if(!File.Exists(Path.Combine(local,"ui",file)))throw new InvalidDataException("Original Details image bitmap is absent: "+file);
        directDetailsImages83=images;directDetailsProducts83=productRows;directDetailsRevisions83=revisions;
        directDetailsSourceSha83=Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant();directDetailsProductsSha83=Convert.ToHexString(SHA256.HashData(productRaw)).ToLowerInvariant();
        directDetailsStrings83=strings;
    }
    private string DetailsString83(string key,params string[] parameters)
    {
        // Original StringTable.GetString returns the empty string for an absent
        // key. This shipped CoreStrings lacks the source locomotive caption.
        string value=directDetailsStrings83!.GetValueOrDefault(key,"");
        for(int i=0;i<parameters.Length;i++)value=value.Replace("$"+i,parameters[i],StringComparison.Ordinal);return value;
    }
    private static string DetailsQuote83(string value)=>Regex.Replace(value.Split('\0')[0].Replace("&","&amp;",StringComparison.Ordinal).Replace("<","&lt;",StringComparison.Ordinal).Replace(">","&gt;",StringComparison.Ordinal),"\r\n|\n\r|\r|\n","<br>");
    private string DetailsKuid83(string kuid)
    {
        int revision=directDetailsRevisions83.GetValueOrDefault(kuid);bool negative=kuid.StartsWith('-');
        return revision==0||revision==127&&negative?"<kuid:"+kuid+">":"<kuid2:"+kuid+":"+revision+">";
    }
    private static string DetailsPercentBar83(int percent)
    {
        string cells=percent==0?"<td></td>":percent==100?"<td bgcolor=#00FF00></td>":"<td bgcolor=#00FF00 width="+percent+"%></td><td></td>";
        return "<table bgcolor=#454545 border=0 width=100 height=8><tr>"+cells+"</tr></table>";
    }
    private string DetailsProductRow83(NativeProductInventory.Queue queue,DirectDetailsProduct83 product)
    {
        int percent=Math.Clamp((int)((float)queue.Quantity/(float)queue.Capacity*100f),0,100);
        return " <tr><td width=64><img kuid='"+DetailsKuid83(product.Kuid)+"' width=64 height=64></td><td valign=middle>"+
            product.Name+": "+queue.Quantity.ToString(CultureInfo.InvariantCulture)+"<br><br>"+DetailsPercentBar83(percent)+"<BR></font></td></tr>";
    }
    private (string Html,Dictionary<string,string> Images) RenderInProcessVehicleDetails83(TrainVehicle car,object owner)
    {
        var world=NativeServiceWorld!;
        IReadOnlyList<TrainVehicle> members=owner switch{Train t=>t.Vehicles,NativeManagerClone c=>c.Members,_=>throw new InvalidDataException("Details manager has no source member list.")};
        uint identity=owner switch{Train t=>t.NativeIdentity,NativeManagerClone c=>c.ManagerIdentity,_=>0};
        var manager=world.ResolveNativePriorityManager(identity);string name=owner is Train train?train.Name:((NativeManagerClone)owner).Name;
        var driver=DriversInProcess83.Drivers.FirstOrDefault(d=>d.VehicleKey is{}key&&members.Any(c=>c.SourceKey==key));
        var html=new StringBuilder("<html><body><table><tr height=32>");
        if(driver is not null)html.Append("<td><img kuid='").Append(DetailsKuid83(driver.Kuid)).Append("' width=32 height=32></td>");
        html.Append("<td><b><font size=3 color=#FFFFFF>").Append(DetailsQuote83(name)).Append("</font></b></td></tr></table>");
        float mass=0;foreach(var member in members)if(!member.Spec.Powered)mass+=(float)member.Dynamics.NativeMassKg;
        html.Append("<p><font color=#FFFFFF>").Append(DetailsString83("vehicle_view_details1",((int)(mass/1000f)).ToString(CultureInfo.InvariantCulture)+" t")).Append("</font></p>");
        html.Append("<p><font color=#FFFFFF>").Append(DetailsString83("interface-train-view-details-priority")).Append("<a href='live://property/priority-number'>").Append(manager.ManagerGraph.State.TrainPriorityNumber).Append("</a></font></p>");
        html.Append("<p><font color=#FFFFFF>").Append(DetailsString83("vehicle_train_headlight")).Append("<a href='live://property/headlightstate'>").Append(DetailsString83(manager.ManagerGraph.State.MemberFlag!=0?"bool_str_yesno_true":"bool_str_yesno_false")).Append("</a></font></p>");
        html.Append("<br><table bgcolor=#000000D0 cellpadding=0 cellspacing=0 border=0><tr height=1><td width=100%></td></tr></table><br>");
        html.Append("<table><tr><td><img kuid='").Append(DetailsKuid83(car.Spec.Traincar)).Append("' width=64 height=32></td><td><font color=#FFFFFF><b>").Append(DetailsQuote83(car.Name)).Append("</b></font></td></tr></table>");
        if(car.Spec.Powered)
        {
            html.Append("<p><font color=#FFFFFF>").Append(DetailsString83("interface-train-view-details-locomotive")).Append("</font></p>");
            int state=ReadInProcessDriverScheduleState83(identity);
            var schedule=InProcessVehicleDetailsSchedule83?.Invoke(identity)??new InProcessVehicleSchedule83(state,FormatInProcessScheduleState83(identity,state));
            if(schedule.State!=0)html.Append("<p><font color=#FFFFFF><i>").Append(DetailsQuote83(schedule.Description)).Append("</i></font></p>");
        }
        if(Class47HighIntensityLights98.Supports(car.Spec.Traincar))
            html.Append("<p><font color=#FFFFFF><a href='").Append(Class47HighIntensityLights98.Link)
                .Append("'>").Append(Class47HighIntensityLights98.Caption).Append("</a></font></p>");
        var queues=car.Dynamics.Products?.Queues??throw new InvalidOperationException("Details receiver has no actual product queue owner.");
        bool empty=true;html.Append("<table>");
        foreach(var queue in queues)if(queue.Quantity>0&&queue.ProductKuid is{}productKey)
        {
            var product=directDetailsProducts83.GetValueOrDefault(productKey)??throw new InvalidDataException("Details product has no original asset provider: "+productKey);
            html.Append(DetailsProductRow83(queue,product));empty=false;
        }
        if(empty&&queues.Count>0)html.Append(DetailsString83("vehicle_veiw_details2",DetailsQuote83(car.Name)));
        html.Append("</table></body></html>");
        string result=html.ToString();var images=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(Match image in Regex.Matches(result,"kuid='(<kuid2?:([^:>]+:[^:>]+)(?::[0-9]+)?>)'"))
            images[image.Groups[1].Value]=directDetailsImages83.GetValueOrDefault(image.Groups[2].Value)??throw new InvalidDataException("Original Details image has no actual bitmap provider.");
        return(result,images);
    }
    private string FormatInProcessScheduleState83(uint identity,int state)
    {
        string suffix=state switch{0=>"none",1=>"junc",2=>"jtrack",3=>"drive2",4=>"track",5=>"stop",6=>"vehicle",7=>"turn",_=>"unknown"};
        string key="interface-train-schedule-state-"+suffix;
        if(state is 1 or 2 or 6)
        {
            var argument=ReadInProcessDriverScheduleArgument83(identity)??throw new InvalidDataException("The actual active source AI scope has no argument owner.");
            string name;
            if(state==6)name=ResourceVehicle83(argument.Key).Name;
            else
            {
                var routeObject=RouteObjects.SingleOrDefault(o=>o.VmKey==argument.Key);
                name=DirectSessionObjectName83(argument.Key,routeObject?.MapName);
            }
            return DetailsString83(key,name);
        }
        return state is <0 or >7?DetailsString83(key,state.ToString(CultureInfo.InvariantCulture)):DetailsString83(key);
    }
    internal object HandleInProcessVehicleDetails83(JsonElement request)
    {
        EnsureInProcessVehicleDetails83();var world=NativeServiceWorld??throw new InvalidOperationException("No actual Details vehicle world.");
        string key=request.GetProperty("vehicle").GetString()??"";
        if(!world.TryCurrentQuickDriveVehicle(key,out var car,out var owner))throw new InvalidDataException("Details receiver is not a current canonical physical vehicle.");
        uint identity=owner switch{Train t=>t.NativeIdentity,NativeManagerClone c=>c.ManagerIdentity,_=>throw new InvalidDataException("Details receiver manager has no native identity.")};
        string action=request.TryGetProperty("detailsAction",out var actionValue)?actionValue.GetString()??"":"open";
        if(action=="close")
        {if(!directDetailsPages83.Remove(identity))throw new InvalidDataException("Details Browser is already closed.");return new{vehicle=key,closed=true,html="",rect=Array.Empty<int>(),images=new Dictionary<string,string>()};}
        if(action=="open")directDetailsPages83[identity]=new(identity,key);
        else if(!directDetailsPages83.TryGetValue(identity,out var existing)||existing.Vehicle!=key)throw new InvalidDataException("Details input belongs to a different source Browser/selected vehicle.");
        if(action=="click")
        {
            var before=RenderInProcessVehicleDetails83(car,owner);string url=request.GetProperty("url").GetString()??"";
            if(!Regex.Matches(before.Html,"href='([^']*)'").Select(m=>m.Groups[1].Value).Contains(url,StringComparer.Ordinal))throw new InvalidDataException("Details link is absent from its current original page.");
            var manager=world.ResolveNativePriorityManager(identity);
            if(url=="live://property/priority-number")
            {if(!world.SetNativeTrainPriority(identity,checked((int)(manager.ManagerGraph.State.TrainPriorityNumber%3+1))))throw new InvalidOperationException("Actual client permission refused the Details priority change.");}
            else if(url=="live://property/headlightstate")
            {
                bool on=manager.ManagerGraph.State.MemberFlag==0;
                if(owner is Train t)t.Headlight=on;
                else{manager.ManagerGraph.State.MemberFlag=(byte)(on?1:0);foreach(var member in manager.Members)member.HeadlightPower=on;}
            }
            else if(url==Class47HighIntensityLights98.Link&&Class47HighIntensityLights98.Supports(car.Spec.Traincar))
                car.Class47HighIntensityLight98 = !car.Class47HighIntensityLight98;
            else throw new InvalidDataException("No source Details link handler for "+url);
        }
        else if(action is not("open" or "refresh"))throw new InvalidDataException("Unknown original Details operation.");
        var view=RenderInProcessVehicleDetails83(car,owner);
        return new{vehicle=key,html=view.Html,rect=new[]{100,100,360,325},images=view.Images,changed=action=="click"};
    }
}
