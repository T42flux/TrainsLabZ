using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // task-50: declared by the shell load owner before the host starts; true only when the
    // session will own a source-profile context (authored profile or restored checkpoint).
    private bool _sourceDriverContext83;
    private readonly List<DetailsPaint78> _driverTickerPaint83=[];
    private (string Html,string Text,int Width)? _driverTickerPaintKey83;
    internal int DriverTickerPaintCount83 {get;private set;}
    private bool SourceDriverTickerVisible83=>_gslHost?.DriverTicker83 is{Visible:true}&&
        _shellState is ShellStateKind.Driver or ShellStateKind.Paused;

    // Called by the normal update owner before submitting its world frame.
    // Selection is the same canonical car used by this desktop driver's HUD.
    // Legacy Main consumes its original Camera.Interior-Changed event; the
    // canonical Cabin supplies the selected native vehicle. Historical Phone
    // graphs retain their unchanged source receiver.
    private SourceDriverUiContext83 InitialSourceDriverUiContext83()
    {
        // A load may finish while Windows reports0x0 for a minimized viewport.
        // Bootstrap with the requested drawable size; later frames publish the
        // actual viewport through PrepareSourceDriverTicker83.
        int width=_shellReferenceSize?.X??(ClientSize.X>0?ClientSize.X:_options.ShellWidth);
        int height=_shellReferenceSize?.Y??(ClientSize.Y>0?ClientSize.Y:_options.ShellHeight);
        float d=2.4f*MathF.Min(width/3020f,height/1440f);
        return new((int)MathF.Round(width/d),
            (int)MathF.Round(height/d),_shellSettings.MetricUnits,true,
            new(true,36.25f*DriverBaseDp*MathF.Min(width/1600f,height/763f)/d),CurrentMiscToolsUiContext83());
    }
    private void PrepareSourceDriverTicker83()
    {
        if(_gslHost is not{}host||_shellState is not(ShellStateKind.Driver or ShellStateKind.Paused))return;
        // Minimized/restoring windows can briefly report a zero client area.
        // Retain the last valid source layout until there is a drawable viewport.
        if ((_shellReferenceSize?.X ?? ClientSize.X) <= 0 ||
            (_shellReferenceSize?.Y ?? ClientSize.Y) <= 0) return;
        var members=ActiveUiMembers();string? selected=ActiveUiDriver()?.VehicleKey;
        selected=members.FirstOrDefault(c=>c.SourceKey==selected)?.SourceKey??members.FirstOrDefault()?.SourceKey;
        float d=DriverDp;
        // Driver/Paused draw the same always-visible menu header. Startup above
        // supplies that intended driver surface before the loading shell exits.
        host.SetDriverWindowContext83(true,DriverMenuHeight83/d);
        host.SetDriverTickerSelection83(selected,(int)MathF.Round((_shellReferenceSize?.X??ClientSize.X)/d),
            (int)MathF.Round((_shellReferenceSize?.Y??ClientSize.Y)/d),
            _shellSettings.MetricUnits,_shellState is ShellStateKind.Driver or ShellStateKind.Paused);
    }
    private void ResetSourceDriverTicker83()
    {_driverTickerPaint83.Clear();_driverTickerPaintKey83=null;DriverTickerPaintCount83=0;}
    private void RebuildSourceDriverTicker83(SourceDriverTicker83 page)
    {
        var signature=(page.Html,page.Text,page.Rect[2]-page.Rect[0]);
        if(_driverTickerPaintKey83==signature)return;
        var saved=_vehicleDetailsPaint78.ToArray();bool centered=_achievementsAwardFormatting78;
        try
        {
            _vehicleDetailsPaint78.Clear();_achievementsAwardFormatting78=true;
            var root=ParseDetailsHtml78(page.Html);int tokenCount=0;
            void Fill(DetailsNode78 node)
            {
                if(node.Tag=="trainz-text")
                {
                    if(node.Attributes.GetValueOrDefault("id")!="tickertext")
                        throw new InvalidDataException("Original ticker has an unknown text owner.");
                    node.Children.Clear();node.Children.Add(new("text",page.Text));tokenCount++;
                }
                if(node.Tag is "img" or "a")throw new InvalidDataException("Unexpected interactive/image ticker markup.");
                foreach(var child in node.Children)Fill(child);
            }
            Fill(root);if(tokenCount!=1)throw new InvalidDataException("Original ticker lost its one trainz-text node.");
            LayoutDetailsNodes78(root.Children,0,0,signature.Item3,new(Vector4.One,0x80));
            _driverTickerPaint83.Clear();_driverTickerPaint83.AddRange(_vehicleDetailsPaint78);_driverTickerPaintKey83=signature;
        }
        finally{_vehicleDetailsPaint78.Clear();_vehicleDetailsPaint78.AddRange(saved);_achievementsAwardFormatting78=centered;}
    }
    private void DrawSourceDriverTicker83(float w,float h)
    {
        DriverTickerPaintCount83=0;
        if(!SourceDriverTickerVisible83||_gslHost?.DriverTicker83 is not{}page||_ui is null)return;
        if(TouchPresentation89&&page.Consumer==GslHost.CabReminderConsumer20261104)
        {DrawMobileCabTicker20261105(page,w,h);return;}
        RebuildSourceDriverTicker83(page);float d=DriverDp;
        float x=page.Rect[0]*d,y=page.Rect[1]*d,bw=(page.Rect[2]-page.Rect[0])*d,bh=(page.Rect[3]-page.Rect[1])*d;
        // Original style3 frame66ef60/66f0b0: client==outer, no title/buttons;
        // one source element plate(0,32,128,43), all four borders4, alpha1.
        SkinSlice("hud_elements.png",x,y,bw,bh,0,32,128,43,4,4,4,4,d);
        _ui.BeginClip(x,y,bw,bh);
        foreach(var run in _driverTickerPaint83)
        {
            if(run.Rectangle)_ui.Rect(x+run.X*d,y+run.Y*d,run.W*d,run.H*d,run.Ink);
            else _ui.AndroidText(x+run.X*d,y+run.Y*d,run.Text,run.Ink,d,1,1,run.Flags);
            DriverTickerPaintCount83++;
        }
        _ui.EndClip();
        // This style3 Browser has close/scroll disabled and never creates an
        // input control. The existing HUD and later modal paints own input.
    }
}
