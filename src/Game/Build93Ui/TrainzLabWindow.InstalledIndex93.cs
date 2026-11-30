namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private InstalledBrowserIndex93? _installedBrowserIndex93;
    // Called by root's Maintenance93, after the existing shell menu has loaded.
    // All subsequent disk/index scans run on a worker; UI only reads generations.
    private void InitInstalledBrowserIndex93()
    {
        string state=Path.GetDirectoryName(LocalSettingsPath93)!,installation=_options.AssetsDir;
        int days=7;
        try
        {
            if(File.Exists(LocalSettingsPath93))
            {
                if(new FileInfo(LocalSettingsPath93).Length>65536)throw new InvalidDataException("Oversized local UI settings.");
                var saved=System.Text.Json.JsonSerializer.Deserialize<LocalUiPreferences93>(File.ReadAllBytes(LocalSettingsPath93));
                if(saved is not null&&LocalScanDays93.Contains(saved.ScanDays))days=saved.ScanDays;
            }
            _installedBrowserIndex93=new(state,installation,days,cancel=>InstalledBrowserInventory93.Scan(installation,cancel));
            _rebuildDatabase93=()=>_installedBrowserIndex93.RebuildAsync(DateTimeOffset.UtcNow);
            _setContentScanSchedule93=value=>_installedBrowserIndex93.SetInterval(value);
            _installedBrowserIndex93.Poll(DateTimeOffset.UtcNow);
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException)
        {_localMaintenanceMessage93="Installed catalogue initialization failed: "+error.Message;}
    }
    private void PumpInstalledBrowserIndex93()=>_installedBrowserIndex93?.Poll(DateTimeOffset.UtcNow);
    private void CloseInstalledBrowserIndex93(){_installedBrowserIndex93?.Dispose();_installedBrowserIndex93=null;_rebuildDatabase93=null;_setContentScanSchedule93=null;}
    private string InstalledRouteName93(ShellRoute route)
        =>_installedBrowserIndex93?.Find("route",route.Id,route.SourceIdentity??"")?.Name??route.Name;
}
