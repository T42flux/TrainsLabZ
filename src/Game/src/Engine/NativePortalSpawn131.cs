using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

// Script-side seam only. The native leaves must be supplied by the composed
// current world. This file does not translate 60f into any pose or click plane.
internal static class NativePortalSpawn131
{
    internal sealed record CreateRequest(string Kuid,uint Buildable,string Track,float Argument,bool Direction);
    internal sealed record RepositionRequest(uint Vehicle,uint Prior,int OwnEnd,int PriorEnd);
    internal sealed record Created(uint Manager,uint Vehicle);

    internal interface ICanonicalWorld
    {
        // Registry receiver 430a24, NOT historical44fdb0/QuickDrive bulk spawn.
        // A null result is the actual native CreateTrain failure.
        Created? CreateAtBuildable(CreateRequest request,NativePortalRecipeSpawnOrigin131 origin);
        bool IsCurrentVehicle(uint identity,string? requiredKuid=null);
        bool IsCurrentManager(uint identity);
        bool IsCurrentBuildable(uint identity);
        bool IsCurrentPermit(uint identity);
        bool IsGrantedPermit(uint identity);
        IReadOnlyList<uint> CurrentMembers(uint manager);
        void ShowInConsistMenu(uint manager,bool show);
        // Owned by leaf126/constructor-final130. Do not create another number store.
        void SetRunningNumber(uint vehicle,string value);
        void LoadVehicle(uint vehicle,NativePortalVehicle83 descriptor);
        int GetRelationToTrack(uint vehicle,uint buildable,string track);
        // Registry receiver547200. Includes canonical peer clear,541af8,
        // 545054,9b0 clear and !53bc88 result; not a pose-field assignment.
        bool Reposition(RepositionRequest request);
        void DeleteVehicle(uint vehicle);
        uint CurrentManager(uint vehicle);
        // Owned by portal-permit131. Same permit identity and actual requester/
        // client owner; never release/re-request/force grant.
        void TransferSamePermit(uint permit,uint manager);
        void Reverse(uint vehicle);
        void UpdateEmissionThrottle(uint vehicle,float minimumSpeed);
    }

    internal static CreateRequest PrepareCreate(NativePortalVehicle83 descriptor,uint buildable)
    {
        if(buildable==0||string.IsNullOrEmpty(descriptor.Kuid))throw new InvalidDataException("CreateTrain requires the original Buildable and descriptor KUID.");
        // Original GSL EmitNewVehicle offsets23..44, binary32 bits0x42700000.
        return new(descriptor.Kuid,buildable,"out_track0",BitConverter.Int32BitsToSingle(1114636288),true);
    }
    internal static RepositionRequest PrepareReposition(uint vehicle,uint prior,int relation)
    {
        if(vehicle==0||prior==0||vehicle==prior)throw new InvalidDataException("Reposition requires two distinct canonical vehicles.");
        // Offsets169..223: relation==1 selects prior end2; every other int end1.
        return new(vehicle,prior,1,relation==1?2:1);
    }
    internal static uint Emit(ICanonicalWorld world,uint buildable,uint previous,uint permit,
        NativePortalVehicle83 descriptor,NativePortalRecipeSpawnOrigin131 origin)
    {
        ArgumentNullException.ThrowIfNull(world);
        origin.ValidateDescriptor(descriptor);
        if(!world.IsCurrentBuildable(buildable)||!world.IsCurrentPermit(permit)||!world.IsGrantedPermit(permit)||
            previous!=0&&!world.IsCurrentVehicle(previous))throw new InvalidDataException("Portal spawn has a foreign/stale canonical receiver.");
        var request=PrepareCreate(descriptor,buildable);
        var created=world.CreateAtBuildable(request,origin);
        if(created is null)return 0;
        uint manager=created.Manager,car=created.Vehicle;
        if(car==0||car==previous||!world.IsCurrentVehicle(car,descriptor.Kuid)||!world.IsCurrentManager(manager)||
            world.CurrentManager(car)!=manager||!world.CurrentMembers(manager).SequenceEqual(new[]{car}))
            throw new InvalidDataException("CreateTrain did not return its actual current single-car owners.");
        world.ShowInConsistMenu(manager,false);
        if(descriptor.RunningNumber.Length>0)world.SetRunningNumber(car,descriptor.RunningNumber);
        world.LoadVehicle(car,descriptor);
        if(previous!=0)
        {
            var move=PrepareReposition(car,previous,world.GetRelationToTrack(previous,buildable,request.Track));
            if(!world.Reposition(move))
            {
                // Original script251..265, not a fictional native pose rollback.
                world.DeleteVehicle(car);return previous;
            }
            manager=world.CurrentManager(car);
            if(!world.IsCurrentManager(manager))throw new InvalidDataException("Reposition lost its canonical current manager.");
        }
        world.TransferSamePermit(permit,manager);
        if(!descriptor.Facing)world.Reverse(car);
        world.UpdateEmissionThrottle(car,5f);
        return car;
    }
}

// Independent recipe provenance. A recipe has no invented consist-asset KUID,
// source profile offset or captured route-parent identity. Ordinary-save wiring
// must store this carrier separately from NativeQuickDrivePlacementOrigin.
internal sealed record NativePortalRecipeSpawnOrigin131(int Version,string SourceKind,string SourcePath,
    string SourceContentSha256,JsonElement Recipe,string DescriptorSha256,int DescriptorIndex,int Repetition,
    string ModelKuid,string ModelContentSha256)
{
    internal static string Hash(ReadOnlySpan<byte> bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string RecipeHash(JsonElement soup)=>Hash(JsonSerializer.SerializeToUtf8Bytes(soup));
    private static bool Sha(string? value)=>value is{Length:64}&&value.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
    internal static NativePortalRecipeSpawnOrigin131 Prepare(string sourceKind,string sourcePath,ReadOnlySpan<byte> sourceContent,
        JsonElement recipe,int descriptorIndex,int repetition,string modelKuid,ReadOnlySpan<byte> modelContent)
    {
        if(sourceContent.IsEmpty||modelContent.IsEmpty)throw new InvalidDataException("Original recipe/model content witness is empty.");
        var result=new NativePortalRecipeSpawnOrigin131(1,sourceKind,sourcePath,Hash(sourceContent),recipe.Clone(),RecipeHash(recipe),
            descriptorIndex,repetition,modelKuid,Hash(modelContent));
        result.Validate();return result;
    }
    internal NativePortalVehicle83 Validate()
    {
        if(Version!=1||SourceKind is not("original-source-soup" or "consumed-source-soup" or "original-schema-fixture")||
            string.IsNullOrEmpty(SourcePath)||SourcePath.Contains('\0')||!Sha(SourceContentSha256)||!Sha(DescriptorSha256)||!Sha(ModelContentSha256)||
            Recipe.ValueKind!=JsonValueKind.Object||RecipeHash(Recipe)!=DescriptorSha256)
            throw new InvalidDataException("Portal recipe provenance is missing, changed or unsupported.");
        var parsed=NativePortalRecipe83.Parse(Recipe);
        if(DescriptorIndex<0||DescriptorIndex>=parsed.Vehicles.Length)throw new InvalidDataException("Portal descriptor index is not in its source Soup.");
        var descriptor=parsed.Vehicles[DescriptorIndex];
        if(Repetition<0||Repetition>=Math.Max(1,descriptor.Number)||descriptor.Kuid!=ModelKuid)
            throw new InvalidDataException("Portal repeated descriptor/model witness differs.");
        return descriptor;
    }
    internal void ValidateDescriptor(NativePortalVehicle83 descriptor)
    {
        var expected=Validate();
        if(expected.Kuid!=descriptor.Kuid||expected.RunningNumber!=descriptor.RunningNumber||expected.Facing!=descriptor.Facing||
            expected.Number!=descriptor.Number||!expected.Loads.SequenceEqual(descriptor.Loads))
            throw new InvalidDataException("Portal request is not the hashed source descriptor.");
    }
    internal void ValidateContent(ReadOnlySpan<byte> sourceContent,ReadOnlySpan<byte> modelContent)
    {
        Validate();
        if(sourceContent.IsEmpty||modelContent.IsEmpty||Hash(sourceContent)!=SourceContentSha256||Hash(modelContent)!=ModelContentSha256)
            throw new InvalidDataException("Portal source/model content changed since preparation.");
    }
    internal NativePortalRecipeSpawnOrigin131 Capture()=>this with{Recipe=Recipe.Clone()};
}
