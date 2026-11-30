using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    public bool WorldUserSetCamera89(string canonicalSourceKey)
        =>SourceCameraApi89("World.UserSetCamera(GameObject)",canonicalSourceKey);
    public bool WorldSetCameraMapObject89(string canonicalSourceKey)
        =>SourceCameraApi89("World.SetCamera(MapObject)",canonicalSourceKey);
    public void WorldSetCameraJunction89(string canonicalSourceKey)
    {
        if(!SourceCameraApi89("World.SetCamera(Junction)",canonicalSourceKey))
            throw new InvalidDataException("The source Junction camera target no longer exists.");
    }
    private bool SourceCameraApi89(string api,string canonicalSourceKey)
    {
        if(!IsInProcess83||!Available||string.IsNullOrWhiteSpace(canonicalSourceKey))return false;
        var result=WindowInProcess83("world-camera89",JsonSerializer.SerializeToElement(new{api,sourceKey=canonicalSourceKey}));
        return JsonSerializer.SerializeToElement(result).GetProperty("accepted").GetBoolean();
    }
}
