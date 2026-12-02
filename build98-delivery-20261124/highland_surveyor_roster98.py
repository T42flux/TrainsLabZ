"""Bind the original profile4 fleet and journal its known position edits."""

add("SurveyorHighlandRoster98.cs")
add("NativeVehicleSceneProjection.Highland98.cs")

edit("HighlandProfile4Placement98.cs",
    """    ReadOnlyMemory<byte> MovementSource, ReadOnlyMemory<byte> NamedState);""",
    """    ReadOnlyMemory<byte> MovementSource, ReadOnlyMemory<byte> NamedState,
    int ObjectOffset, ReadOnlyMemory<byte> ObjectSource);""")

edit("HighlandProfile4Placement98.cs",
    """                    profile.AsMemory(at, 28).ToArray(), profile.AsMemory(actor.State, actor.End - actor.State).ToArray()));""",
    """                    profile.AsMemory(at, 28).ToArray(), profile.AsMemory(actor.State, actor.End - actor.State).ToArray(),
                    actor.Start, profile.AsMemory(actor.Start, actor.End - actor.Start).ToArray()));""")

edit("SurveyorAuthoring93.cs",
    """    SurveyorHighlandJunctionEdits98? HighlandJunctions98=null);""",
    """    SurveyorHighlandJunctionEdits98? HighlandJunctions98=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    SurveyorHighlandRosterEdits98? HighlandRoster98=null);""")

edit("SurveyorAuthoring93.cs",
    """        if (value.HighlandJunctions98 is { } highlandJunctions)
            SurveyorHighlandJunctionBank98.ValidateDocument(value, highlandJunctions);""",
    """        if (value.HighlandJunctions98 is { } highlandJunctions)
            SurveyorHighlandJunctionBank98.ValidateDocument(value, highlandJunctions);
        if (value.HighlandRoster98 is { } highlandRoster)
            SurveyorHighlandRoster98.ValidateDocument(value, highlandRoster);""")

edit("NativeTrainAuthoringBank93.cs",
    """public sealed record NativeEditorVehicle93(int Ordinal,SurveyorNativeKuid Resource,bool Reversed,string Name,byte Layer,NativeTrackCoordinate Coordinate,int PrefixOffset,int BodyOffset,int BodyLength,int ActorOffset,int NameOffset,int NameLength,int CoordinateOffset);""",
    """public sealed record NativeEditorVehicle93(int Ordinal,SurveyorNativeKuid Resource,bool Reversed,string Name,byte Layer,NativeTrackCoordinate Coordinate,int PrefixOffset,int BodyOffset,int BodyLength,int ActorOffset,int NameOffset,int NameLength,int CoordinateOffset)
{
    // When present, offsets use the physical profile4 member rather than the legacy container record.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public uint? HighlandActor98 { get; init; }
}""")

edit("NativeVehicleSceneProjection93.cs",
    """public sealed record NativeVehicleSceneMember93(int Consist,int Vehicle,NativeVehicleSource93 Source,AuthoredVehicleSeed Seed,QuickDriveVehicleTemplate Model);""",
    """public sealed record NativeVehicleSceneMember93(int Consist,int Vehicle,NativeVehicleSource93 Source,AuthoredVehicleSeed Seed,QuickDriveVehicleTemplate Model)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public uint? HighlandActor98 { get; init; }
}""")

edit("NativeVehicleSceneProjection93.cs",
    """public sealed class NativeVehicleSceneProjection93""",
    """public sealed partial class NativeVehicleSceneProjection93""")

edit("HighlandProfile4Session98.cs",
    """                    var coordinate = car.Source.Coordinate;
                    uint handle = (uint)coordinate.Edge, distance = BitConverter.SingleToUInt32Bits(coordinate.Distance);
                    var seed = new AuthoredVehicleSeed(1, InputFingerprint, HighlandProfile4Placement98.ProfileSha,
                        car.Source.MovementOffset, handle, distance, coordinate.Flipped, handle, distance, coordinate.Flipped, false);
                    sourceTrack.ValidateSeed(seed);
                    var tangent = track.Tangent(coordinate);
                    if (car.Source.Reversed) tangent = -tangent;
                    var parts = car.Template.Parts.Select(part => new ConsistPartData
                    {
                        MeshId = part.MeshId, Name = part.Name, IsBogey = part.IsBogey,
                        Offset = part.Offset, YawDeg = part.YawDeg, BoneBinding = part.BoneBinding, BoneMatrix = part.BoneMatrix,
                        OriginalContact0 = part.OriginalContact0, OriginalContact1 = part.OriginalContact1,
                        OriginalCouplerFront = part.OriginalCouplerFront, OriginalCouplerRear = part.OriginalCouplerRear
                    }).ToList();
                    cars.Add(new() { Name = car.Source.Name, TraincarKuid = car.Template.Kuid, AuthoredSeed = seed,
                        PreparedPhysics98 = car.Template.Spec, Parts = parts, Position = track.Position(coordinate),
                        WorldYawDeg = MathHelper.RadiansToDegrees(MathF.Atan2(-tangent.X, -tangent.Y)) });
                    group.Add(new(car, seed));""",
    """                    var placed = DescribeCar98(car, sourceTrack, track, car.Source.Coordinate);
                    cars.Add(placed);
                    group.Add(new(car, placed.AuthoredSeed!));""")

edit("HighlandProfile4Session98.cs",
    """        internal static SceneAssets Apply(SceneAssets assets)""",
    """        internal static ConsistVehicleData DescribeCar98(HighlandProfile4Model98 car, AuthoredRouteData sourceTrack,
            NativeAuthoredTrackRoute track, NativeTrackCoordinate coordinate)
        {
            var original = car.Source.Coordinate;
            var seed = new AuthoredVehicleSeed(1, InputFingerprint, HighlandProfile4Placement98.ProfileSha,
                car.Source.MovementOffset, (uint)original.Edge, BitConverter.SingleToUInt32Bits(original.Distance), original.Flipped,
                (uint)coordinate.Edge, BitConverter.SingleToUInt32Bits(coordinate.Distance), coordinate.Flipped, false);
            sourceTrack.ValidateSeed(seed);
            var tangent = track.Tangent(coordinate);
            if (car.Source.Reversed) tangent = -tangent;
            var parts = car.Template.Parts.Select(part => new ConsistPartData
            {
                MeshId = part.MeshId, Name = part.Name, IsBogey = part.IsBogey,
                Offset = part.Offset, YawDeg = part.YawDeg, BoneBinding = part.BoneBinding, BoneMatrix = part.BoneMatrix,
                OriginalContact0 = part.OriginalContact0, OriginalContact1 = part.OriginalContact1,
                OriginalCouplerFront = part.OriginalCouplerFront, OriginalCouplerRear = part.OriginalCouplerRear
            }).ToList();
            return new() { Name = car.Source.Name, TraincarKuid = car.Template.Kuid, AuthoredSeed = seed,
                PreparedPhysics98 = car.Template.Spec, Parts = parts, Position = track.Position(coordinate),
                WorldYawDeg = MathHelper.RadiansToDegrees(MathF.Atan2(-tangent.X, -tangent.Y)) };
        }

        internal static SceneAssets Apply(SceneAssets assets)""")
