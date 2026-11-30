using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record SourceSystemMenu83(string Library,string Icon,string Tooltip,
    string HelpLabel,long Revision,bool ChangeNotify);

public sealed partial class GslHost
{
    public SourceSystemMenu83? SystemMenu83 {get;private set;}
    public bool SystemMenuManaged83 {get;private set;}
    private int systemMenuReply83;
    private void ObserveSystemMenuReply83(string reply)
    {
        using var doc=JsonDocument.Parse(reply);var root=doc.RootElement;
        if(!root.TryGetProperty("sourceSystemMenu83",out var encoded)||
            !root.TryGetProperty("ok",out var ok)||ok.ValueKind!=JsonValueKind.True)return;
        int request=root.GetProperty("id").GetInt32();if(request<systemMenuReply83)return;
        if(request<=0)throw new InvalidDataException("Source system-menu reply has no current request.");
        bool managed=root.GetProperty("sourceSystemMenuManaged83").GetBoolean();
        SourceSystemMenu83? next=encoded.ValueKind==JsonValueKind.Null?null:
            encoded.Deserialize<SourceSystemMenu83>(new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??
            throw new InvalidDataException("Missing source system-menu registration.");
        if(next is not null&&(!managed||next.Library!="447264:1103:0"||
            next.Icon is not("447264:1104:0" or "447264:1120:0")||
            next.HelpLabel!="Driver_MiscTools"||next.Revision<=0||next.Tooltip is null||next.Tooltip.Length>65536))
            throw new InvalidDataException("Source system-menu registration has different canonical owners.");
        SystemMenu83=next;SystemMenuManaged83=managed;systemMenuReply83=request;
    }
}
