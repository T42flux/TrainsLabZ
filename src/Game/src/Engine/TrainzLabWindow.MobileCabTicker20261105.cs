using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private (string Text,float Width,float Density)? _mobileCabTickerKey20261105;
    private string[] _mobileCabTickerLines20261105=[];
    private float[] _mobileCabTickerWidths20261105=[];
    internal (float X,float Y,float W,float H) MobileCabTickerBounds20261105 {get;private set;}

    // A mobile UI canvas can be scaled independently of ClientSize. Position
    // this non-interactive notice from the SAME actual draw viewport and HUD
    // bounds as the command strip, rather than a cached producer pixel rect.
    private void DrawMobileCabTicker20261105(SourceDriverTicker83 page,float w,float h)
    {
        if(_ui is null)return;
        float d=DriverDp;
        var ai=DriverAiBounds(w,h);var portrait=DriverAiPortraitBlock(w,h);
        var controls=DriverDccBounds(w,h);
        float x=portrait.X+portrait.W+8*d,right=controls.X-8*d;
        if(right-x<100*d){x=8*d;right=w-8*d;}
        float width=MathF.Max(20*d,right-x),client=width-12*d;
        var key=(page.Text,client,d);
        if(_mobileCabTickerKey20261105!=key)
        {
            var lines=new List<string>();string line="";
            foreach(string word in page.Text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate=line.Length==0?word:line+" "+word;
                if(_ui.AndroidTextWidth(candidate,d)<=client){line=candidate;continue;}
                if(line.Length>0){lines.Add(line);line="";}
                string rest=word;
                while(rest.Length>0&&_ui.AndroidTextWidth(rest,d)>client)
                {
                    int n=1;while(n<rest.Length&&_ui.AndroidTextWidth(rest[..(n+1)],d)<=client)n++;
                    lines.Add(rest[..n]);rest=rest[n..];
                }
                line=rest;
            }
            if(line.Length>0)lines.Add(line);
            _mobileCabTickerLines20261105=lines.ToArray();
            _mobileCabTickerWidths20261105=lines.Select(l=>_ui.AndroidTextWidth(l,d)).ToArray();
            _mobileCabTickerKey20261105=key;
        }
        float height=(8+24*Math.Max(1,_mobileCabTickerLines20261105.Length))*d;
        float bottom=MathF.Min(ai.Y,portrait.Y)-8*d;
        float y=MathF.Max(DriverMenuHeight83+4*d,bottom-height);
        MobileCabTickerBounds20261105=(x,y,width,height);
        SkinSlice("hud_elements.png",x,y,width,height,0,32,128,43,4,4,4,4,d);
        _ui.BeginClip(x,y,width,height);
        for(int i=0;i<_mobileCabTickerLines20261105.Length;i++)
        {
            _ui.AndroidText(x+(width-_mobileCabTickerWidths20261105[i])*.5f,y+(4+24*i)*d,
                _mobileCabTickerLines20261105[i],Vector4.One,d);
            DriverTickerPaintCount83++;
        }
        _ui.EndClip();
    }
}
