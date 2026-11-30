#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Lossless original-particle consumer composition. Identity was joined
/// at creation; distance is used ONLY for alpha ordering, never actor matching.
/// Both vehicle and placed populations survive, globally back-to-front.</summary>
public static class ParticleRenderSubmission27
{
    public static IReadOnlyList<PlacedSceneryPfx27.DrawBatch> Compose(Vector3 actualCamera,string? vehicleTexture,IReadOnlyList<EngineSmokeParticle> actualVehicleParticles,IReadOnlyList<PlacedSceneryPfx27.DrawBatch> actualPlaced,int consumerCapacity)
    {
        if(consumerCapacity<=0)throw new ArgumentOutOfRangeException(nameof(consumerCapacity));
        if(!float.IsFinite(actualCamera.X)||!float.IsFinite(actualCamera.Y)||!float.IsFinite(actualCamera.Z))throw new ArgumentException("Nonfinite actual particle camera.");
        var rows=new List<(string Texture,EngineSmokeParticle Particle,int Order)>();
        void Add(string? texture,IReadOnlyList<EngineSmokeParticle> particles)
        {
            if(particles.Count!=0&&string.IsNullOrEmpty(texture))throw new InvalidDataException("Live particles have no original texture consumer.");
            foreach(var p in particles)
            {
                if(!float.IsFinite(p.Position.X)||!float.IsFinite(p.Position.Y)||!float.IsFinite(p.Position.Z)||!float.IsFinite(p.Size)||!float.IsFinite(p.Rotation)||!float.IsFinite(p.Color.X)||!float.IsFinite(p.Color.Y)||!float.IsFinite(p.Color.Z)||!float.IsFinite(p.Color.W))throw new InvalidDataException("Nonfinite live particle publication.");
                rows.Add((texture!,p,rows.Count));
            }
        }
        Add(vehicleTexture,actualVehicleParticles);foreach(var batch in actualPlaced)Add(batch.TexturePath,batch.Particles);
        var sorted=rows.OrderByDescending(p=>(p.Particle.Position-actualCamera).LengthSquared).ThenBy(p=>p.Order).ToArray();
        var result=new List<PlacedSceneryPfx27.DrawBatch>();var current=new List<EngineSmokeParticle>();string? active=null;
        foreach(var row in sorted)
        {
            if(active is not null&&(active!=row.Texture||current.Count==consumerCapacity))
            {result.Add(new(active,current.ToArray()));current.Clear();}
            active=row.Texture;current.Add(row.Particle);
        }
        if(current.Count!=0)result.Add(new(active!,current.ToArray()));return result.AsReadOnly();
    }
}
#endif
