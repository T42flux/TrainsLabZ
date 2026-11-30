namespace TrainzLab.Engine
{
    using System;
    using System.Globalization;
    using System.Collections.Generic;
    using OpenTK.Mathematics;

    public sealed partial class TrainzLabWindow
    {
        private string _settingsAdvancedError136="";
        private void ApplyAdvancedRenderSettings136()
        {
            AssertSettingsOwner136();
            _renderer?.ApplyVisibility136(RenderSettingsPolicy136.From(_shellSettings));
            if (_renderer is { } renderer) renderer.Shadows98 = _shellSettings.Shadows;
            ApplyDetail94();
        }
        private void ChangeAdvancedSettings136(string action)
        {
            _settingsAdvancedError136="";
            if(!SettingsActions136.TryChange(_shellSettings,action,ApplyShellSettings,out string error))
            {
                _settingsAdvancedError136="Could not apply setting; previous values restored.";
                DebugLog.Add(DebugSeverity.Warning,"settings",error);
            }
        }
        private void LayoutAdvancedSettings136(float w,float h)
        { LayoutNativeAdvanced87(w,h); }
        private void DrawAdvancedControl136(float w,float h,float x,float y,float width,float height,string text)
        {
            var p=SettingsSourceTextPoint(w,h,x,y);
            _ui!.Rect(p.X,p.Y,width*p.Density,height*p.Density,new Vector4(.08f,.18f,.23f,1));
            _ui.AndroidText(p.X+5*p.Density,p.Y+4*p.Density,text,Vector4.One,p.Density,1,1,0x101u);
        }
        private void DrawAdvancedSettings136(float w,float h)
        { DrawNativeAdvanced87(w,h); }
    }
}
