using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed class DirectBrowser83
    {
        public required SourceSessionBrowser83 View { get; set; }
        public string? Checkpoint { get; init; }
        public DirectTimedBrowser83? Timed {get;set;}
    }
    private Dictionary<int,DirectBrowser83> directBrowsers83=[];
    private HashSet<string> directBrowserCompletions83=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> directBrowserPages83=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> directBrowserStrings83=new(StringComparer.Ordinal);
    private Dictionary<string,string> directBrowserImages83=new(StringComparer.Ordinal);
    private readonly Dictionary<string,JsonElement> directBrowserExtraAssets83=new(StringComparer.Ordinal);
    private readonly Dictionary<string,Dictionary<string,string>> directBrowserAssetImages83=new(StringComparer.Ordinal);
    private string[] directBrowserSequence83=[];
    private string[] directBrowserSequenceAssets83=[];
    private int directBrowserPageIndex83,directBrowserNextId83,directBrowserHighestVisited83;
    private int? directBrowserSequenceId83;
    private bool directBrowserSequenceScrollEnabled83=true;
    private string? directBrowserSourcePath83;
    private const string GeneralSessionHtmlAsset98="447264:1200";
    internal string? ClassicHtmlStateDirectory98 { get; set; }
    private IReadOnlyDictionary<TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid,
        TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.Installed>? directClassicHtmlAssets98;

    private TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.Installed? FindDirectClassicHtml98(string asset)
    {
        if (asset is "447264:100100" || directBrowserExtraAssets83.ContainsKey(asset)) return null;
        directClassicHtmlAssets98 ??= TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.ReadCatalogue(ClassicHtmlStateDirectory98);
        return TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.Select(directClassicHtmlAssets98.Values, asset);
    }

    private string DirectBrowserHtmlAsset98(JsonElement value, string key, string fallback="")
    {
        if (DirectBrowserFind83(value, key) is not { } field) return fallback;
        string identity = CompiledSessionProperties83.Scalar(field);
        return identity is "447264:100100" || directBrowserExtraAssets83.ContainsKey(identity) ? identity :
            TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.RuleIdentity(field, identity);
    }

    private Dictionary<string,string> DirectBrowserImagesForPage98(string asset, string file) =>
        FindDirectClassicHtml98(asset) is { } local ? local.Images(file) :
        directBrowserAssetImages83.GetValueOrDefault(asset,directBrowserImages83);

    private static string DirectBrowserPackageAssets98(string localRoot)
    {
        if(Directory.GetParent(localRoot) is not { } parent)return localRoot;
        // Published sessions keep the Browser bank in an installed Surveyor context.
        if(parent.Name.Equals("surveyor-contexts",StringComparison.OrdinalIgnoreCase)&&parent.Parent is { } package)
            return package.FullName;
        return Path.GetFileName(Path.TrimEndingDirectorySeparator(localRoot)).Equals("local",StringComparison.OrdinalIgnoreCase)
            ?parent.FullName:localRoot;
    }

    private void RegisterDirectHtmlAsset98(string asset,JsonElement source)
    {
        var images=source.GetProperty("images").EnumerateObject()
            .ToDictionary(item=>item.Name,item=>item.Value.GetString()!,StringComparer.Ordinal);
        directBrowserExtraAssets83.Add(asset,source.Clone());
        directBrowserAssetImages83.Add(asset,images);
    }
    public string? DirectBrowserSourceSha25683 {get;private set;}
    public long DirectBrowserAuthoredRepairs83 {get;private set;}

    private void ConfigureDirectSessionBrowser83(string localRoot)
    {
        string path=Path.GetFullPath(Path.Combine(localRoot,"backend","session-browser83.json"));
        if(string.Equals(directBrowserSourcePath83,path,StringComparison.OrdinalIgnoreCase))return;
        byte[] raw=File.ReadAllBytes(path);
        string supplement=Path.Combine(localRoot,"backend","direct-session-html83.json");
        byte[] additional=File.Exists(supplement)?File.ReadAllBytes(supplement):[];
        string sourceSha=Convert.ToHexString(SHA256.HashData(raw.Concat(additional).ToArray())).ToLowerInvariant();
        if(DirectBrowserSourceSha25683 is{} admitted)
        {
            // assets/backend and assets/local/backend are compatibility aliases.
            // Rebinding the same source for a checkpoint must retain live pages,
            // sequence cursors, flags and completion ownership.
            if(sourceSha!=admitted)throw new InvalidDataException("Original session Browser source changed while its live owners exist.");
            directBrowserSourcePath83=path;return;
        }
        using var doc=JsonDocument.Parse(raw);var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="original-session-browser-assets83/1")
            throw new InvalidDataException("Unknown original session Browser source.");
        directBrowserPages83.Clear();directBrowserStrings83.Clear();
        foreach(var page in root.GetProperty("pages").EnumerateObject())directBrowserPages83.Add(page.Name,page.Value.GetString()!);
        var asset=root.GetProperty("assets").GetProperty("447264:100100:0");
        foreach(var value in asset.GetProperty("config").GetProperty("string-table").EnumerateObject())
            directBrowserStrings83.Add(value.Name,value.Value.GetString()!);
        directBrowserImages83=root.GetProperty("images").EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetString()!,StringComparer.Ordinal);
        directBrowserExtraAssets83.Clear();directBrowserAssetImages83.Clear();
        if(additional.Length>0)
        {
            using var extra=JsonDocument.Parse(additional);
            if(extra.RootElement.GetProperty("schema").GetString()!="original-direct-session-html83/1")throw new InvalidDataException("Unknown supplemental original HTML source.");
            foreach(var row in extra.RootElement.GetProperty("assets").EnumerateObject())
                RegisterDirectHtmlAsset98(row.Name,row.Value);
        }
        SessionHtmlImageCatalog89.JoinOriginalProviders(localRoot,directBrowserImages83,directBrowserAssetImages83);
        string assetsRoot=DirectBrowserPackageAssets98(localRoot);
        string general=Path.Combine(assetsRoot,"ui","profile-rules","session-general-html98.json");
        if(File.Exists(general)&&!directBrowserExtraAssets83.ContainsKey(GeneralSessionHtmlAsset98))
        {
            using var source=JsonDocument.Parse(File.ReadAllBytes(general));
            var entry=source.RootElement;
            if(entry.GetProperty("schema").GetString()!="original-general-session-html98/1"||
                entry.GetProperty("identity").GetString()!=GeneralSessionHtmlAsset98||entry.GetProperty("version").GetInt32()!=1)
                throw new InvalidDataException("Unknown General Purpose Session HTML asset.");
            RegisterDirectHtmlAsset98(GeneralSessionHtmlAsset98,entry);
        }
        directBrowserAssetImages83[ObjectiveLibrary98] = MessagePopupIcon98.Load(assetsRoot)
            .ToDictionary(i => i.BrowserKey,i => i.Image,StringComparer.Ordinal);
        if(directBrowserAssetImages83.TryGetValue("-18:1263",out var popupImages))
            foreach(var icon in MessagePopupIcon98.Load(assetsRoot))popupImages[icon.BrowserKey]=icon.Image;
        DirectBrowserSourceSha25683=sourceSha;directBrowserSourcePath83=path;
    }

    private static JsonElement? DirectBrowserFind83(JsonElement value,string key)
    {
        if(value.ValueKind!=JsonValueKind.Object)return null;
        if(value.TryGetProperty(key,out var exact))return exact;
        foreach(var child in value.EnumerateObject())
            if(child.Value.ValueKind==JsonValueKind.Object&&DirectBrowserFind83(child.Value,key)is{}found)return found;
        return null;
    }
    private static string DirectBrowserText83(JsonElement value,string key,string fallback="")=>
        DirectBrowserFind83(value,key)is{}found?CompiledSessionProperties83.Scalar(found):fallback;
    private static int DirectBrowserNumber83(JsonElement value,string key,int fallback=0)=>
        DirectBrowserFind83(value,key)is{}found&&double.TryParse(CompiledSessionProperties83.Scalar(found),
            System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double number)?checked((int)number):fallback;

    public string ResolveDirectAuthoredHtml83(string asset,string file,IReadOnlyDictionary<int,string>? parameters=null)=>RenderDirectPage83(file,parameters,asset);
    private string DirectBrowserString83(string asset,string key)
    {
        if(asset=="447264:100100"&&directBrowserStrings83.TryGetValue(key,out var text))return text;
        if(FindDirectClassicHtml98(asset) is { } local && local.Source.Strings.TryGetValue(key, out var localText)) return localText;
        if(directBrowserExtraAssets83.TryGetValue(asset,out var row)&&row.GetProperty("config").TryGetProperty("string-table",out var strings)&&strings.TryGetProperty(key,out var value))return value.GetString()!;
        throw new InvalidDataException("Original session string is absent: "+asset+"/"+key);
    }
    // Original HTML consumer4a7300, unlike the GS StringTable endpoint:
    // absent/empty localized text takes4a79d0 ->1529b0 and copies the exact
    // original token. Never borrow another asset's text or return a blank.
    private string DirectBrowserFontLocale89(string asset,string key)
    {
        string? translated=null;
        if(asset=="447264:100100")directBrowserStrings83.TryGetValue(key,out translated);
        else if(FindDirectClassicHtml98(asset) is { } local) local.Source.Strings.TryGetValue(key,out translated);
        else if(directBrowserExtraAssets83.TryGetValue(asset,out var row))
        {
            if(row.GetProperty("config").TryGetProperty("string-table",out var strings)&&strings.TryGetProperty(key,out var value))
                translated=value.GetString();
        }
        else throw new InvalidDataException("Original session HTML locale asset is absent: "+asset);
        return string.IsNullOrEmpty(translated)?key:translated;
    }

    private string RenderDirectPage83(string file,IReadOnlyDictionary<int,string>? parameters=null,string asset="447264:100100")
    {
        string? source=null;
        if(asset=="447264:100100")directBrowserPages83.TryGetValue(file,out source);
        else if(directBrowserExtraAssets83.TryGetValue(asset,out var extra)&&extra.GetProperty("pages").TryGetProperty(file,out var page))source=page.GetString();
        if(FindDirectClassicHtml98(asset) is { } local)
            source = local.Page(file);
        else if(Path.GetFileName(file)!=file)
            source = null;
        if(source is null)
            throw new InvalidDataException("Original session HTML page is absent: "+file);
        string rendered=Regex.Replace(source,@"<font\s+locale\s*=\s*['"" ]*generic['"" ]*\s*>(.*?)</font>",m=>
            DirectBrowserFontLocale89(asset,m.Groups[1].Value.Trim()),RegexOptions.IgnoreCase|RegexOptions.Singleline);
        if(parameters is not null)rendered=Regex.Replace(rendered,@"\$(\d+)",m=>parameters.TryGetValue(int.Parse(m.Groups[1].Value),out var text)?text:m.Value);
        return Regex.Replace(rendered,@"(src|mouseover)\s*=\s*(['""])(.*?)\2",m=>m.Groups[1].Value+"="+m.Groups[2].Value+m.Groups[3].Value.Replace('\\','/')+m.Groups[2].Value,RegexOptions.IgnoreCase);
    }

    /// <summary>Publish an actual resolved original page. The browser owns identity,
    /// admissible source links, close and button events; drawing remains the window's job.</summary>
    public int OpenDirectSessionBrowser83(string asset,string file,string html,int[] rect,int style,int[] buttons,
        bool closeEnabled=true,bool scrollEnabled=true,string? checkpoint=null,string owner="DisplayHTMLPagesLib",bool fitHeight=false)
    {
        if(!IsInProcess83||rect.Length!=4||rect[2]<=rect[0]||rect[3]<=rect[1]||buttons.Length!=2||
            string.IsNullOrWhiteSpace(asset)||string.IsNullOrWhiteSpace(file)||string.IsNullOrWhiteSpace(owner))
            throw new InvalidDataException("Invalid direct original Browser publication.");
        int id=checked(++directBrowserNextId83);
        directBrowsers83.Add(id,new(){Checkpoint=checkpoint,View=new(id,true,rect.ToArray(),"",style,buttons.ToArray(),
            closeEnabled,scrollEnabled,null,fitHeight,0,1,asset,file,html,DirectBrowserImagesForPage98(asset,file),owner)});
        if(checkpoint is not null)directBrowserCompletions83.Remove(checkpoint);
        PublishDirectSessionBrowsers83();return id;
    }
    private void PublishDirectSessionBrowsers83()=>SessionBrowsers83=directBrowsers83.Values.Select(x=>x.View).OrderBy(x=>x.Id).ToArray();
    private void ChangeDirectBrowser83(int id,Func<SourceSessionBrowser83,SourceSessionBrowser83> change)
    {var browser=directBrowsers83[id];browser.View=change(browser.View)with{Version=browser.View.Version+1};PublishDirectSessionBrowsers83();}
    private void CloseDirectBrowser83(int id)
    {
        var row=directBrowsers83[id];row.Timed=null;ChangeDirectBrowser83(id,v=>v with{Visible=false});
        ObserveInProcessScheduleClose83(id);
        if(row.Checkpoint is{}key)directBrowserCompletions83.Add(key);
        compiledSessions83?.Deliver(new(0,0,0,"Browser-Closed",id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }
    internal string? ObserveDirectBrowserCheckpoint83(string key)=>directBrowserCompletions83.Contains(key)?"complete":
        directBrowsers83.Values.Any(b=>b.Checkpoint==key)?"waiting":null;

    private void RefreshDirectSequence83()
    {
        if(directBrowserSequenceId83 is not{}id||directBrowserSequence83.Length==0)return;
        directBrowserPageIndex83=Math.Clamp(directBrowserPageIndex83,0,directBrowserSequence83.Length-1);
        string file=directBrowserSequence83[directBrowserPageIndex83],asset=directBrowserSequenceAssets83[directBrowserPageIndex83];
        directBrowserHighestVisited83=Math.Max(directBrowserHighestVisited83,directBrowserPageIndex83);
        int left=directBrowserPageIndex83==0?2:1,right=directBrowserPageIndex83==directBrowserSequence83.Length-1?5:3;
        int flags=directBrowserPageFlags83.GetValueOrDefault(Path.GetFileNameWithoutExtension(file));
        if(directBrowserPageIndex83==directBrowserHighestVisited83)
        {if((flags&2)!=0)right=4;else if((flags&1)!=0)right=5;}
        // Original UpdateSequenceBrowser explicitly empties all three obsolete
        // inline-navigation params and uses the native button overlay instead.
        var parameters=new Dictionary<int,string>{[0]="",[1]="",[2]=""};
        ChangeDirectBrowser83(id,v=>v with{Asset=asset,Images=DirectBrowserImagesForPage98(asset,file),
            File=file,Html=RenderDirectPage83(file,parameters,asset),Buttons=[left,right],ScrollEnabled=(flags&4)==0&&directBrowserSequenceScrollEnabled83,ScrollRevision=v.ScrollRevision+1});
        uint actor=AdmitInProcessServiceActor83("script-library:-18:1245:0","DisplayHTMLPagesLib","ef70ebd10cf86a1af12e7215f235b7286bab7cbdd3f827d54101f544b85bac85");
        if(!(NativePostedRouter??throw new InvalidOperationException("Original page sequence has no actual posted queue.")).Post(actor,0,"DisplayHTMLPagesRule",Path.GetFileNameWithoutExtension(file),0))
            throw new InvalidOperationException("Original page-open broadcast was refused.");
    }
    private void DirectPageOperation83(string operation)
    {
        if(directBrowserSequenceId83 is not{}id)throw new InvalidOperationException("No authored sequence browser exists.");
        switch(operation)
        {
            case "prev":directBrowserPageIndex83--;break;
            case "next":case "done":directBrowserPageIndex83++;break;
            case "first":directBrowserPageIndex83=0;break;
            case "last":directBrowserPageIndex83=directBrowserSequence83.Length-1;break;
            case "hide":case "close":CloseDirectBrowser83(id);return;
            case "show":ChangeDirectBrowser83(id,v=>v with{Visible=true});break;
            case "refresh":break;
            default:throw new InvalidDataException("Unknown original page operation: "+operation);
        }
        RefreshDirectSequence83();
    }

    internal static bool UsesSessionMessage83(string className) => className == "MessagePopupRule";

    public CompiledSessionEffectResult83 ApplyDirectAuthoredBrowser83(CompiledSessionEffectRequest83 request)
    {
        var p=request.Properties;
        if(UsesSessionMessage83(request.ClassName))
        {
            // Original MessagePopupRule::CreateBrowser keeps its current Browser
            // until OnBrowserClosed clears that exact source identity. Resuming
            // the same owner must not create two windows sharing one checkpoint.
            string checkpoint="authored-browser:"+request.SessionId+":"+request.RuleIndex;
            var existing=directBrowsers83.Values.FirstOrDefault(b=>b.Checkpoint==checkpoint&&b.View.Owner=="MessagePopupRule"&&b.View.Visible);
            if(existing is not null)return new(true,AwaitCheckpoint:existing.Checkpoint);
            int popupMode=checked((int)CompiledSessionProperties83.Number(p,"mode",-1));
            if(popupMode==-1)
            {
                var legacy=new Surveyor.EditorIntegration.SurveyorMessagePopup98(p);
                popupMode=legacy.Mode;
                p=legacy.Save();
            }
            // Exact shipped Express Passenger rule141 has mode1/index but no
            // page asset. Its authored warning_doors token is present in the
            // original HTML asset. Preserve that source defect in the receipt
            // and make this one rule usable through its intended text payload.
            if(request.SessionId=="61119-100001"&&request.RuleIndex==141&&popupMode==1&&
                CompiledSessionProperties83.Find(p,"html-page-asset")is null&&
                CompiledSessionProperties83.Text(p,"html-page-name")=="index"&&
                CompiledSessionProperties83.Text(p,"html-text-asset")=="61119:600001"&&
                CompiledSessionProperties83.Text(p,"html-text-name")=="warning_doors")
            {popupMode=2;DirectBrowserAuthoredRepairs83++;}
            string asset,page,html;int width=400,height;
            if(popupMode==1)
            {
                asset=DirectBrowserHtmlAsset98(p,"html-page-asset");page=CompiledSessionProperties83.Text(p,"html-page-name","index")+".html";
                html=RenderDirectPage83(page,null,asset);height=350;
            }
            else if(popupMode==2)
            {
                string textAsset=DirectBrowserHtmlAsset98(p,"html-text-asset");
                string text=DirectBrowserString83(textAsset,CompiledSessionProperties83.Text(p,"html-text-name"));
                asset="-18:1263";page="msgbox.html";html=RenderDirectPage83(page,new Dictionary<int,string>{[0]="",[1]=text},asset);height=130;
            }
            else
            {
                asset="-18:1263";page="msgbox.html";height=130;
                string icon, text;
                if(popupMode==0)
                {
                    icon="";
                    if(CompiledSessionProperties83.Find(p,"session-icon-asset") is { ValueKind: JsonValueKind.Object } identity&&
                        identity.TryGetProperty("kuid",out var kuid)&&identity.TryGetProperty("version",out var version))
                    {
                        string key=MessagePopupIcon98.BrowserKeyFor(kuid.GetString()!,version.GetInt32());
                        if(directBrowserAssetImages83.TryGetValue(asset,out var images)&&images.ContainsKey(key))
                            icon=$"<img width=64 height=64 kuid='{key}'>";
                    }
                    text=compiledSessions83?.Sessions.TryGetValue(request.SessionId,out var session)==true
                        ?session.Entry.MessagePopupText98??"":"";
                }
                else
                {
                    icon="<img src=error.tga>";
                    text="Error: Message popup has invalid mode set";
                }
                html=RenderDirectPage83(page,new Dictionary<int,string>{[0]=icon,[1]=text},asset);
            }
            OpenDirectSessionBrowser83(asset,page,html,[96,112,96+width,112+height],0,[0,5],checkpoint:checkpoint,owner:"MessagePopupRule",fitHeight:true);
            compiledSessionsBaseCalls83++;return new(true,AwaitCheckpoint:checkpoint);
        }
        if(request.ClassName=="DisplayHTMLPages")
        {
            var pages=DirectBrowserFind83(p,"pagelist/")??throw new InvalidDataException("Missing authored page list.");
            var items=DirectBrowserFind83(pages,"genericlisthandler.listitems")??throw new InvalidDataException("Missing source page rows.");
            var ordered=items.EnumerateObject().Where(x=>int.TryParse(x.Name,out _)).OrderBy(x=>int.Parse(x.Name)).ToArray();
            directBrowserSequence83=ordered.Select(x=>DirectBrowserText83(x.Value,"htmlpagelistitem.pagename")+".html").ToArray();
            directBrowserSequenceAssets83=ordered.Select(x=>DirectBrowserHtmlAsset98(x.Value,"htmlpagelistitem.htmlasset","447264:100100")).ToArray();
            if(directBrowserSequence83.Length==0)return new(true);
            for(int i=0;i<directBrowserSequence83.Length;i++)_=RenderDirectPage83(directBrowserSequence83[i],null,directBrowserSequenceAssets83[i]);
            directBrowserPageIndex83=0;directBrowserHighestVisited83=0;directBrowserPageFlags83.Clear();directBrowserSequenceScrollEnabled83=true;
            if(directBrowserSequenceId83 is{}previous)directBrowsers83.Remove(previous);
            directBrowserSequenceId83=OpenDirectSessionBrowser83(directBrowserSequenceAssets83[0],directBrowserSequence83[0],RenderDirectPage83(directBrowserSequence83[0],null,directBrowserSequenceAssets83[0]),
                [46,83,574,507],0,[2,4]);
            var flags=DirectBrowserFind83(p,"paramcheck/");
            if(flags is{}f&&DirectBrowserFind83(f,"checklistgrouphandler.items")is{}settings)
                foreach(var item in settings.EnumerateObject())
                {
                    string text=CompiledSessionProperties83.Scalar(item.Value);int slash=text.IndexOf('/');if(slash<0)continue;
                    bool selected=text[..slash]=="1";string key=text[(slash+1)..];int id=directBrowserSequenceId83.Value;
                    // Original DisplayHTMLPages::Pause emits only selected
                    // ChecklistGroup options. For close/scroll/visible it
                    // passes !GetSetting, not the stored selection value.
                    // Unselected options retain the library's true defaults.
                    if(!selected)continue;
                    if(key=="windowVisible")ChangeDirectBrowser83(id,v=>v with{Visible=false});
                    if(key=="enableClose")ChangeDirectBrowser83(id,v=>v with{CloseEnabled=false});
                    if(key=="enableScroll"){directBrowserSequenceScrollEnabled83=false;ChangeDirectBrowser83(id,v=>v with{ScrollEnabled=false});}
                    // The shipped SetBrowserParam accepts progressiveNav/
                    // and immediately returns true, without changing flags.
                    // Only actual SetPageFlags operations set per-page bits.
                }
            RefreshDirectSequence83();return new(true);
        }
        if(request.ClassName!="SetHTMLPagesRule")return new(false,Error:"Original page owner does not implement "+request.ClassName);
        int mode=DirectBrowserNumber83(p,"radiobuttongrouphandler.currentselection");
        if(mode==0)
        {
            var operation=ReadDirectBrowserHandler98(p,"pageoperation/item/")??throw new InvalidDataException("No source page operation.");
            int index=DirectBrowserNumber83(operation,"enumeratedpropertyhandler.itemindex",-1);
            var operations=DirectBrowserFind83(operation,"enumeratedpropertyhandler.itemslist");
            if(index<0||operations is not{}ops||!ops.TryGetProperty(index.ToString(),out var choice))throw new InvalidDataException("Invalid authored page operation.");
            DirectPageOperation83(CompiledSessionProperties83.Scalar(choice));return new(true);
        }
        if(mode==1)
        {
            var item=ReadDirectBrowserHandler98(p,"setpage/item/")??throw new InvalidDataException("Missing authored selected page.");
            string name=DirectBrowserText83(item,"0")+".html";int index=Array.IndexOf(directBrowserSequence83,name);
            if(index<0)throw new InvalidDataException("Selected page is outside the source sequence: "+name);
            directBrowserPageIndex83=index;RefreshDirectSequence83();return new(true);
        }
        if(mode==2)
        {
            if(directBrowserSequenceId83 is not{}id)throw new InvalidDataException("No source sequence to set parameters on.");
            var (close, scroll, visible)=ReadDirectBrowserParameters98(p);
            if(scroll.HasValue)directBrowserSequenceScrollEnabled83=scroll.Value;
            ChangeDirectBrowser83(id,view=>view with
            {
                CloseEnabled=close ?? view.CloseEnabled,
                ScrollEnabled=scroll ?? view.ScrollEnabled,
                Visible=visible ?? view.Visible
            });
            return new(true);
        }
        if(mode==3)return ApplyDirectPageFlags83(p);
        if(mode==4)
        {
            var item=ReadDirectBrowserHandler98(p,"msgboxhtml/item/")??throw new InvalidDataException("Missing source message-box asset.");
            string asset=DirectBrowserHtmlAsset98(item,"htmlmessageassetitem.htmlasset",DirectBrowserHtmlAsset98(item,"htmlpagelistitem.htmlasset","447264:100100"));
            string page=DirectBrowserText83(item,"htmlmessageassetitem.pagename",DirectBrowserText83(item,"htmlpagelistitem.pagename"))+".html";
            OpenDirectSessionBrowser83(asset,page,RenderDirectPage83(page,null,asset),[66,87,566,437],1,[0,5]);return new(true);
        }
        if(mode==5)
        {
            var item=ReadDirectBrowserHandler98(p,"msgboxtext/item/")??throw new InvalidDataException("Missing source text message asset.");
            string asset=DirectBrowserHtmlAsset98(item,"htmlpagelistitem.htmlasset"),token=DirectBrowserText83(item,"htmlpagelistitem.pagename");
            string html=RenderDirectPage83("default_msgbox.html",new Dictionary<int,string>{[0]=DirectBrowserString83(asset,token)},"-18:1245");
            OpenDirectSessionBrowser83("-18:1245","default_msgbox.html",html,[66,87,566,187],1,[0,5],scrollEnabled:false,fitHeight:true);return new(true);
        }
        return new(false,Error:"Unknown original SetHTMLPagesRule operation, mode "+mode);
    }
    internal static (bool? Close,bool? Scroll,bool? Visible) ReadDirectBrowserParameters98(JsonElement properties)
    {
        const string key="browserparam/item/";
        var parameters=ReadDirectBrowserHandler98(properties,key);
        if(parameters is not { } group)throw new InvalidDataException("Missing original browser parameters.");

        bool? Read(string field,string legacy)
        {
            var setting=DirectBrowserFind83(group,key+field+"/")??DirectBrowserFind83(group,legacy+"/");
            return setting is { } value ? DirectBrowserNumber83(value,"genericboolhandler.boolvalue")!=0 : null;
        }
        return (Read("close","enableClose"),Read("scroll","enableScroll"),Read("visible","windowVisible"));
    }

    private static JsonElement? ReadDirectBrowserHandler98(JsonElement properties,string key)
        => properties.TryGetProperty("checklistgrouphandler.subhandlers",out var subhandlers)&&
            subhandlers.TryGetProperty(key,out var actual) ? actual : DirectBrowserFind83(properties,key);

    private Dictionary<string,int> directBrowserPageFlags83=new(StringComparer.Ordinal);
    private CompiledSessionEffectResult83 ApplyDirectPageFlags83(JsonElement properties)
    {
        var name=ReadDirectBrowserHandler98(properties,"pageflags/item/")??throw new InvalidDataException("Missing source page flags.");
        string page=DirectBrowserText83(name,"0");
        var flagOwner=DirectBrowserFind83(name,"pageflags/item/setting/")??name;
        var flags=DirectBrowserFind83(flagOwner,"checklistpropertyhandler.items");int value=0;
        if(flags is{}items)foreach(var item in items.EnumerateObject())
        {string text=CompiledSessionProperties83.Scalar(item.Value);if(!text.StartsWith("1/",StringComparison.Ordinal))continue;
         value|=text[2..] switch{"doneclose"=>1,"noclose"=>2,"noscroll"=>4,_=>0};}
        directBrowserPageFlags83[page]=value;
        if(directBrowserSequenceId83 is{}id&&Path.GetFileNameWithoutExtension(directBrowsers83[id].View.File)==page)RefreshDirectSequence83();
        return new(true);
    }

    internal object HandleInProcessSessionBrowser83(JsonElement request)
    {
        string operation=request.GetProperty("operation").GetString()??"";
        if(operation=="snapshot")return new{sessionBrowsers83=SessionBrowsers83};
        if(operation=="viewport")return new{sessionBrowsers83=SessionBrowsers83}; // Native display comes from SetDriverTickerSelection83.
        if(operation=="toggle-help")
        {if(directBrowserSequenceId83 is not{}sequence)throw new InvalidOperationException("This session has no original help owner.");ChangeDirectBrowser83(sequence,v=>v with{Visible=!v.Visible});return new{sessionBrowsers83=SessionBrowsers83};}
        int id=request.GetProperty("browser").GetInt32();
        if(!directBrowsers83.TryGetValue(id,out var browser)||!browser.View.Visible)throw new InvalidDataException("Browser is not an actual visible source window.");
        string value=request.TryGetProperty("value",out var encoded)?encoded.GetString()??"":"";
        if(operation=="close")
        {
            if (!browser.View.CloseEnabled) throw new InvalidOperationException("Source Browser close is disabled.");
            if (browser.View.Owner == SessionModeRules98.ControlClass) CompleteControlMode98(id, dcc: true, useDefault: true);
            else CloseDirectBrowser83(id);
        }
        else if(operation=="button")
        {
            int[] buttons=browser.View.Buttons;
            if(value=="ok"&&buttons.Contains(5))CloseDirectBrowser83(id);
            else if(value=="cancel"&&buttons.Contains(7))CloseDirectBrowser83(id);
            else if(value=="left-arrow"&&buttons[0]==1&&directBrowserSequenceId83==id)DirectPageOperation83("prev");
            else if(value=="right-arrow"&&buttons[1]==3&&directBrowserSequenceId83==id)DirectPageOperation83("next");
            else throw new InvalidDataException("Button is not enabled by the actual original Browser overlay.");
        }
        else if(operation=="url")
        {
            bool present=Regex.Matches(browser.View.Html,@"<a\b[^>]*?(?<![\w-])href\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))",RegexOptions.IgnoreCase|RegexOptions.Singleline)
                .Any(m=>(m.Groups[1].Success?m.Groups[1].Value:m.Groups[2].Success?m.Groups[2].Value:m.Groups[3].Value)==value);
            if(!present)throw new InvalidDataException("URL is absent from the actual rendered original page.");
            if (browser.View.Owner == SessionModeRules98.ControlClass && (value is "live://DCC" or "live://Cabin"))
                CompleteControlMode98(id, dcc: value == "live://DCC", useDefault: false);
            else if(ApplyTrainInspectorUrl98(id,value)){}
            else if(ApplyInProcessScheduleUrl83(id,value)){}
            else if(value=="live://pages/messagebox/done")CloseDirectBrowser83(id);
            else if(value.StartsWith("live://pages/",StringComparison.Ordinal)&&directBrowserSequenceId83==id)DirectPageOperation83(value[13..]);
            else throw new InvalidDataException("No original owner for this Browser URL: "+value);
            PostBrowserUrl98(value);
        }
        else throw new InvalidDataException("Unknown original Browser operation: "+operation);
        return new{sessionBrowsers83=SessionBrowsers83};
    }
}
