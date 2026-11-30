using System.Net;
using System.Text.RegularExpressions;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private SourceVehicleDetails78? _vehicleDetails78;
    private float _vehicleDetailsScroll78,_vehicleDetailsHeight78;
    private Vector2 _vehicleDetailsOffset78,_vehicleDetailsPress78,_vehicleDetailsPressOffset78;
    private float _vehicleDetailsPressScroll78;
    private bool _vehicleDetailsGesture78,_vehicleDetailsMoved78,_vehicleDetailsMoveWindow78;
    private string _lastDetailsApplicationDiagnostic78="";
    private readonly List<DetailsPaint78> _vehicleDetailsPaint78=[];
    private sealed record DetailsPaint78(float X,float Y,float W,float H,string Text,string? Link,
        string? Image,Vector4 Ink,uint Flags,bool Rectangle=false);
    private sealed class DetailsNode78(string tag,string text="")
    {public string Tag=tag,Text=text;public Dictionary<string,string> Attributes=new(StringComparer.OrdinalIgnoreCase);public List<DetailsNode78> Children=[];}
    private readonly record struct DetailsStyle78(Vector4 Ink,uint Flags,string? Link=null);

    private void OpenSourceVehicleDetails78(string vehicleKey)
    {
        string? error=null;
        if(_gslHost is not{Available:true}host||!host.VehicleDetails78(vehicleKey,"open",out var page,out error)||page is null)
        {PlayerMessage(error??"The vehicle details could not be opened.");return;}
        ApplyTrainControls();_vehicleDetails78=page;_vehicleDetailsScroll78=0;_vehicleDetailsOffset78=Vector2.Zero;
        _vehicleDetailsGesture78=false;
    }
    private void CloseSourceVehicleDetails78()
    {
        if(_vehicleDetails78 is{}page){_gslHost?.VehicleDetails78(page.Vehicle,"close",out _,out _);ApplyTrainControls();}
        ResetSourceVehicleDetails78();
    }
    private void ResetSourceVehicleDetails78()
    {_vehicleDetails78=null;_vehicleDetailsPaint78.Clear();_vehicleDetailsGesture78=false;}
    private void ActivateVehicleDetailsLink78(string url)
    {
        if(_vehicleDetails78 is not{}current)return;string? error=null;
        if(_gslHost is{Available:true}host&&host.VehicleDetails78(current.Vehicle,"click",out var page,out error,url)&&page is not null)
        {
            var target=_sim?.Trains.SingleOrDefault(t=>t.Vehicles.Any(c=>c.SourceKey==current.Vehicle));
            bool? before=target?.Headlight;ApplyTrainControls();
            _lastDetailsApplicationDiagnostic78=System.Text.Json.JsonSerializer.Serialize(new{url,before,after=target?.Headlight,
                host.LastDetailsReplyDiagnostic78,parsed=host.LastControlParseDiagnostic78});
            _vehicleDetails78=page;_sessionDirty|=page.Changed;
        }
        else{PlayerMessage(error??"The vehicle details changed.");ResetSourceVehicleDetails78();}
    }
    private (float X,float Y,float W,float H,float D) VehicleDetailsBounds78()
    {
        float d=DriverDp;var r=_vehicleDetails78!.Rect;
        // Original Browser.SetWindowRect is CLIENT LTRB, as in Commodity.
        return(r[0]*d+_vehicleDetailsOffset78.X,r[1]*d+_vehicleDetailsOffset78.Y,
            (r[2]-r[0])*d,(r[3]-r[1])*d,d);
    }
    private static DetailsNode78 ParseDetailsHtml78(string html)
    {
        var root=new DetailsNode78("body");var stack=new Stack<DetailsNode78>();stack.Push(root);
        foreach(Match token in Regex.Matches(html,"<(?:\"[^\"]*\"|'[^']*'|[^'\">])*>|[^<]+",RegexOptions.Singleline))
        {
            string value=token.Value;
            if(value[0]!='<'){stack.Peek().Children.Add(new("text",WebUtility.HtmlDecode(value)));continue;}
            var tagMatch=Regex.Match(value,@"^<\s*(/?)\s*([a-zA-Z][\w-]*)");if(!tagMatch.Success)continue;
            string tag=tagMatch.Groups[2].Value.ToLowerInvariant();
            if(tagMatch.Groups[1].Value.Length>0)
            {if(stack.Any(n=>n.Tag==tag))while(stack.Count>1){var n=stack.Pop();if(n.Tag==tag)break;}continue;}
            var node=new DetailsNode78(tag);
            foreach(Match a in Regex.Matches(value,"([\\w-]+)\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)'|([^\\s>]+))"))
                node.Attributes[a.Groups[1].Value]=WebUtility.HtmlDecode(a.Groups[2].Success?a.Groups[2].Value:a.Groups[3].Success?a.Groups[3].Value:a.Groups[4].Value);
            stack.Peek().Children.Add(node);
            if(tag is not("img" or"br" or"hr")&&!value.EndsWith("/>",StringComparison.Ordinal))stack.Push(node);
        }
        return root;
    }
    private static float DetailsNumber78(DetailsNode78 n,string name,float fallback=0)
        =>n.Attributes.TryGetValue(name,out string? value)&&float.TryParse(value.TrimEnd('%'),System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,out float number)?number:fallback;
    private static Vector4 DetailsColor78(string text,Vector4 fallback)
    {
        text=text.TrimStart('#');if(text.Length is not(6 or 8)||!uint.TryParse(text,System.Globalization.NumberStyles.HexNumber,null,out uint value))return fallback;
        if(text.Length==6)value=(value<<8)|255;
        return new((value>>24)/255f,((value>>16)&255)/255f,((value>>8)&255)/255f,(value&255)/255f);
    }
    private DetailsStyle78 DetailsStyleFor78(DetailsNode78 n,DetailsStyle78 style)
    {
        if(_achievementsFormatting78&&n.Tag=="table")style=style with{Flags=style.Flags&~2u};
        if(n.Tag=="b")style=style with{Flags=style.Flags|1};
        if(n.Tag=="i")style=style with{Flags=style.Flags|4};
        if(n.Tag=="a"&&n.Attributes.TryGetValue("href",out string? link))style=style with{Link=link,Flags=style.Flags|2};
        if(n.Tag=="font"&&n.Attributes.TryGetValue("color",out string? color))style=style with{Ink=DetailsColor78(color,style.Ink)};
        return style;
    }
    private static float DetailsDimension78(DetailsNode78 n,string name,float available,float fallback=0)
        =>n.Attributes.TryGetValue(name,out string? value)?DetailsNumber78(n,name)*(value.EndsWith('%')?available/100:1):fallback;
    private static int DetailsWrapBreak78(IReadOnlyList<char> text)
    {
        // Original4aebf8 scans adjacent buffered glyphs before an incoming
        // character overflows. A following space or a preceding whitespace
        // marks a break; whether the space is emitted follows that exact pair.
        int split=0;
        for(int i=0;i+1<text.Count;i++)if(text[i+1]==' '||char.IsWhiteSpace(text[i]))split=i+1;
        return split==0?text.Count:split;
    }
    private float DetailsNatural78(DetailsNode78 n,DetailsStyle78 style,bool minimum=false,float available=260)
    {
        style=DetailsStyleFor78(n,style);
        if(n.Tag=="text")
        {
            // Native preferred pass is already bounded by remaining cell
            // width. Its minimum is one glyph, and its preferred endpoint
            // excludes trailing spaces before adding the one-pixel sentinel.
            if(minimum)return n.Text.Select(c=>_ui!.AndroidTextWidth(c.ToString(),1,style.Flags)).DefaultIfEmpty(0).Max();
            float longestText=0,pendingWidth=0;var pending=new List<char>();
            foreach(char c in n.Text)
            {
                float cw=_ui!.AndroidTextWidth(c.ToString(),1,style.Flags);
                if(pending.Count>0&&pendingWidth+cw>available)
                {
                    int split=DetailsWrapBreak78(pending);
                    longestText=Math.Max(longestText,_ui.AndroidTextWidth(new string(pending.Take(split).ToArray()),1,style.Flags));
                    pending.RemoveRange(0,split);while(pending.Count>0&&pending[0]==' ')pending.RemoveAt(0);
                    pendingWidth=_ui.AndroidTextWidth(new string(pending.ToArray()),1,style.Flags);
                }
                if(!_sessionBrowserFormatting83&&pending.Count==0&&char.IsWhiteSpace(c))continue;
                pending.Add(c);pendingWidth+=cw;
            }
            longestText=Math.Max(longestText,pendingWidth);return longestText>0?longestText+1:0;
        }
        if(n.Tag=="img")return DetailsNumber78(n,"width",64)+(minimum?0:1);
        if(n.Tag=="br")return 0;
        if(n.Tag=="table")
        {
            float inset=DetailsNumber78(n,"cellpadding",1)+DetailsNumber78(n,"cellspacing",1);
            float requested=DetailsDimension78(n,"width",available,available);
            float natural=0;
            foreach(var row in n.Children.Where(c=>c.Tag=="tr"))
            {
                float left=0;
                foreach(var cell in row.Children.Where(c=>c.Tag=="td"))
                    left+=minimum?DetailsNatural78(cell,style,true,requested)+2*inset:
                        Math.Max(DetailsNatural78(cell,style,false,_achievementsFormatting78&&cell.Attributes.ContainsKey("width")?DetailsDimension78(cell,"width",requested):Math.Max(0,requested-left-2*inset))+2*inset,
                            cell.Attributes.ContainsKey("width")?DetailsDimension78(cell,"width",requested)+4*inset:0);
                natural=Math.Max(natural,left);
            }
            return !minimum&&n.Attributes.ContainsKey("width")?Math.Max(requested,natural):_achievementsFormatting78&&!minimum?Math.Min(available,natural):natural;
        }
        float line=0,longest=0;
        foreach(var child in n.Children)
        {
            if(child.Tag is "br" or "p" or "table")
            {longest=Math.Max(longest,line);line=0;longest=Math.Max(longest,DetailsNatural78(child,style,minimum,available));}
            else if(minimum)longest=Math.Max(longest,DetailsNatural78(child,style,true,available));
            else line+=DetailsNatural78(child,style,false,available);
        }
        return Math.Max(longest,line);
    }
    private float LayoutDetailsNodes78(IEnumerable<DetailsNode78> nodes,float x,float y,float width,DetailsStyle78 style)
    {
        float left=x,top=y,line=0,pendingWidth=0;bool hasLine=false;
        var pending=new List<(char Character,DetailsStyle78 Style)>();
        void Emit(int count)
        {
            for(int i=0;i<count;i++)
            {
                var glyph=pending[i];float cw=_ui!.AndroidTextWidth(glyph.Character.ToString(),1,glyph.Style.Flags);
                _vehicleDetailsPaint78.Add(new(left,top,cw,16,glyph.Character.ToString(),glyph.Style.Link,null,glyph.Style.Ink,glyph.Style.Flags));left+=cw;hasLine=true;line=Math.Max(line,16);
            }
            pending.RemoveRange(0,count);pendingWidth=0;
            foreach(var glyph in pending)pendingWidth+=_ui!.AndroidTextWidth(glyph.Character.ToString(),1,glyph.Style.Flags);
        }
        void NewLine(bool force=false){Emit(pending.Count);if(hasLine||force){top+=MathF.Max(16,line);left=x;line=0;hasLine=false;}}
        void Text(string text,DetailsStyle78 ink)
        {
            foreach(char c in text)
            {
                float cw=_ui!.AndroidTextWidth(c.ToString(),1,ink.Flags);
                if((pending.Count>0||hasLine)&&left-x+pendingWidth+cw>width)
                {
                    Emit(DetailsWrapBreak78(pending.Select(g=>g.Character).ToArray()));
                    while(pending.Count>0&&pending[0].Character==' ')pending.RemoveAt(0);
                    top+=MathF.Max(16,line);left=x;line=0;hasLine=false;pendingWidth=0;
                    foreach(var glyph in pending)pendingWidth+=_ui.AndroidTextWidth(glyph.Character.ToString(),1,glyph.Style.Flags);
                }
                if(!_sessionBrowserFormatting83&&left==x&&pending.Count==0&&char.IsWhiteSpace(c))continue;
                pending.Add((c,ink));pendingWidth+=cw;
            }
        }
        void Visit(DetailsNode78 node,DetailsStyle78 inherited)
        {
            var current=DetailsStyleFor78(node,inherited);
            if(node.Tag=="text"){Text(node.Text,current);return;}
            if(node.Tag=="br"){NewLine(true);return;}
            if(node.Tag=="p")
            {NewLine();foreach(var child in node.Children)Visit(child,current);NewLine();return;}
            if(node.Tag=="table")
            {
                NewLine();top+=LayoutDetailsTable78(node,x,top,width,current);return;
            }
            if(node.Tag=="img")
            {
                Emit(pending.Count);
                float iw=DetailsNumber78(node,"width",64),ih=DetailsNumber78(node,"height",32);
                if(left>x&&left+iw>x+width)NewLine();
                node.Attributes.TryGetValue("kuid",out string? uid);node.Attributes.TryGetValue("src",out string? source);
                _vehicleDetailsPaint78.Add(new(left,top,iw,ih,"",current.Link,uid??source,current.Ink,current.Flags));left+=iw+(_achievementsFormatting78?0:1);line=Math.Max(line,ih);hasLine=true;return;
            }
            foreach(var child in node.Children)Visit(child,current);
        }
        foreach(var node in nodes)Visit(node,style);NewLine();return top-y;
    }
    private float LayoutDetailsTable78(DetailsNode78 table,float x,float y,float available,DetailsStyle78 style)
    {
        var rows=table.Children.Where(n=>n.Tag=="tr").ToArray();if(rows.Length==0)return 0;
        if(_achievementsFormatting78&&rows.Any(r=>r.Children.Any(c=>c.Tag=="td"&&DetailsNumber78(c,"colspan",1)>1)))
            return LayoutAchievementsSpanTable78(table,x,y,available,style);
        int columns=rows.Select(r=>r.Children.Count(c=>c.Tag=="td")).DefaultIfEmpty(1).Max();if(columns==0)return 0;
        // Original4b29e8 uses padding+spacing as the content inset; border is
        // not another geometry inset. Explicit cell width receives that inset
        // twice in its preferred pass (including percentages), then once more
        // when the cell's final preferred width is published. Keep that law.
        float spacing=DetailsNumber78(table,"cellspacing",1),inset=DetailsNumber78(table,"cellpadding",1)+spacing;
        float target=DetailsDimension78(table,"width",available,available);
        var preferred=new float[columns];var minimum=new float[columns];var fixedWidth=new bool[columns];
        foreach(var row in rows)
        {
            int i=0;float rowPreferred=0;foreach(var cell in row.Children.Where(c=>c.Tag=="td"))
            {
                float measured=Math.Max(DetailsNatural78(cell,style,false,_achievementsFormatting78&&cell.Attributes.ContainsKey("width")?DetailsDimension78(cell,"width",target):Math.Max(0,target-rowPreferred-2*inset))+2*inset,
                    cell.Attributes.ContainsKey("width")?DetailsDimension78(cell,"width",target)+4*inset:0);
                preferred[i]=Math.Max(preferred[i],measured);rowPreferred+=measured;
                minimum[i]=Math.Max(minimum[i],DetailsNatural78(cell,style,true,target)+2*inset);
                fixedWidth[i]|=cell.Attributes.ContainsKey("width");i++;
            }
        }
        if(!table.Attributes.ContainsKey("width"))target=Math.Min(target,preferred.Sum());
        target=Math.Max(target,minimum.Sum());
        float[] sizes=ExtraContentColumns78(target,preferred,minimum);
        // Original4b4394 spreads integer surplus across columns without an
        // authored width; if every column has one, all columns participate.
        int surplus=(int)(target-sizes.Sum());
        if(surplus>0)
        {
            int count=fixedWidth.Count(value=>!value);bool all=count==0;if(all)count=columns;
            int each=surplus/count,remainder=surplus%count;
            for(int i=0;i<columns;i++)if(all||!fixedWidth[i])sizes[i]+=each+(remainder-->0?1:0);
        }
        int tableFirst=_vehicleDetailsPaint78.Count;float top=y;
        foreach(var row in rows)
        {
            float left=x;float rowHeight=DetailsNumber78(row,"height");int i=0;
            var cells=new List<(DetailsNode78 Node,float Left,float Width,float Height,List<DetailsPaint78> Paint)>();
            foreach(var cell in row.Children.Where(c=>c.Tag=="td"))
            {
                // Native4b29e8 retains each cell's preferred content endpoint
                // during measurement and clamps its final text layout to that
                // endpoint even when4b4394 assigns a wider table column.
                float contentWidth=Math.Max(1,sizes[i]-2*inset);
                if(_achievementsFormatting78)contentWidth=Math.Min(contentWidth,Math.Max(1,DetailsNatural78(cell,style,false,contentWidth)+2*inset));
                int first=_vehicleDetailsPaint78.Count;float height=LayoutDetailsNodes78(cell.Children,left+inset,top+inset,contentWidth,style);
                var paint=_vehicleDetailsPaint78.GetRange(first,_vehicleDetailsPaint78.Count-first);_vehicleDetailsPaint78.RemoveRange(first,paint.Count);
                cells.Add((cell,left,sizes[i],height,paint));rowHeight=Math.Max(rowHeight,height+2*inset);left+=sizes[i];i++;
            }
            foreach(var cell in cells)
            {
                if(_achievementsAwardFormatting78&&cell.Node.Attributes.GetValueOrDefault("align")=="center")
                    foreach(var line in cell.Paint.Where(p=>!p.Rectangle&&p.Image is null).GroupBy(p=>p.Y))
                    {
                        float first=line.Min(p=>p.X),advance=line.Max(p=>p.X+p.W)-first;
                        float shift=cell.Left+MathF.Floor((cell.Width-2*inset-advance-1)/2)-first;
                        foreach(var run in line.ToArray()){int index=cell.Paint.IndexOf(run);cell.Paint[index]=run with{X=run.X+shift};}
                    }
                string? background=cell.Node.Attributes.GetValueOrDefault("bgcolor")??row.Attributes.GetValueOrDefault("bgcolor");
                if(background is not null)_vehicleDetailsPaint78.Add(new(cell.Left+spacing,top+spacing,Math.Max(0,cell.Width-2*spacing),Math.Max(0,rowHeight-2*spacing),"",null,null,DetailsColor78(background,Vector4.Zero),0,true));
                // Original4b29e8 reads horizontal align, but does not consume
                // valign. The source loaded-cargo cell remains top aligned.
                _vehicleDetailsPaint78.AddRange(cell.Paint);
            }
            top+=rowHeight;
        }
        if(table.Attributes.TryGetValue("bgcolor",out var tableColor))_vehicleDetailsPaint78.Insert(tableFirst,new(x,y,sizes.Sum(),top-y,"",null,null,DetailsColor78(tableColor,Vector4.Zero),0,true));
        if(_achievementsFormatting78&&style.Link is not null)
            _vehicleDetailsPaint78.Add(new(x,y,sizes.Sum(),top-y,"",style.Link,null,Vector4.Zero,style.Flags,true));
        return top-y; // Source table height attribute is not a row height.
    }
    private void RebuildVehicleDetails78()
    {
        if(_vehicleDetails78 is not{}page||_ui is null)return;
        _vehicleDetailsPaint78.Clear();var root=ParseDetailsHtml78(page.Html);
        _vehicleDetailsHeight78=LayoutDetailsNodes78(root.Children,0,0,page.Rect[2]-page.Rect[0],new(Vector4.One,0x80));
        _vehicleDetailsScroll78=Math.Clamp(_vehicleDetailsScroll78,0,Math.Max(0,_vehicleDetailsHeight78-(page.Rect[3]-page.Rect[1])));
    }
    private string VehicleDetailsImage78(string key)
    {
        if(_vehicleDetails78 is{}page&&page.Images.TryGetValue(key,out string? image)&&image.EndsWith(".png",StringComparison.OrdinalIgnoreCase))return image;
        throw new InvalidOperationException("Source Details image has no resolved original bitmap: "+key);
    }
    private void LayoutSourceVehicleDetails78(float w,float h)
    {
        if(_vehicleDetails78 is null||_shellState is not(ShellStateKind.Driver or ShellStateKind.Paused)||_shellSettingsOpen||DriverConfirmOpen||_driverSaveNameOpen)return;
        RebuildVehicleDetails78();var b=VehicleDetailsBounds78();float d=b.D;
        AddControl(new UiControl{Id="vehicle-details78-body",Text="",X=b.X,Y=b.Y,W=b.W,H=b.H,HitOnly=true});
        // Original NewBrowser/SetWindowRect outer-client insets36/47/41/45.
        // The transient desktop drag handle occupies that header; drag policy
        // is a desktop input adapter, separate from the native frame packet.
        AddControl(new UiControl{Id="vehicle-details78-title",Text="",X=b.X-36*d,Y=b.Y-47*d,W=b.W+77*d,H=47*d,HitOnly=true});
        AddControl(new UiControl{Id="vehicle-details78-close",Text="Close",X=b.X+b.W+7*d,Y=b.Y-44*d,W=24*d,H=25*d,HitOnly=true,OnClick=CloseSourceVehicleDetails78});
        for(int i=0;i<_vehicleDetailsPaint78.Count;i++)
        {
            var run=_vehicleDetailsPaint78[i];if(run.Link is not{}link)continue;
            float yy=b.Y+(run.Y-_vehicleDetailsScroll78)*d,top=Math.Max(b.Y,yy),bottom=Math.Min(b.Y+b.H,yy+run.H*d);
            if(bottom<=top)continue;
            AddControl(new UiControl{Id="vehicle-details78-link-"+i,Text=link,X=b.X+run.X*d,Y=top,W=Math.Min(run.W*d,b.X+b.W-(b.X+run.X*d)),H=bottom-top,HitOnly=true,OnClick=()=>ActivateVehicleDetailsLink78(link)});
        }
    }
    private void DrawSourceVehicleDetails78(float w,float h)
    {
        if(_vehicleDetails78 is null||_shellState is not(ShellStateKind.Driver or ShellStateKind.Paused))return;
        RebuildVehicleDetails78();var b=VehicleDetailsBounds78();float d=b.D;
        NativeBrowserFrame(b.X-36*d,b.Y-47*d,b.W+77*d,b.H+92*d,d);
        _ui!.BeginClip(b.X,b.Y,b.W,b.H);
        foreach(var run in _vehicleDetailsPaint78)
        {
            float x=b.X+run.X*d,y=b.Y+(run.Y-_vehicleDetailsScroll78)*d;
            if(run.Rectangle)_ui.Rect(x,y,run.W*d,run.H*d,run.Ink);
            else if(run.Image is{}key)DriverImage(VehicleDetailsImage78(key),x,y,run.W*d,run.H*d);
            else _ui.AndroidText(x,y,run.Text,run.Ink,d,1,1,run.Flags);
        }
        _ui.EndClip();
        // Original66fd88 complete paint: close localLTRB(w-34,3,w-10,28),
        // standard-dialog source(3,101,24,25), preserving its exact crop.
        if(Art("hud_standard-dialog.png")is UiImage atlas)
        {
            var control=_shellControls.FirstOrDefault(c=>c.Id=="vehicle-details78-close");
            var feedback=control is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(control);
            int column=feedback.StandardColumn+3;
            _ui.ImageRegion(atlas,b.X+b.W+7*d,b.Y-44*d,24*d,25*d,column,101,24,25,Vector4.One);
            RecordUiButtonPaint(control,feedback,"hud_standard-dialog.png",column,101);
        }
    }
    private void UpdateSourceVehicleDetailsWheel78(Vector2 point,float delta)
    {
        if(_vehicleDetails78 is null||delta==0||_shellSettingsOpen)return;var b=VehicleDetailsBounds78();
        if(point.X>=b.X&&point.X<b.X+b.W&&point.Y>=b.Y&&point.Y<b.Y+b.H)
            _vehicleDetailsScroll78=Math.Clamp(_vehicleDetailsScroll78-delta*32,0,Math.Max(0,_vehicleDetailsHeight78-b.H/b.D));
    }
    private bool HandleSourceVehicleDetailsPointer78(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(_vehicleDetails78 is null||_shellSettingsOpen){_vehicleDetailsGesture78=false;return false;}
        if(pressed)
        {
            _vehicleDetailsGesture78=hit?.Id is "vehicle-details78-body"or"vehicle-details78-title"||hit?.Id.StartsWith("vehicle-details78-link-",StringComparison.Ordinal)==true;
            if(_vehicleDetailsGesture78){_vehicleDetailsPress78=point;_vehicleDetailsPressScroll78=_vehicleDetailsScroll78;_vehicleDetailsPressOffset78=_vehicleDetailsOffset78;_vehicleDetailsMoveWindow78=hit?.Id=="vehicle-details78-title";_vehicleDetailsMoved78=false;}
        }
        if(!_vehicleDetailsGesture78)return false;var b=VehicleDetailsBounds78();
        if(down)
        {
            var delta=point-_vehicleDetailsPress78;if(delta.Length>4*b.D)_vehicleDetailsMoved78=true;
            if(_vehicleDetailsMoved78)
            {
                if(_vehicleDetailsMoveWindow78)_vehicleDetailsOffset78=_vehicleDetailsPressOffset78+delta;
                else _vehicleDetailsScroll78=Math.Clamp(_vehicleDetailsPressScroll78-delta.Y/b.D,0,Math.Max(0,_vehicleDetailsHeight78-b.H/b.D));
                _uiPressedControl=_uiPressActivatedControl=null;return true;
            }
            return false;
        }
        bool consumed=_vehicleDetailsMoved78;_vehicleDetailsGesture78=false;return consumed;
    }
}
