using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private NativeRailyardHelp78? _railyardHelp78;
    private NativeRailyardHelp78.Paint _railyardHelpPaint78;
    private int _railyardHelpPaintFrame78=-1;
    private float _railyardHelpDelta78;
    private object? _railyardHelpWrapCanvas98;
    private string? _railyardHelpWrapText98;
    private IReadOnlyList<NativeRailyardHelp78.Line>? _railyardHelpWrapLines98;

    private void DrawRailyardHelp78(float w,float h)
    {
        if(_ui is null||_railyardHelp78 is null)return;
        if(_railyardHelpPaintFrame78!=_shellFrame)
        {
            _railyardHelpPaint78=_railyardHelp78.Advance(_railyardHelpDelta78);
            _railyardHelpPaintFrame78=_shellFrame;
        }
        float s=MobileUiMetricWidth87(w)/3020f;
        // Original parent6898 bounds and complete674484 gradient packet.
        _ui.RectGradient(.03f*w,.155f*1440*s,.35f*MobileUiMetricWidth87(w),(.293f-.155f)*1440*s,
            new(0,0,0,.7f),new(0,0,0,.7f),Vector4.Zero,new(0,0,0,.7f));
        var paint=_railyardHelpPaint78;
        if(!paint.TextVisible)return;
        string text=_railyardHelp78.Pages[paint.Page];
        if(_railyardHelpWrapText98!=text||_railyardHelpWrapLines98 is null||!ReferenceEquals(_railyardHelpWrapCanvas98,_ui))
        {
            _railyardHelpWrapLines98=NativeRailyardHelp78.Wrap(text,c=>c<' '?0:_ui.AndroidTextWidth(c.ToString(),1,0x181));
            _railyardHelpWrapText98=text;_railyardHelpWrapCanvas98=_ui;
        }
        var lines=_railyardHelpWrapLines98;
        float density=3*.15f*1440/480*s,xScale=(3020f/640)/(1440f/480);
        foreach(var line in lines)
        {
            float alpha=paint.ParagraphAlpha(line.Paragraph);
            if(alpha<=0)continue;
            float x=(.03f+25.599998474121094f)*w/640;
            float y=((.155f+.02f)*480+line.Y)*1440/480*s;
            _ui.AndroidText(x,y-8*density,line.Text.Replace("\r",""),
                new Vector4(1,1,1,alpha),density,xScale,1,0x181);
        }
    }
}
