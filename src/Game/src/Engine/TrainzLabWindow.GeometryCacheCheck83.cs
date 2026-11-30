using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly string? _geometryCacheCheckPath83=OptionalDiagnosticPath83("TRAINZLAB_GEOMETRY_COMPARE83");
    private long _geometryCacheCheckFrame83;
    private void CheckGeometryCacheIfRequested83()
    {
        if(string.IsNullOrEmpty(_geometryCacheCheckPath83)||_scene is null||_nativeSession is null||
            _shellState is not(ShellStateKind.Driver or ShellStateKind.Paused))return;
        if(++_geometryCacheCheckFrame83%60!=0)return;
        var check=_scene.CompareNativeGeometryCache83();
        string path=Path.GetFullPath(_geometryCacheCheckPath83);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.AppendAllText(path,JsonSerializer.Serialize(new{clock=_clock,frame=_geometryCacheCheckFrame83,check})+Environment.NewLine);
        if(check.Mismatches!=0)throw new InvalidDataException("Cached renderer geometry differs from a fresh track walk: "+string.Join("; ",check.Differences));
    }
}
