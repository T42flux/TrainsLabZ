namespace TrainzLab.Engine
{
    using System;

    /// <summary>Maps durable preferences to the perf owner's real typed renderer
    /// consumer. No competing visibility implementation or cached no-op exists.</summary>
    public static class RenderSettingsPolicy136
    {
        public static RenderVisibility136 From(ShellSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            // fix6: on phones the renderer always receives a finite 500-4000 m draw distance and the fog that
            // follows it, whatever an older settings file or action wrote.
            float distance=settings.RenderChunkDistanceMetres,fog=settings.FogDensityMultiplier;
            if(ShellSettings.MobileDisplayPolicy){distance=ShellSettings.MobileDrawDistance(distance);fog=ShellSettings.MobileFogForDistance(distance);}
            return new RenderVisibility136{FogDensityMultiplier=fog,
                ChunkCullingEnabled=settings.RenderChunkCullingEnabled,ChunkDistanceMetres=distance}.Validate();
        }
    }
}
