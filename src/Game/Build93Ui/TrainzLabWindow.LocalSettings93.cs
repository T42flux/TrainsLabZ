using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record LocalUiPreferences93(string TrainName="",int ScanDays=7);
    private LocalUiPreferences93 _localUi93=new();
    private string _localTrainNameAtOpen98="";
    private static readonly int[] LocalScanDays93=[0,1,7,14,30];
    private int _localScanDraft93=7;
    private bool _localMaintenanceBusy93;
    private string _localMaintenanceMessage93="";
    private bool _localSettingsWritable93=true;
    // Root owns lifecycle; UI's derived installed-browser index supplies the
    // real scan/rebuild owner. Cache reset remains root's separate safe service.
    private Func<Task<string>>? _rebuildDatabase93;
    private Action? _requestCacheRestart93;
    private Action<int>? _setContentScanSchedule93;
    private (string Text,float Width,float Density,int Rows)? _localMaintenanceLayout93;
    private string[] _localMaintenanceLines93=[];
    private void DrawLocalMaintenanceStatus93(float w,float h)
    {
        if(_localMaintenanceMessage93.Length==0||_ui is null)return;
        _settingsTextDrawn.Add(_localMaintenanceMessage93);
        var at=SettingsSourceTextPoint(w,h,418,287);var well=SettingsSourceWellRect(w,h,false);
        float width=well.X+well.W-at.X-8*at.Density,height=well.Y+well.H-at.Y-8*at.Density;
        if(width<=0||height<=0)return;
        int rows=Math.Clamp((int)(height/(18*at.Density)),1,12);
        var key=(_localMaintenanceMessage93,width,at.Density,rows);
        if(_localMaintenanceLayout93!=key)
        {
            _localMaintenanceLines93=MaintenanceStatusLayout93.Wrap(_localMaintenanceMessage93,width,rows,text=>_ui.AndroidTextWidth(text,at.Density));
            _localMaintenanceLayout93=key;
        }
        // Only this new status area is clipped; full status remains in the owner
        // and diagnostics. Never let long filenames overwrite the native skin,
        // footer or other settings controls. Font and antialiasing stay intact.
        _ui.BeginClip(at.X,at.Y,width,height);
        for(int i=0;i<_localMaintenanceLines93.Length;i++)_ui.AndroidText(at.X,at.Y+i*18*at.Density,_localMaintenanceLines93[i],OpenTK.Mathematics.Vector4.One,at.Density);
        _ui.EndClip();
    }
    partial void LayoutSurveyorSettingsUi93(float w,float h,ref bool handled);
    partial void DrawSurveyorSettingsUi93(float w,float h,ref bool handled);
    partial void BeginSurveyorSettingsUi93();
    partial void FinishSurveyorSettingsUi93(bool accept,ref bool success);
    private string LocalSettingsPath93=>Path.Combine(PlayerDataLayout98.Settings(_options.StateDir), "local-ui93.json");
    private string LocalScanLabel93=>_localScanDraft93 switch{0=>"Never",1=>"1 day",30=>"One month",_=>_localScanDraft93+" days"};
    private static bool LocalTrainNameValid98(string? name)=>name is { Length:<=1024 }&&!name.Contains('\0');
    private bool HasLocalSettingsChange98(string name)
        => name!=_localTrainNameAtOpen98||_localScanDraft93!=_localUi93.ScanDays;
    private bool CheckLocalSettingsDraft98(string name)
    {
        if(!HasLocalSettingsChange98(name))return true;
        if(!_localSettingsWritable93){_settingsCommitError136="Unreadable local settings were preserved. Cancel and recover the file before saving.";return false;}
        if(LocalTrainNameValid98(name))return true;
        _settingsCommitError136="The local name is too long. Shorten it before saving.";
        return false;
    }
    private void OpenLocalSettings93()
    {
        try
        {
            if(File.Exists(LocalSettingsPath93)&&new FileInfo(LocalSettingsPath93).Length>65536)throw new InvalidDataException("Oversized local UI settings; preserve the file.");
            _localUi93=File.Exists(LocalSettingsPath93)
                ? JsonSerializer.Deserialize<LocalUiPreferences93>(File.ReadAllText(LocalSettingsPath93))
                    ?? throw new InvalidDataException("Missing local UI settings object; preserve the file.")
                : new();
            if(!LocalScanDays93.Contains(_localUi93.ScanDays)||!LocalTrainNameValid98(_localUi93.TrainName))
                throw new InvalidDataException("Invalid local UI settings; preserve the file.");
            _localSettingsWritable93=true;_localScanDraft93=_localUi93.ScanDays;
            _settingsUsername.InsertText(_localUi93.TrainName);_localMaintenanceMessage93=_installedBrowserIndex93?.Status??"";
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {_localSettingsWritable93=false;_localUi93=new();_localScanDraft93=7;_localMaintenanceMessage93="Local settings could not be read: "+error.Message;}
        _localTrainNameAtOpen98=_settingsUsername.Text;
        BeginSurveyorSettingsUi93();
    }
    private void CycleLocalScan93()=>_localScanDraft93=LocalScanDays93[(Array.IndexOf(LocalScanDays93,_localScanDraft93)+1)%LocalScanDays93.Length];
    private bool CommitLocalSettings93(string name)
    {
        if(!HasLocalSettingsChange98(name))return true;
        var next=new LocalUiPreferences93(name==_localTrainNameAtOpen98?_localUi93.TrainName:name,_localScanDraft93);
        string? stage=null;
        try
        {
            string path=LocalSettingsPath93;Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            stage=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(stage,JsonSerializer.Serialize(next));File.Move(stage,path,true);
            stage=null;
            _localUi93=next;_localTrainNameAtOpen98=name;_setContentScanSchedule93?.Invoke(next.ScanDays);return true;
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException)
        {_settingsCommitError136="Local settings could not be saved: "+error.Message;return false;}
        finally
        {
            if(stage is not null)
                try{File.Delete(stage);}
                catch(Exception cleanup)when(cleanup is IOException or UnauthorizedAccessException)
                {DebugLog.Add(DebugSeverity.Warning,"settings",cleanup.Message);}
        }
    }
    private async void RequestDatabaseRebuild93()
    {
        if(_localMaintenanceBusy93||_rebuildDatabase93 is not {} rebuild)return;
        _localMaintenanceBusy93=true;_localMaintenanceMessage93="Rebuilding database…";
        try{_localMaintenanceMessage93=await rebuild()??"The database owner returned no status.";}
        catch(Exception error){_localMaintenanceMessage93="Database rebuild failed: "+error.Message;}
        finally{_localMaintenanceBusy93=false;}
    }
    private void RequestCacheRestart93()
    {
        if(_localMaintenanceBusy93||_requestCacheRestart93 is not {} request)return;
        request(); // Root must run its actual save/cancel/restart confirmation.
    }
}

internal static class MaintenanceStatusLayout93
{
    internal static string[] Wrap(string text,float width,int maximumRows,Func<string,float> measure)
    {
        if(string.IsNullOrEmpty(text)||!float.IsFinite(width)||width<=0||maximumRows<=0)return [];
        var rows=new List<string>();string line="";int lastSpace=-1,index=0;
        // Layout work is bounded even if an exception provides huge text. The
        // original full string is never shortened in the maintenance owner.
        int end=Math.Min(text.Length,4096);
        while(index<end&&rows.Count<maximumRows)
        {
            char c=text[index];if(c=='\r'){index++;continue;}
            if(c=='\n'){rows.Add(line.TrimEnd());line="";lastSpace=-1;index++;continue;}
            string candidate=line+c;
            if(line.Length>0&&measure(candidate)>width)
            {
                if(lastSpace>=0){rows.Add(line[..lastSpace].TrimEnd());line=line[(lastSpace+1)..];lastSpace=line.LastIndexOf(' ');}
                else{rows.Add(line);line="";lastSpace=-1;}
                continue;
            }
            if(line.Length==0&&char.IsWhiteSpace(c)){index++;continue;}
            if(line.Length==0&&measure(candidate)>width){index++;continue;}
            line=candidate;if(c==' ')lastSpace=line.Length-1;index++;
        }
        if(rows.Count<maximumRows&&line.Length>0)rows.Add(line.TrimEnd());
        if(index<text.Length&&rows.Count>0)
        {
            string tail=rows[^1];while(tail.Length>0&&measure(tail+"...")>width)tail=tail[..^1];
            rows[^1]=measure(tail+"...")<=width?tail+"...":tail;
        }
        return rows.ToArray();
    }
}
