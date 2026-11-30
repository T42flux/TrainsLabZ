namespace TrainzLab.Engine;

public static class NativeEditedJunctionSources93
{
    public static NativeObsActor93 Actor(NativeRemainingScenePlan93 plan,NativeJunctionScriptDefinition source)
    {
        var lever=source.Lever??throw new InvalidDataException("Topology-only source has no serialized native primary actor.");
        var candidates=plan.Source.Obs.Actors.Values.Where(a=>a.Tag==0x6a6e4f62&&a.Key.Id==lever.RecordId&&a.IdOffset+4==lever.RecordOffset&&NativeDomainBytes93.Kuid(a.Resource)==lever.Kuid).Where(a=>
        {
            var c=plan.Scenery.Actors[a.Key].ResolvedCoordinate??a.Coordinate;
            return c is{}value&&unchecked((uint)value.Edge)==lever.Handle&&BitConverter.SingleToUInt32Bits(value.Distance)==lever.DistanceWord&&value.Flipped==lever.Forward;
        }).ToArray();
        if(candidates.Length!=1||!lever.ActorKeys.Contains(source.CanonicalKey))throw new InvalidDataException("Allocated native primary has no unique bank/record/resource/coordinate owner.");
        return candidates[0];
    }
}
