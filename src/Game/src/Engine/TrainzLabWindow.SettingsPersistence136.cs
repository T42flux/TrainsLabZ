namespace TrainzLab.Engine
{
    public sealed partial class TrainzLabWindow
    {
        private string _settingsCommitError136="";
        private readonly int _settingsOwnerThread136=System.Environment.CurrentManagedThreadId;
        private void AssertSettingsOwner136()
        {
            if(System.Environment.CurrentManagedThreadId!=_settingsOwnerThread136)
                throw new System.InvalidOperationException("Settings consumers require the Window graphics owner thread.");
        }
        private object? _settingsFovOwner136,_settingsCameraBefore136;
        private float? _settingsFovApplied136,_settingsFovBefore136;
        private void CaptureSettingsCamera136()
        {_settingsCameraBefore136=_camera;_settingsFovBefore136=_camera?.FovDegrees;}
        private bool HandleSettingsBack136()
        {
            if(_shellSettingsOpen)
            {
                if(_settingsTab==4&&_globalConsistDeleteConfirm89)
                {_globalConsistDeleteConfirm89=false;return true;}
                if(_settingsDeleteConfirm is not null){_settingsDeleteConfirm=null;return true;}
                CloseNativeSettings(false);return true;
            }
            if(_driverSettingsOpen)
            {
                if(_driverDeleteConfirm is not null){_driverDeleteConfirm=null;return true;}
                CloseDriverSettings(false);return true;
            }
            return false;
        }
        private void ApplySettingsCamera136()
        {
            if(_camera is null)return;
            if(!ReferenceEquals(_settingsFovOwner136,_camera)||_settingsFovApplied136!=_shellSettings.FieldOfView)
            {
                _camera.FovDegrees=System.Math.Clamp(_shellSettings.FieldOfView,30f,100f);
                _settingsFovOwner136=_camera;_settingsFovApplied136=_shellSettings.FieldOfView;
            }
        }
        internal void ApplyCanonicalSettings136(ShellSettings canonical,bool preserveRestoredCamera)
        {
            AssertSettingsOwner136();
            System.ArgumentNullException.ThrowIfNull(canonical);
            if(_settingsBefore is not null||_driverSettingsBefore is not null)
                throw new System.InvalidOperationException("Close the pending settings draft before canonical settings adoption.");
            _=RenderSettingsPolicy136.From(canonical); // validate before replacing the live settings reference
            // Session integration supplies the actual persisted canonical owner,
            // never an old-world capture/default. This method is a publication
            // consumer, not a settings reader or a second session loader.
            _shellSettings=canonical;
            _settingsFovOwner136=preserveRestoredCamera?_camera:null;
            _settingsFovApplied136=preserveRestoredCamera?canonical.FieldOfView:null;
            ApplyShellSettings();
        }
        private void PersistSettingsPreview136()=>SettingsPersistence136.PersistPreview(_shellSettings,
            _settingsBefore is not null,_driverSettingsBefore is not null,settings=>settings.Save(_options.StateDir));
        private bool TryFinishSettingsDialog136(bool accept,bool driver)
        {
            bool ok=SettingsDialogCompletion136.TryComplete(accept,_shellSettings,driver?_driverSettingsBefore:_settingsBefore,
                settings=>{_shellSettings=settings;ApplyShellSettings();},settings=>settings.Save(_options.StateDir),out var active,out string error);
            _shellSettings=active;
            if(ok&&!accept&&ReferenceEquals(_settingsCameraBefore136,_camera)&&_settingsFovBefore136 is{}fov&&_camera is not null)
                _camera.FovDegrees=fov;
            _settingsCommitError136=ok?"":"Could not apply settings. Draft kept open; retry or Cancel.";
            if(!ok)
            {
                _settingsProfileStatus=_driverProfileStatus=_settingsCommitError136;
                DebugLog.Add(DebugSeverity.Warning,"settings",error);
            }
            return ok;
        }
    }
}
