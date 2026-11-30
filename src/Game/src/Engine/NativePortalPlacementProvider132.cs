using TrainzLab.Assets;

namespace TrainzLab.Engine;

// Actual current-world native placement provider. This is not a collection of
// injectable callback returns; both operations call concrete canonical owners.
internal sealed class NativePortalPlacementProvider132(TrainSim world,SceneAssets assets,
    IReadOnlyDictionary<string,QuickDriveVehicleTemplate> models,NativeBuildableTrackBinding132 attached)
{
    //Direct method-group compatible bridge for the sealed131 source adapter.
    //Its external source witness is retained in the new source label; the saved
    //carrier now embeds the exact validated Soup rather than relying on a file.
    internal NativePortalSpawn131.Created? CreateAtBuildable(NativePortalSpawn131.CreateRequest request,
        NativePortalRecipeSpawnOrigin131 source)
    {
        if(!world.CanCreateOrReposition132)return null;
        source.Validate();
        byte[] modelCatalog=File.ReadAllBytes(Path.Combine(assets.AssetsDir,"catalog","quickdrive_vehicle_templates.json"));
        if(NativeRecipePlacementOrigin132.Hash(modelCatalog)!=source.ModelContentSha256)
            throw new InvalidDataException("The source adapter model-content witness differs from the actual current catalog.");
        var saved=NativeRecipePlacementOrigin132.Prepare(source.SourceKind,source.SourcePath+" external-source-sha256:"+source.SourceContentSha256,
            System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(source.Recipe),source.DescriptorIndex,source.Repetition,source.ModelKuid,modelCatalog);
        return CreateAtBuildable(request,saved);
    }
    internal NativePortalSpawn131.Created? CreateAtBuildable(NativePortalSpawn131.CreateRequest request,
        NativeRecipePlacementOrigin132 source)
    {
        if(!world.CanCreateOrReposition132)return null;
        if(request.Buildable!=attached.Buildable||request.Kuid!=source.ModelKuid)
            throw new InvalidDataException("CreateAtBuildable has foreign current Buildable/descriptor provenance.");
        var train=world.CreateAtBuildable132(assets,models,attached,request.Track,request.Argument,request.Direction,source,out _);
        if(train is null)return null;
        if(train.Vehicles.Count!=1||train.NativeIdentity==0||train.Vehicles[0].NativeIdentity==0)
            throw new InvalidDataException("Canonical single-car factory returned incomplete native identities.");
        return new(train.NativeIdentity,train.Vehicles[0].NativeIdentity);
    }
    internal bool Reposition(NativePortalSpawn131.RepositionRequest request)
    {
        if(!world.CanCreateOrReposition132)return false;
        if(world.NativeWorld is null)throw new InvalidOperationException("No actual native world for Reposition.");
        TrainVehicle Resolve(uint id)=>world.NativeWorld.MovementWorldOrder.Single(car=>car.NativeIdentity==id&&
            car.SourceGeometry?.Motion.MotionBlockerWord<1);
        return world.RepositionVehicle132(Resolve(request.Vehicle),Resolve(request.Prior),request.OwnEnd,request.PriorEnd);
    }
}
