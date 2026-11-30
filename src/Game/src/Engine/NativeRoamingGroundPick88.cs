using System;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

// Original419aa0 normal perspective path: .5m coarse march then bounded
// screen-space correction against the SAME loaded native height owner.
// Does not modify geometry, source heights, camera pose, RNG or physics.
public static class NativeRoamingGroundPick88
{
    private static Vector3 Native(Vector3 p)=>new(p.X,-p.Z,p.Y);
    private static float Length(Vector3 p)
    {float square=p.Y*p.Y+p.X*p.X+p.Z*p.Z;return square>0?square*(1/MathF.Sqrt(square)):0;}
    public static bool Pick(Camera camera,float width,float height,Vector2 pixel,
        Func<uint,Vector3,float?> sourceHeight,out Vector3 hit)
    {
        hit=default;
        if(width<=0||height<=0||!float.IsFinite(pixel.X)||!float.IsFinite(pixel.Y))return false;
        float targetX=pixel.X/width,targetY=pixel.Y/height;
        float tan=MathF.Tan(MathHelper.DegreesToRadians(Math.Clamp(camera.EffectiveFovDegrees,1,179))*.5f);
        Vector3 up=Vector3.Normalize(Vector3.Cross(camera.Right,camera.Forward));
        Vector3 ray=Vector3.Normalize(camera.Forward+camera.Right*((targetX*2-1)*tan*width/height)+up*((1-targetY*2)*tan));
        Vector3 direction=Native(ray);
        float square=direction.Y*direction.Y+direction.X*direction.X+direction.Z*direction.Z;
        if(square<=0||!float.IsFinite(square))return false;
        direction*=1/MathF.Sqrt(square);
        var origin=NativeRoamingTerrainClearance.FromRenderer(camera.Position);
        uint sector=origin.Sector;Vector3 point=origin.Local;
        bool loadedAtEye=sourceHeight(sector,point).HasValue;
        float gain=loadedAtEye?5f:20f;int iterations=loadedAtEye?20:200;
        Vector3 step=direction*.5f;bool found=false;
        // Native419f54=2000m; repeated binary32 point additions, NOT one
        // direct origin+distance multiply or an arbitrary bisection stop.
        for(int i=0;i<4000;i++)
        {
            point+=step;(sector,point)=NativeTerrainProjection.Normalize(sector,point);
            float? floor=sourceHeight(sector,point);
            if(floor is float y&&float.IsFinite(y)&&y>point.Z)
            {point.Z=y;found=true;break;}
        }
        if(!found)return false; // Missing boards never invent a navigation plane.
        Vector3 right=Native(camera.Right),nativeUp=Native(up),forward=Native(camera.Forward);
        Vector3 Relative()
        {
            int dx=(short)(ushort)sector-(short)(ushort)origin.Sector;
            int dy=(short)(ushort)(sector>>16)-(short)(ushort)(origin.Sector>>16);
            return new(point.X+dx*720f-origin.Local.X,point.Y+dy*720f-origin.Local.Y,point.Z-origin.Local.Z);
        }
        for(int i=0;i<iterations;i++)
        {
            Vector3 relative=Relative();float depth=Vector3.Dot(relative,forward);
            if(depth<=0||!float.IsFinite(depth))continue;
            float sx=.5f+.5f*Vector3.Dot(relative,right)/(depth*tan*width/height);
            float sy=.5f-.5f*Vector3.Dot(relative,nativeUp)/(depth*tan);
            // Original9b5650 caller supplies -5 normalized margin.
            if(sx<=-5||sx>=6||sy<=-5||sy>=6)continue;
            float horizontal=(targetX-sx)*gain,vertical=(sy-targetY)*gain;
            // Original419edc/419ef4: distant correction cannot lift upward.
            if(Length(relative)>1000)vertical=MathF.Min(vertical,0);
            point+=right*horizontal+nativeUp*vertical;
            (sector,point)=NativeTerrainProjection.Normalize(sector,point);
            if(sourceHeight(sector,point) is float floor&&float.IsFinite(floor))point.Z=floor;
        }
        hit=new(point.X+(short)(ushort)sector*720f,point.Z,-(point.Y+(short)(ushort)(sector>>16)*720f));
        return true;
    }
}
