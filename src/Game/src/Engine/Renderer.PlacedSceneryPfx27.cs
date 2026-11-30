#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

// ROOT-only proposal: invokes its current particle consumer, not a new shader,
// instance ownership registry or scenery-mesh/visibility-mask implementation.
public sealed partial class Renderer
{
    private Func<IReadOnlyList<PlacedSceneryPfx27.DrawBatch>>? _placedPfx27;
    public IDisposable BindPlacedParticleProducer27(Func<IReadOnlyList<PlacedSceneryPfx27.DrawBatch>> actualProducer)
    {
        if(_placedPfx27 is not null)throw new InvalidOperationException("Placed PFX draw producer already owned.");
        _placedPfx27=actualProducer??throw new ArgumentNullException(nameof(actualProducer));return new ParticleLease27(this,actualProducer);
    }
    private sealed class ParticleLease27 : IDisposable
    {
        private Renderer? _owner;private readonly Func<IReadOnlyList<PlacedSceneryPfx27.DrawBatch>> _producer;
        internal ParticleLease27(Renderer owner,Func<IReadOnlyList<PlacedSceneryPfx27.DrawBatch>> producer){_owner=owner;_producer=producer;}
        public void Dispose(){if(_owner is {} owner){if(!ReferenceEquals(owner._placedPfx27,_producer))throw new InvalidOperationException("Foreign placed-PFX draw lease.");owner._placedPfx27=null;_owner=null;}}
    }
    private void DrawAllParticleInputs27(Camera camera,Matrix4 viewProj)
    {
        if(_placedPfx27 is null){DrawEngineSmoke(camera,viewProj);return;}
        var originalParticles=SmokeParticles;string? originalTexture=SmokeTexturePath;
        // Preflight the ENTIRE publication before its first GL draw.
        var batches=ParticleRenderSubmission27.Compose(camera.Position,originalTexture,originalParticles,_placedPfx27(),EngineSmokeSystem.MaximumParticles);
        int instances=0,calls=0;
        try
        {
            foreach(var batch in batches)
            {
                SmokeParticles=batch.Particles;SmokeTexturePath=batch.TexturePath;
                DrawEngineSmoke(camera,viewProj);instances+=SmokeInstancesDrawn;calls+=SmokeDrawCalls;
            }
        }
        finally
        {
            SmokeParticles=originalParticles;SmokeTexturePath=originalTexture;
            SmokeInstancesDrawn=instances;SmokeDrawCalls=calls;
        }
    }
}
#endif
