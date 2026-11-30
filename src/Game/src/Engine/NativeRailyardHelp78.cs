using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Original674484 help painter's retained page/paragraph clock.
/// The three initial calls count paints; later calls consume the external
/// frame delta. Mode changes do not reconstruct this parent-owned component.</summary>
public sealed class NativeRailyardHelp78
{
    public readonly record struct Paint(bool TextVisible,int Page,float Timer,float First,float Second,float Third)
    {
        public float ParagraphAlpha(int index)=>index switch{0=>First,1=>Second,_=>Third};
    }
    public readonly record struct Line(string Text,int Paragraph,float Y);
    public IReadOnlyList<string> Pages {get;}
    public float Timer {get;private set;}=-3;
    public int Page {get;private set;}
    public NativeRailyardHelp78(IReadOnlyList<string> pages)
    {
        if(pages.Count!=5||pages.Any(string.IsNullOrEmpty))throw new InvalidDataException("Original Railyard requires its five help pages.");
        Pages=pages.ToArray();
    }
    public static NativeRailyardHelp78 Load(string assets)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets,"backend","script-global-strings-v1.json")));
        if(doc.RootElement.GetProperty("schema").GetString()!="original-script-global-strings/1")
            throw new InvalidDataException("Unknown original interface table.");
        var strings=doc.RootElement.GetProperty("tables").GetProperty(doc.RootElement.GetProperty("default").GetString()!);
        return new(Enumerable.Range(1,5).Select(i=>strings.GetProperty("$clct_menu_help"+i).GetString()!).ToArray());
    }
    public Paint Advance(float delta)
    {
        if(!float.IsFinite(delta)||delta<0)throw new ArgumentOutOfRangeException(nameof(delta));
        if(Timer<0){Timer+=1;return new(false,Page,Timer,0,0,0);}
        float time=Timer+delta;
        if(time>15){time=0;Page=(Page+1)%Pages.Count;}
        static float Fade(float value)=>value<.6f?MathF.Max(0,value/.6f):1;
        float first=Fade(time);
        time-=1.5f;float second=Fade(time);
        time-=1.5f;float third=Fade(time);
        // Preserve the original separate binary32 operations. It stores the
        // reconstructed clock, which differs from input+delta near rounding.
        time-=1.5f;time+=1.5f;time+=1.5f;time+=1.5f;
        Timer=time;
        if(time>14)first=second=third=15-time;
        return new(true,Page,time,first,second,third);
    }
    public static IReadOnlyList<Line> Wrap(string text,Func<char,float> sourceAdvance)
    {
        var result=new List<Line>();int start=0,paragraph=0;float width=0,y=0;
        for(int i=0;i<=text.Length;i++)
        {
            bool newline=i==text.Length||text[i]=='\n';
            if(!newline)
            {
                width+=3*sourceAdvance(text[i]);
                if(text[i]!=' ')continue;
                float next=0;
                for(int j=i+1;j<text.Length&&text[j] is not(' ' or '\n');j++)next+=3*sourceAdvance(text[j]);
                if(width+next<=1344)continue;
            }
            int end=newline?i:i+1;
            result.Add(new(text[start..end],paragraph,y));
            y+=12;
            if(newline){paragraph++;y+=4;}
            start=i+1;width=0;
        }
        return result;
    }
}
