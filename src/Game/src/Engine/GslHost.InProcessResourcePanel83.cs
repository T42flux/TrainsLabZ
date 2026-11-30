using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private void CreateInProcessResourcePanel83()
    {
        var rows=ReadInProcessProducts83();int count=rows.Length+2,columns=Math.Min(count,6),heightRows=(Math.Min(count,36)+5)/6;
        var (html,images,links)=BuildInProcessResourceHtml83(initial:true);
        directMiscPanel83=new(++directMiscNextBrowser83,1,"panel",true,[100,100,330,170+heightRows*36],0,true,true,html,images,links);
        directMiscTooltip83=null;directMiscResourceObserver83=true;
    }
    private void CloseInProcessResourcePanel83(bool clearObserver=true)
    {directMiscPanel83=null;directMiscHoverVehicle83=null;if(clearObserver)directMiscResourceObserver83=false;}
    private (string Html,Dictionary<string,string> Images,string[] Links) BuildInProcessResourceHtml83(bool initial=false)
    {
        var products=ReadInProcessProducts83();
        var selected=directMiscSelectedProduct83 is{}key?products.SingleOrDefault(p=>p.Kuid==key):null;
        string topImage=selected is not null?"<img kuid='<kuid:"+selected.Kuid+">' width=32 height=32>":
            "<img src='"+(directMiscDisableProduct83?"disable-product.tga":"no-product.tga")+"' width=32 height=32>";
        string instruction=initial?MiscString83("resource_panel_instructions"):
            selected is not null?MiscString83("resource_panel_load").Replace("$0",selected.Name,StringComparison.Ordinal):
            MiscString83(directMiscDisableProduct83?"resource_panel_noload":"resource_panel_default");
        var html=new StringBuilder("<HTML><BODY><table cellspacing='0' cellpadding='0'><tr height='6'></tr></table>");
        html.Append("<table><tr><td>").Append(topImage).Append("</td><td>").Append(instruction).Append("</td></tr></table><br><br>");
        var images=new Dictionary<string,string>(StringComparer.Ordinal){["no-product.tga"]="hud_commodity78_default.png",["disable-product.tga"]="hud_commodity78_stop.png"};
        var links=new List<string>();int columns=Math.Min(products.Length+2,6),column=0;
        for(int index=0;index<products.Length;index++)
        {
            var row=products[index];string url="live://product/"+index;links.Add(url);string kuid="<kuid:"+row.Kuid+">";
            images[kuid]=row.Icon;
            html.Append("<a href= '").Append(url).Append("' tooltip='").Append(row.Name).Append("'><img kuid='").Append(kuid).Append("' width=32 height=32></a>");
            if(++column==columns){column=0;html.Append("<br>");}
        }
        links.Add("live://disable-product/");
        html.Append("<a href='live://disable-product/' tooltip='").Append(MiscString83("disable_product_tt")).Append("'><img src='disable-product.tga' width=32 height=32></a>");
        if(++column==columns)html.Append("<br>");
        links.Add("live://null-product/");
        html.Append("<a href='live://null-product/' tooltip='").Append(MiscString83("null_product_tt")).Append("'><img src='no-product.tga' width=32 height=32></a><br></BODY></HTML>");
        return (html.ToString(),images,links.ToArray());
    }
    private void RefreshInProcessResourcePanel83()
    {
        if(directMiscPanel83 is not{}panel)return;
        var (html,images,links)=BuildInProcessResourceHtml83();
        directMiscPanel83=panel with{Version=panel.Version+1,Html=html,Images=images,Links=links};
    }
    private TrainVehicle ResourceVehicle83(string key)
    {
        if(!(NativeServiceWorld??throw new InvalidOperationException("No native resource world.")).TryCurrentQuickDriveVehicle(key,out var car,out _))
            throw new InvalidDataException("Resource vehicle is not a canonical current native receiver.");
        return car;
    }
    private void UpdateInProcessResourceHover83(string? previous,string? current)
    {
        TrainVehicle? car=current is null?null:ResourceVehicle83(current);
        if(previous==current)return;
        // Native3d6334 emits leave before enter. Direct event consumers observe
        // that order even when no resource panel has registered a tooltip listener.
        if(previous is not null)compiledSessions83?.Deliver(new(0,0,0,"Interface-Event","Mouse-Leave"));
        if(car is not null)compiledSessions83?.Deliver(new(0,car.NativeIdentity,0,"Interface-Event","Mouse-Enter"));
        directMiscTooltip83=null;directMiscHoverVehicle83=null;
        if(directMiscPanel83 is null||car is null)return;
        directMiscHoverVehicle83=current;
        string image="<img src='no-product.tga' width=32 height=32>";
        var images=new Dictionary<string,string>(StringComparer.Ordinal){["no-product.tga"]="hud_commodity78_default.png",["disable-product.tga"]="hud_commodity78_stop.png"};
        if(inProcessProductFilters83.TryGetValue(current!,out var filter))
        {
            if(filter.Products.Length>0)
            {
                var product=ReadInProcessProducts83().FirstOrDefault(p=>p.Kuid==filter.Products[0])??throw new InvalidDataException("Resource filter product is not installed.");
                string key="<kuid:"+product.Kuid+">";images[key]=product.Icon;image="<img kuid='"+key+"' width=32 height=32>";
            }
            else image="<img src='disable-product.tga' width=32 height=32>";
        }
        string html="<html><body><table><tr height=50><td width=160>"+image+"</td></tr></table></body></html>";
        directMiscTooltip83=new(++directMiscNextBrowser83,1,"tooltip",true,[0,0,40,40],2,false,true,html,images,[]);
    }
    private void ApplyInProcessResourceInput83(string action,JsonElement request)
    {
        if(action=="resource-hover")
        {
            string? previous=request.TryGetProperty("previousVehicle",out var prior)&&prior.ValueKind!=JsonValueKind.Null?prior.GetString():null;
            string? current=request.TryGetProperty("vehicle",out var vehicle)&&vehicle.ValueKind!=JsonValueKind.Null?vehicle.GetString():null;
            UpdateInProcessResourceHover83(previous,current);return;
        }
        var page=directMiscPanel83??throw new InvalidDataException("The actual original resource Browser is closed.");
        if(request.GetProperty("browser").GetInt32()!=page.Id||request.GetProperty("version").GetInt32()!=page.Version)
            throw new InvalidDataException("Resource input refers to an older original Browser/page.");
        if(action=="resource-close"){CloseInProcessResourcePanel83();return;}
        if(action=="resource-url")
        {
            string url=request.GetProperty("url").GetString()??"";
            if(!page.Links.Contains(url,StringComparer.Ordinal))throw new InvalidDataException("Resource URL is absent from its actual original HTML.");
            if(url.StartsWith("live://product/",StringComparison.Ordinal))
            {
                if(!int.TryParse(url[15..],out int index)||index<0||index>=ReadInProcessProducts83().Length)throw new InvalidDataException("Resource product index is not current.");
                directMiscSelectedProduct83=ReadInProcessProducts83()[index].Kuid;directMiscDisableProduct83=false;
            }
            else{directMiscSelectedProduct83=null;directMiscDisableProduct83=url=="live://disable-product/";}
            RefreshInProcessResourcePanel83();return;
        }
        if(action=="resource-left-click")
        {
            string key=request.GetProperty("vehicle").GetString()??"";var car=ResourceVehicle83(key);
            string operation=directMiscDisableProduct83?"stop":directMiscSelectedProduct83 is null?"default":"restrict";
            _=HandleInProcessProducts83(JsonSerializer.SerializeToElement(new{action=operation,vehicle=key,product=directMiscSelectedProduct83}));
            compiledSessions83?.Deliver(new(0,car.NativeIdentity,0,"Interface-Event","Left-Click"));
            UpdateInProcessResourceHover83(null,key);return;
        }
        throw new InvalidDataException("Unknown original resource input "+action);
    }
}
