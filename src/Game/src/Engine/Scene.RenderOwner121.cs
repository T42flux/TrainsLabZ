namespace TrainzLab.Engine;

public sealed partial class Scene
{
    // Diagnostic lookup only. Existing GPU mesh identity is authoritative; a
    // name or bounding-box match is not substituted for this catalogue key.
    public int DiagnosticCatalogMeshId121(Mesh mesh)
    {
        foreach (var pair in _consistMeshes)
            if (ReferenceEquals(pair.Value, mesh)) return pair.Key;
        return -1;
    }
}
