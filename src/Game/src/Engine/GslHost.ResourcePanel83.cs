using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrainzLab.Engine;

public sealed record SourceResourceBrowser83(int Id,int Version,string Role,bool Visible,int[] Rect,int Style,
    bool CloseEnabled,bool ScrollEnabled,string Html,IReadOnlyDictionary<string,string> Images,IReadOnlyList<string> Links);
public sealed record SourceResourcePanel83(bool Open,bool FiltersVisible,bool TargetObserver,
    SourceResourceBrowser83? Panel,SourceResourceBrowser83? Tooltip);

public sealed partial class GslHost
{
    internal static SourceResourcePanel83 ReadSourceResourcePanel83(JsonElement root)
    {
        static SourceResourceBrowser83? Page(JsonElement value,string role)
        {
            if(value.ValueKind==JsonValueKind.Null)return null;
            int id=value.GetProperty("id").GetInt32(),version=value.GetProperty("version").GetInt32(),style=value.GetProperty("style").GetInt32();
            string actualRole=value.GetProperty("role").GetString()??"";
            int[] rect=value.GetProperty("rect").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            string html=value.GetProperty("html").GetString()??throw new InvalidDataException("Null source resource HTML.");
            if(id<=0||version<0||actualRole!=role||style!=(role=="panel"?0:2)||rect.Length!=4||rect.Any(x=>Math.Abs((long)x)>1048576)||rect[2]<=rect[0]||rect[3]<=rect[1]||html.Length>1048576||html.Contains('\0'))
                throw new InvalidDataException("Invalid source resource Browser.");
            Dictionary<string,string> images=[];
            foreach(var image in value.GetProperty("images").EnumerateObject())
            {
                string file=image.Value.GetString()??"";
                if(images.Count>=1024||!Regex.IsMatch(file,@"^[A-Za-z0-9_\-]+\.png$")||!images.TryAdd(image.Name,file))
                    throw new InvalidDataException("Invalid original resource image provider.");
            }
            string[] links=value.GetProperty("links").EnumerateArray().Select(x=>x.GetString()??"").ToArray();
            if(links.Length>1024||links.Distinct().Count()!=links.Length||links.Any(x=>!Regex.IsMatch(x,@"^live://(?:product/[0-9]+|disable-product/|null-product/)$")))
                throw new InvalidDataException("Invalid source resource link transport.");
            return new(id,version,actualRole,value.GetProperty("visible").GetBoolean(),rect,style,
                value.GetProperty("closeEnabled").GetBoolean(),value.GetProperty("scrollEnabled").GetBoolean(),html,images,links);
        }
        var panel=Page(root.GetProperty("panel"),"panel");var tip=Page(root.GetProperty("tooltip"),"tooltip");
        bool open=root.GetProperty("open").GetBoolean();
        if(open!=(panel is not null)||panel is not null&&tip?.Id==panel.Id)throw new InvalidDataException("Inconsistent source resource Browser owners.");
        return new(open,root.GetProperty("filtersVisible").GetBoolean(),root.GetProperty("targetObserver").GetBoolean(),panel,tip);
    }

    public bool ActivateResourcePanel83(string action,int browser,int version,out string? error,string? url=null,string? vehicle=null,string? previousVehicle=null)
    {
        error=null;
        try
        {
            double deadline=Now()+15;
            while(_frameInFlight&&_available&&Now()<deadline)
            {Poll();if(_frameInFlight)_nativeDriverTraffic.WaitOne(TimeSpan.FromMilliseconds(2));}
            if(!_available||_frameInFlight)throw new InvalidOperationException("The previous resource source frame has not completed.");
            Poll();if(MiscTools83State is not{Managed:true})throw new InvalidOperationException("No current original source tools owner.");
            var page=MiscTools83State.ResourcePanel?.Panel;
            if(action!="resource-hover"&&(page is null||page.Id!=browser||page.Version!=version))throw new InvalidOperationException("The resource source Browser changed.");
            int request=NextId();RememberCurrentNativeControlIdentities(request);
            string reply=RequestSync(JsonSerializer.Serialize(new{id=request,cmd="misc-tools83",action,context=MiscTools83State.Context,
                browser,version,url,vehicle,previousVehicle,misc_tools83=MiscTools83Input,misc_tools_ack83=MiscTools83Ack,misc_tools_context83=MiscTools83Context}),"original resource Browser",15);
            using var document=JsonDocument.Parse(reply);
            if(!document.RootElement.GetProperty("ok").GetBoolean())
            {error=document.RootElement.GetProperty("error").GetString();return false;}
            ParseFrame(reply);return true;
        }
        catch(Exception e)when(e is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=e.Message;return false;}
    }
}
