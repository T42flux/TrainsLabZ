namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void InitBuild93Maintenance93()
    {
        string root=Path.GetDirectoryName(LocalSettingsPath93)!;
        try
        {
            if(OwnedCacheReset93.ApplyPending(root,PlayerDataLayout98.Cache(_options.StateDir,"prepared-routes926"))is{} count)
                _shellMessage="Prepared-route cache reset completed ("+count+" files).";
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
        {
            _shellMessage="Prepared-route cache reset could not finish; request retained: "+error.Message;
            DebugLog.Add(DebugSeverity.Warning,"cache-reset",error.Message);
        }
        _requestCacheRestart93=()=>
        {
            try
            {
                OwnedCacheReset93.Request(root);
                _localMaintenanceMessage93="Prepared-route cache reset scheduled. Restart the app normally; save/cancel remains available. Saves, settings and content are retained.";
            }
            catch(Exception error)when(error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
            {_localMaintenanceMessage93="Cache reset was not scheduled: "+error.Message;}
        };
        InitInstalledBrowserIndex93();
    }
}
