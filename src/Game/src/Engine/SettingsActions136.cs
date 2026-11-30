namespace TrainzLab.Engine
{
    using System;
    using System.Text.Json;

    /// <summary>Touch and desktop controls use these same real preference edits.
    /// Preview invokes the production consumers; persistence is owned by OK.</summary>
    public static class SettingsActions136
    {
        public static bool TryChange(ShellSettings settings,string action,Action apply,out string error)
        {
            var before=JsonSerializer.Deserialize<ShellSettings>(JsonSerializer.Serialize(settings))!;
            error="";
            try
            {
                switch(action)
                {
                    case "vsync":settings.VSync=!settings.VSync;break;
                    case "fov":settings.FieldOfView=settings.FieldOfView switch{60=>70,70=>75,75=>55,_=>60};break;
                    case "hud":settings.HudScale=settings.HudScale switch{1=>1.25f,1.25f=>1.5f,_=>1};break;
                    case "autopause":settings.AutoPauseOnFocusLoss=!settings.AutoPauseOnFocusLoss;break;
                    case "fog-less":settings.FogDensityMultiplier=Math.Clamp(settings.FogDensityMultiplier-.1f,0,2);break;
                    case "fog-more":settings.FogDensityMultiplier=Math.Clamp(settings.FogDensityMultiplier+.1f,0,2);break;
                    case "fog-authored":settings.FogDensityMultiplier=1;break;
                    case "chunk-culling":settings.RenderChunkCullingEnabled=!settings.RenderChunkCullingEnabled;break;
                    case "chunk-less":settings.RenderChunkDistanceMetres=Math.Max(0,settings.RenderChunkDistanceMetres-500);break;
                    case "chunk-more":settings.RenderChunkDistanceMetres+=500;break;
                    case "chunk-unlimited":settings.RenderChunkDistanceMetres=0;break;
                    default:throw new NotSupportedException("Unknown settings action: "+action);
                }
                _=RenderSettingsPolicy136.From(settings); // reject nonfinite/invalid requests, do not silently accept a no-op
                apply();return true;
            }
            catch(Exception failure)
            {
                settings.CopyPreferencesFrom(before);
                try{apply();}catch(Exception rollback){error=failure+"\nConsumer rollback: "+rollback;return false;}
                error=failure.ToString();return false;
            }
        }
    }
}
