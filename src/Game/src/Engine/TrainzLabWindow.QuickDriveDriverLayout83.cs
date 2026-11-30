namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // The original fixed500x450 client gives this page353 native pixels;
    // ordinary overflow reserves16. All values below are source dimensions,
    // not a fitted final body width. See original R18 final TD/glyph join.
    private float _driverBodyWidth83;

    internal static float[] DriverNativeColumns83(float width,float largestTextAdvance)
    {
        float[] percentages={5f,5f,15f,70f,5f};
        var maximum=new float[5];
        // For these source353/337 viewports, the measured remaining-width
        // clamp plus the shipped ASCII maximum advance13 proves the initial
        // percentage maximum dominates emitted extent. This is Drivers-only.
        for(int i=0;i<5;i++) maximum[i]=width*(percentages[i]/100f)+8f;
        maximum[1]=MathF.Max(maximum[1],29f); // source24px image extent+1, then4
        maximum[2]=MathF.Max(maximum[2],37f); // source32px image extent+1, then4
        float[] minimum={4f,28f,36f,largestTextAdvance+4f,4f};
        float maxSum=0f,minSum=0f;
        for(int i=0;i<5;i++){maxSum+=maximum[i];minSum+=minimum[i];}
        float desired=MathF.Max(width,minSum),spread=maxSum-minSum;
        if(desired<maxSum&&spread>0f)
        {
            float deficit=MathF.Min(maxSum-desired,spread);
            for(int i=0;i<5;i++)
            {
                float gap=maximum[i]-minimum[i];
                if(gap<=0f)continue;
                float ratio=gap/spread;
                float product=deficit*ratio;
                maximum[i]-=MathF.Truncate(.9f+product);
            }
        }
        return maximum;
    }

    // Already decoded source text. The existing UI maps unsupported glyphs
    // through its font fallback; original non-ASCII mode is a separate proof.
    // ASCII overflow chooses the last source space boundary, or the whole
    // fitting prefix for a long word, then admits the newly overflowing glyph.
    internal static IReadOnlyList<string> DriverNativeWrap83(string text,float available,
        Func<char,float> advance)
    {
        var lines=new List<string>();var buffer=new List<char>();float bufferedAdvance=0f;
        void Flush(bool all)
        {
            if(buffer.Count==0)return;
            int end=buffer.Count,last=0;
            if(!all)
            {
                for(int i=1;i<buffer.Count;i++)
                {
                    char previous=buffer[i-1],current=buffer[i];
                    if((current==' '&&previous!=' ')||previous==' '||previous=='\0'||current=='\0')last=i;
                }
                if(last>0)end=last;
            }
            lines.Add(new string(buffer.Take(end).ToArray()));
            buffer.RemoveRange(0,end);
            if(!all)while(buffer.Count>0&&buffer[0]==' ')buffer.RemoveAt(0);
            bufferedAdvance=0f;
            foreach(char c in buffer)bufferedAdvance+=advance(c);
        }
        foreach(char c in text)
        {
            if(c is '\t' or '\r' or '\n')continue;
            float glyphAdvance=advance(c);
            if(buffer.Count==4096||bufferedAdvance+glyphAdvance>available)Flush(false);
            buffer.Add(c);bufferedAdvance+=glyphAdvance;
        }
        Flush(true);
        if(lines.Count==0)lines.Add("");
        return lines;
    }

    internal static float DriverNativeRowHeight83(int lineCount)
        =>MathF.Max(32f,lineCount*16f)+4f;

    private IReadOnlyList<string> DriverNativeLines83(string text,float width,uint flags)
        =>DriverNativeWrap83(text,width,c=>_ui?.AndroidTextWidth(c.ToString(),1f,flags)??0f);

    private List<DriverPageRow> MeasureDriverPageRows83(List<DriverPageRow> rows)
    {
        float largest=0f;
        void Observe(string value,uint flags)
        {
            foreach(char c in value)
                if(c is not ('\t' or '\r' or '\n'))
                    largest=MathF.Max(largest,_ui?.AndroidTextWidth(c.ToString(),1f,flags)??0f);
        }
        foreach(DriverPageRow row in rows)
        {
            Observe(row.Driver.Name,0x82u);
            if(row.IsUsed){Observe(row.IsAssigned?row.AssignedName:"Not in a vehicle",0x82u);Observe(row.AssignedLabel??" ",0x80u);}
        }
        List<DriverPageRow> AtWidth(float viewport)
        {
            _driverBodyWidth83=DriverNativeColumns83(viewport,largest)[3]-4f;
            return rows.Select(row=>
            {
                int count=DriverNativeLines83(row.Driver.Name,_driverBodyWidth83,0x82u).Count;
                if(row.IsUsed)
                    count+=DriverNativeLines83(row.IsAssigned?row.AssignedName:"Not in a vehicle",_driverBodyWidth83,0x82u).Count+
                        DriverNativeLines83(row.AssignedLabel??" ",_driverBodyWidth83,0x80u).Count;
                return row with{H=DriverNativeRowHeight83(count)*2.4f};
            }).ToList();
        }
        // Preserve the current page's clipping/input domain. The original
        // column policy is measured first without, then with its16px scrollbar.
        // Native vertical-domain rounding remains separately recorded.
        List<DriverPageRow> measured=AtWidth(353f);
        if(measured.Sum(row=>row.H)>QdDrvListBottom-QdDrvListTop)measured=AtWidth(337f);
        return measured;
    }
}
