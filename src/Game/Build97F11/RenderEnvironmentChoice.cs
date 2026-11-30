using OpenTK.Graphics.OpenGL4;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    private string? _environmentSourceRoot97f11;
    private NativeWorldSettings? _surveyorEnvironmentOwner97f11;

    internal void BindSurveyorEnvironment97f11(string mapId, NativeWorldSettings owner)
    {
        if (_surveyorEnvironmentOwner97f11 is not null)
            throw new InvalidOperationException("A Surveyor environment already owns the renderer.");
        ConfigureWorldEnvironment111(mapId, owner);
        _surveyorEnvironmentOwner97f11 = owner;
    }

    internal void ReleaseSurveyorEnvironment97f11(NativeWorldSettings owner)
    {
        if (!ReferenceEquals(owner, _surveyorEnvironmentOwner97f11)) return;
        _surveyorEnvironmentOwner97f11 = null;
        _worldEnvironmentMap111 = null;
    }
    private readonly Dictionary<string, string> _defaultSkyIds97f11 = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Normal, string Storm, string Night)> _skyChoices97f11 = new(StringComparer.Ordinal);
    private readonly Dictionary<string, WaterRender97f11> _waterChoices97f11 = new(StringComparer.Ordinal);

    private sealed record WaterRender97f11(EnvironmentAssets97f11.Water Style, Texture Opacity,
        OriginalWaterAnimation93? Animation, Texture2DArray? Frames) : IDisposable
    {
        public void Dispose()
        {
            Frames?.Dispose();
            Opacity.Dispose();
        }
    }

    internal string? DefaultSkyId97f11()
    {
        var map = _worldEnvironmentMap111 == "new-route" ? "outback-australia" : _worldEnvironmentMap111;
        return map is not null ? _defaultSkyIds97f11.GetValueOrDefault(map) : null;
    }

    private (string Normal, string Storm, string Night)? ResolveSkyTextures97f11()
    {
        var map = _worldEnvironmentMap111 == "new-route" ? "outback-australia" : _worldEnvironmentMap111;
        if (map is null || !_skyRoutes113.TryGetValue(map, out var authored)) return null;
        string? selected = _worldEnvironmentSettings111?.SkyAsset97f11;
        if (selected is null || selected == DefaultSkyId97f11() || _environmentSourceRoot97f11 is not { } root)
            return authored;
        if (_skyChoices97f11.TryGetValue(selected, out var ready)) return ready;
        var sky = EnvironmentAssets97f11.Load(root).Skies.Single(s => s.Id == selected);
        var parts = new[] { sky.Normal, sky.Storm, sky.Night };
        var staged = new List<(string Key, Texture Texture)>(parts.Length);
        try
        {
            foreach (var source in parts)
                staged.Add(("surveyor-environment/" + source.File, EnvironmentAssets97f11.Texture(root, source)));
            foreach (var pair in staged) _weatherTextures113.Add(pair.Key, pair.Texture);
            return _skyChoices97f11[selected] = (staged[0].Key, staged[1].Key, staged[2].Key);
        }
        catch
        {
            foreach (var pair in staged)
            {
                _weatherTextures113.Remove(pair.Key);
                pair.Texture.Dispose();
            }
            throw;
        }
    }

    private WaterRender97f11? ResolveWaterStyle97f11(string? authored)
    {
        string? selected = _worldEnvironmentSettings111?.WaterAsset97f11;
        string? style = selected ?? (authored is null ? null : EnvironmentAssets97f11.WaterReplacement(authored));
        // The existing route Choppy appearance, with its GND colour and texture,
        // is retained on routes that have no explicit environment edit.
        if (style is null || (selected is null && style == "-1:6342") || _environmentSourceRoot97f11 is not { } root)
            return null;
        if (_waterChoices97f11.TryGetValue(style, out var ready)) return ready;
        var definition = EnvironmentAssets97f11.Load(root).Waters.SingleOrDefault(w => w.Id == style);
        if (definition is null) return null;
        var opacity = EnvironmentAssets97f11.Texture(root, definition.OpacityTexture);
        Texture2DArray? frames = null;
        try
        {
            var animation = definition.Animation is { } file
                ? OriginalWaterAnimation93.ReadCaptured97f11(EnvironmentAssets97f11.Read(root, file), file.Sha256)
                : null;
            if (animation is not null)
            {
                frames = new(animation.Width, animation.Height, animation.FrameCount,
                    TextureMinFilter.Linear, TextureMagFilter.Linear, false, true);
                for (int frame = 0; frame < animation.FrameCount; frame++)
                    frames.UploadLayer97f11(frame, animation.RgbaFrame(frame), transferPixels: true, generateMipmaps: false);
            }
            return _waterChoices97f11[style] = new(definition, opacity, animation, frames);
        }
        catch
        {
            frames?.Dispose();
            opacity.Dispose();
            throw;
        }
    }

    private void DisposeWaterChoices97f11()
    {
        foreach (var water in _waterChoices97f11.Values) water.Dispose();
        _waterChoices97f11.Clear();
    }
}
