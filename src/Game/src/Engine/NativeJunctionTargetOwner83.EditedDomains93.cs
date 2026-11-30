namespace TrainzLab.Engine;

public sealed partial class NativeJunctionTargetOwner83
{
    private void BuildEditedDomainPrimarySources93(NativeRemainingScenePlan93 plan)
    {
        foreach(var junction in graph.Junctions.Where(j=>!j.Source.TopologyOnly922))
        {
            var actor=NativeEditedJunctionSources93.Actor(plan,junction.Source);var p=actor.Position;string id=junction.Source.CanonicalKey[6..];
            if(!sources.TryAdd(id,new(junction,id,new(p.SectorX,p.SectorY,p.X,p.Y,p.Z))))throw new InvalidDataException("Duplicate current native primary MapObject key.");
        }
        foreach(var source in sources.Values)if(identities.TryFor(source.Id,out _))Bind(source);
    }
}
