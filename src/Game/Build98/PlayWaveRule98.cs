using System.Text.Json;

namespace TrainzLab.Engine;

internal static class PlayWaveRule98
{
    internal const string Asset = "playwaverule.htmlassetkuid";
    internal const string Wave = "playwaverule.wavename";
    internal const string Sleep = "playwaverule.sleepmode";
    internal const string Schema = "original-play-wave98/1";

    internal static string CataloguePath(string root) => Path.Combine(root, "ui", "profile-rules", "play-wave-assets98.json");
    internal static string WaveName(string? name) => string.IsNullOrEmpty(name) ? "index" : name;

    internal static (string Asset, string? File, double WaitSeconds) Resolve(JsonElement properties, JsonElement catalogue)
    {
        string asset = CompiledSessionProperties83.Text(properties, Asset);
        if (!catalogue.TryGetProperty(asset, out var installed)) return (asset, null, 0);
        string wave = WaveName(CompiledSessionProperties83.Text(properties, Wave));
        string? file = (wave + ".wav").Replace('\\', '/').ToLowerInvariant();
        var files = installed.GetProperty("files");
        if (!files.TryGetProperty(file, out _))
        {
            // Older port-authored sessions can have a literal .wav filename. Keep their existing lookup.
            string legacy = wave.Replace('\\', '/').ToLowerInvariant();
            file = legacy.EndsWith(".wav", StringComparison.Ordinal) && files.TryGetProperty(legacy, out _) ? legacy : null;
        }
        return (asset, file, CompiledSessionProperties83.Flag(properties, Sleep, true) ? 0 : 2);
    }
}

public sealed partial class TrainzLabWindow
{
    private JsonElement? _playWaveAssets98;

    private CompiledSessionEffectResult83 ApplyPlayWave98(JsonElement properties)
    {
        if (_playWaveAssets98 is null)
        {
            using var source = JsonDocument.Parse(File.ReadAllBytes(PlayWaveRule98.CataloguePath(_options.AssetsDir)));
            if (source.RootElement.GetProperty("schema").GetString() != PlayWaveRule98.Schema)
                throw new InvalidDataException("Unknown original Play Sound asset catalogue.");
            _playWaveAssets98 = source.RootElement.GetProperty("assets").Clone();
        }
        string identity = CompiledSessionProperties83.Text(properties, PlayWaveRule98.Asset);
        var selectedProperty = CompiledSessionProperties83.Find(properties, PlayWaveRule98.Asset);
        string selected = selectedProperty is { } field
            ? TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.RuleIdentity(field, identity) : identity;
        var wave = PlayWaveRule98.Resolve(properties, _playWaveAssets98.Value);
        if (!_playWaveAssets98.Value.TryGetProperty(identity, out _))
        {
            var installed = TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.ReadCatalogue(_options.StateDir);
            var local = TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.Select(installed.Values, selected);
            if (local is not null)
            {
                string name = PlayWaveRule98.WaveName(CompiledSessionProperties83.Text(properties, PlayWaveRule98.Wave));
                string? file = local.Find(name + ".wav", TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.IsWave) ??
                    local.Find(name, TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.IsWave);
                if (file is not null && _worldRawSounds is { } localSound)
                    localSound.PlayClassicHtml98(local, file);
                return new(true, WaitSeconds: CompiledSessionProperties83.Flag(properties, PlayWaveRule98.Sleep, true) ? 0 : 2);
            }
        }
        if (wave.File is { } filename && _worldRawSounds is { } sound)
        {
            // Original World.Play2DSound invokes the non-positional, non-looping World.PlaySound overload.
            sound.Play(new(wave.Asset, filename, 0x447a0000, 0x3f800000, 0x447a0000, null, null, 0));
        }
        return new(true, WaitSeconds: wave.WaitSeconds);
    }
}
