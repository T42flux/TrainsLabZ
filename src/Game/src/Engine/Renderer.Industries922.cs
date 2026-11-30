using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    private void DrawIndustrySmoke922(Scene scene,Camera camera,Matrix4 viewProj)
    {
        if(!_industryTicked929&&scene.ViewerSim is{}sim)scene.TickIndustryPfx922(sim.FrameTime.Seconds,sim.WorldSettings.TimeFraction);
        _industryTicked929=false;
        var particles=scene.IndustryParticleDraw922;if(particles.Count==0)return;
        var original=SmokeParticles;int instances=SmokeInstancesDrawn,draws=SmokeDrawCalls;
        try
        {
            // Reuse the real smoke billboard consumer without truncating either
            // vehicle or industry populations to its per-submission capacity.
            for(int at=0;at<particles.Count;at+=EngineSmokeSystem.MaximumParticles)
            {
                SmokeParticles=particles.Skip(at).Take(EngineSmokeSystem.MaximumParticles).ToArray();
                DrawEngineSmoke(camera,viewProj);instances+=SmokeInstancesDrawn;draws+=SmokeDrawCalls;
            }
        }
        finally{SmokeParticles=original;SmokeInstancesDrawn=instances;SmokeDrawCalls=draws;}
    }
}
