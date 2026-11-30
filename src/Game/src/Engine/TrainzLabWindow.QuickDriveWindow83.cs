using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Original retained QuickDrive client500x450 and outer577x552. Version1
    // admits title movement only; no resize/reflow permission is inferred from
    // the script's Grow call (the retained component SetWindowRect fixes both
    // limits; the full remembered-position native lifecycle is not claimed).
    private readonly record struct QuickDriveClientRect83(int Left,int Top,int Right,int Bottom);
    private static readonly QuickDriveClientRect83 QuickDriveDefaultClient83=new(50,100,550,550);
    private QuickDriveClientRect83 _quickDriveClient83=QuickDriveDefaultClient83,_quickDriveDragOrigin83;
    private Vector2 _quickDriveDragPoint83;
    private float _quickDriveDragDensity83;
    private bool _quickDriveDragging83,_quickDriveRememberLoaded83,_quickDriveRememberDirty83;
    private bool _quickDriveRememberWritable83=true;
    private string? _quickDriveRememberPath83;
    private byte[]? _quickDriveRememberBytes83;
    internal string QuickDriveRememberError83 {get;private set;}="";
    internal bool QuickDriveWindowPointerCaptured83=>_quickDriveDragging83;
    private const string QuickDriveRememberSchema83="source-window-positions83/1";
    private const string QuickDriveRememberKey83="401543:1184/main-browser";

    // Native frame66dc00: fixed-size title has hitbit20;24-unit side strips,
    // title y<21, with the enabled close cell excluded. The executed component
    // has no enabled minimize cell. Existing ported close/minimize controls
    // retain priority as their child geometry is a desktop adapter.
    private static bool QuickDriveTitleHit83(float x,float y)
    {
        if(!float.IsFinite(x)||!float.IsFinite(y)||x<0||y<0||x>577||y>552)return false;
        int px=(int)x,py=(int)y;
        if(px<24||px>577-24||py>=21)return false;
        if(py>3&&py<32&&px>577-32&&px<=577-11)return false;
        return true;
    }
    private static bool ValidQuickDriveClient83(QuickDriveClientRect83 r)
        =>(long)r.Right-r.Left==500&&(long)r.Bottom-r.Top==450;
    private static bool VisibleQuickDriveClient83(QuickDriveClientRect83 r,int width,int height)
        =>r.Right>0&&r.Bottom>0&&r.Left<width&&r.Top<height;

    private static QuickDriveClientRect83 ParseQuickDriveRemember83(byte[] bytes)
    {
        if(bytes.Length>4096)throw new InvalidDataException("Window preference exceeds its format limit.");
        using var doc=JsonDocument.Parse(bytes);var root=doc.RootElement;
        static bool Names(JsonElement e,params string[] names)=>e.ValueKind==JsonValueKind.Object&&
            e.EnumerateObject().Select(p=>p.Name).OrderBy(x=>x,StringComparer.Ordinal)
                .SequenceEqual(names.OrderBy(x=>x,StringComparer.Ordinal));
        if(!Names(root,"schema","version","windows")||root.GetProperty("schema").GetString()!=QuickDriveRememberSchema83||root.GetProperty("version").GetInt32()!=1)
            throw new InvalidDataException("Foreign window preference schema/version.");
        var windows=root.GetProperty("windows");
        if(!Names(windows,QuickDriveRememberKey83))throw new InvalidDataException("Foreign window preference owner.");
        var value=windows.GetProperty(QuickDriveRememberKey83);
        if(value.ValueKind!=JsonValueKind.Array||value.GetArrayLength()!=4)throw new InvalidDataException("Window preference needs four integer endpoints.");
        int[] a=value.EnumerateArray().Select(x=>x.GetInt32()).ToArray();var r=new QuickDriveClientRect83(a[0],a[1],a[2],a[3]);
        if(!ValidQuickDriveClient83(r))throw new InvalidDataException("Foreign/invalid fixed QuickDrive client bounds.");
        return r;
    }
    private (int Width,int Height) QuickDriveDisplay83(float w,float h)
    {
        float density=QdFrameSkinScale*QuickDriveScale(h);
        return(Math.Max(1,(int)MathF.Round(w/density)),Math.Max(1,(int)MathF.Round(h/density)));
    }
    private void PrepareQuickDriveWindow83(float w,float h)
    {
        if(_quickDriveRememberLoaded83)return;
        _quickDriveRememberLoaded83=true;_quickDriveRememberWritable83=true;
        _quickDriveRememberPath83=PlayerDataLayout98.SettingsFile(_options.StateDir,"source-window-positions83.json");
        _quickDriveClient83=QuickDriveDefaultClient83;QuickDriveRememberError83="";
        try
        {
            if(!File.Exists(_quickDriveRememberPath83))return;
            _quickDriveRememberBytes83=File.ReadAllBytes(_quickDriveRememberPath83);
            var value=ParseQuickDriveRemember83(_quickDriveRememberBytes83);var display=QuickDriveDisplay83(w,h);
            // Native312358 accepts an intersecting client rectangle, including
            // partially offscreen positions. Do not fit/clamp saved positions.
            if(VisibleQuickDriveClient83(value,display.Width,display.Height))_quickDriveClient83=value;
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or InvalidOperationException or FormatException or OverflowException)
        {_quickDriveRememberWritable83=false;QuickDriveRememberError83=error.Message;}
    }
    private (float X,float Y,float W,float H) CurrentQuickDriveDialogRect83(float w,float h)
    {
        var r=ScaledQuickDriveDialogRect87(w,h);float d=QdFrameSkinScale*QuickDriveScale(h);
        return(r.X+((float)_quickDriveClient83.Left-50)*d,r.Y+((float)_quickDriveClient83.Top-100)*d,r.W,r.H);
    }
    private void CommitQuickDriveRemember83()
    {
        if(!_quickDriveRememberDirty83||!_quickDriveRememberWritable83||_quickDriveRememberPath83 is not{}path)return;
        string? temp=null;
        try
        {
            if(!ValidQuickDriveClient83(_quickDriveClient83))throw new InvalidDataException("Invalid current QuickDrive client.");
            byte[]? disk=File.Exists(path)?File.ReadAllBytes(path):null;
            if((disk is null)!=(_quickDriveRememberBytes83 is null)||disk is not null&&!disk.SequenceEqual(_quickDriveRememberBytes83!))
                throw new InvalidDataException("Window preferences changed outside their current owner.");
            var r=_quickDriveClient83;
            byte[] next=JsonSerializer.SerializeToUtf8Bytes(new{schema=QuickDriveRememberSchema83,version=1,
                windows=new Dictionary<string,int[]>{{QuickDriveRememberKey83,[r.Left,r.Top,r.Right,r.Bottom]}}});
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);temp=path+".new-"+Guid.NewGuid().ToString("N");
            File.WriteAllBytes(temp,next);File.Move(temp,path,true);temp=null;
            _quickDriveRememberBytes83=next;_quickDriveRememberDirty83=false;QuickDriveRememberError83="";
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or InvalidDataException)
        {_quickDriveRememberWritable83=false;QuickDriveRememberError83=error.Message;}
        finally{if(temp is not null)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    private void CancelQuickDriveWindowGesture83()=>_quickDriveDragging83=false;
    private void CompleteQuickDriveWindow83()
    {
        CancelQuickDriveWindowGesture83();
        // Native remembered-position selection/key/rectangle law is retained.
        // Disk writes on settled release/close/minimize are the explicit desktop
        // store adapter, never a per-draw/hover write or old-save-schema change.
        CommitQuickDriveRemember83();
    }
    private void ResetQuickDriveWindow83()
    {
        CompleteQuickDriveWindow83();ResetQuickDrivePopups111();_quickDriveClient83=QuickDriveDefaultClient83;
        _quickDriveRememberLoaded83=false;_quickDriveRememberWritable83=true;
        _quickDriveRememberDirty83=false;_quickDriveRememberBytes83=null;_quickDriveRememberPath83=null;
    }
    private bool HandleQuickDriveWindowPointer83(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(!_quickDriveOpen||_quickDriveMinimized||_quickDriveTipOpen||QuickDrivePlacementOpen||QuickDriveDeleteConfirmationOpen||SelectDriverModalOpen||QuickDriveNestedOpen111||
            _shellState is not(ShellStateKind.Driver or ShellStateKind.Paused))
        {CancelQuickDriveWindowGesture83();return false;}
        PrepareQuickDriveWindow83(ShellUiW,ShellUiH);float d=QdFrameSkinScale*QuickDriveScale(ShellUiH);
        if(_quickDriveDragging83)
        {
            _shellClickConsumed=true;_uiPressedControl=_uiPressActivatedControl=null;
            if(d!=_quickDriveDragDensity83){CancelQuickDriveWindowGesture83();return true;}
            if(!float.IsFinite(point.X)||!float.IsFinite(point.Y)){CancelQuickDriveWindowGesture83();return true;}
            Vector2 delta=(point-_quickDriveDragPoint83)/d;
            double left=(double)_quickDriveDragOrigin83.Left+Math.Truncate(delta.X);
            // Native702ffc clamps outer top to the current source menu's36;
            // client top is47 below it. Horizontal/bottom fitting is not added.
            double top=Math.Max(83,(double)_quickDriveDragOrigin83.Top+Math.Truncate(delta.Y));
            if(left>=int.MinValue&&left<=int.MaxValue-500&&top<=int.MaxValue-450)
            {
                var next=new QuickDriveClientRect83((int)left,(int)top,(int)left+500,(int)top+450);
                if(next!=_quickDriveClient83){_quickDriveClient83=next;_quickDriveRememberDirty83=true;LayoutShellControls();}
            }
            if(!down)CompleteQuickDriveWindow83();return true;
        }
        if(!pressed||!down||hit?.Id is "quick-close" or "quick-minimize")return false;
        var rect=CurrentQuickDriveDialogRect83(ShellUiW,ShellUiH);
        if(!QuickDriveTitleHit83((point.X-rect.X)/d,(point.Y-rect.Y)/d))return false;
        _quickDriveDragging83=true;_quickDriveDragOrigin83=_quickDriveClient83;
        _quickDriveDragPoint83=point;_quickDriveDragDensity83=d;
        _junctionTap.Cancel();CancelFreeCameraGesture();
        _shellClickConsumed=true;_uiPressedControl=_uiPressActivatedControl=null;return true;
    }
}
