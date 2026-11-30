using System.Diagnostics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    private Shader? _waterShader;
    private readonly Stopwatch _waterTime=Stopwatch.StartNew();
    private double _waterClockInput97f11;
    private float _waterClockSeconds97f11;
    private OriginalWaterAnimation93? _waterAnimation93;

    private void AdvanceWaterClock97f11(double simulationSeconds)
    {
        if (!double.IsFinite(simulationSeconds) || simulationSeconds < 0) return;
        if (simulationSeconds < _waterClockInput97f11)
            _waterClockSeconds97f11 = (float)simulationSeconds;
        else
            _waterClockSeconds97f11 += (float)(simulationSeconds - _waterClockInput97f11);
        _waterClockInput97f11 = simulationSeconds;
    }
    private Texture2DArray? _waterNormalFrames93;
    public bool OriginalWaterAnimationLoaded93=>_waterAnimation93 is not null&&_waterNormalFrames93 is not null;
    public int OriginalWaterFramesDrawn93 {get;private set;}
    private void LoadOriginalWaterAnimation93(string assetsDir)
    {
        if(OriginalWaterAnimationLoaded93)return;
        var source=OriginalWaterAnimation93.Load(System.IO.Path.Combine(assetsDir,"effects","water","choppy-original.anim"));
        var gpu=new Texture2DArray(source.Width,source.Height,source.FrameCount,TextureMinFilter.Linear,TextureMagFilter.Linear,false,true);
        try
        {
            for (int frame = 0; frame < source.FrameCount; frame++)
                gpu.UploadLayer97f11(frame, source.RgbaFrame(frame), transferPixels: true, generateMipmaps: false);
        }
        catch{gpu.Dispose();throw;}
        _waterAnimation93=source;_waterNormalFrames93=gpu;
    }
    private const string WaterVertex = """
        #version 430 core
        layout(location=0) in vec3 aPos;
        uniform mat4 uViewProj;
        uniform vec3 uCamera;
        out vec3 world;
        out float fresnel98;
        void main()
        {
            world = aPos;
            // e3da10 evaluates Fresnel at the flat tile, before sampling wave normals.
            // Native Z-up becomes port Y-up. Both faces retain the existing water-side policy.
            vec3 eye = uCamera - aPos;
            float lengthSquared = dot(eye, eye);
            float normalFacing = lengthSquared > 0.0 ? abs(eye.y) * inversesqrt(lengthSquared) : 1.0;
            float grazing = 1.0 - normalFacing;
            float squared = grazing * grazing;
            // 952ff8 and 953160 initialize material+128 to 3ca3d70a.
            // 954a98 supplies (base, 1 - base) to the native fresTerm uniform.
            const float normalReflectance = 0.02;
            fresnel98 = squared * squared * (1.0 - normalReflectance) + normalReflectance;
            gl_Position = uViewProj * vec4(aPos,1);
        }
        """;
    // Coverage/heights remain source exact. For the admitted Choppy resource use
    // the actual original WANI normal frames, not a re-created noise generator.
    // The pre-existing environment reflection remains separately qualified.
    private static readonly string WaterFragment = """
        #version 430 core
        in vec3 world;
        in float fresnel98;
        out vec4 fragColor;
        uniform vec4 uColor;
        uniform vec4 uUv;
        uniform vec4 uNoise;
        uniform vec3 uCamera, uLight, uSky, uFog, uCameraForward;
        uniform float uTime, uPeriod, uNormalScale, uOpacity, uFogDensity, uDrawDistance927;
        uniform int uOctaves;
        uniform sampler2D uOpacityTexture;
        uniform sampler2DArray uNormalFrames93;
        uniform samplerCube uSkyReflection98;
        uniform int uSkyReflectionAvailable98;
        uniform vec3 uFrame93;
        uniform int uOriginalNormal93;
        """ + "\n" + SunShadowReceiver98 + "\n" + """
        vec2 gradient(vec2 p) {
            float h=fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453)*6.2831853;
            return vec2(cos(h),sin(h));
        }
        float noise(vec2 p) {
            vec2 i=floor(p),f=fract(p),v=f*f*f*(f*(f*6-15)+10);
            return mix(mix(dot(gradient(i),f),dot(gradient(i+vec2(1,0)),f-vec2(1,0)),v.x),
                mix(dot(gradient(i+vec2(0,1)),f-vec2(0,1)),dot(gradient(i+vec2(1,1)),f-vec2(1,1)),v.x),v.y);
        }
        float waves(vec2 p) {
            float phase=6.2831853*uTime/uPeriod;
            vec2 shift=vec2(cos(phase),sin(phase))*uNoise.y;
            float v=0,weight=0.5;
            for(int i=0;i<8;i++) {
                if(i>=uOctaves) break;
                v+=weight*noise(p+shift);
                p=p*2.0+vec2(13.1,7.7); weight*=0.5;
            }
            return v;
        }
        void main() {
            vec3 n;
            if(uOriginalNormal93!=0) {
                vec2 uv=vec2(world.x,-world.z)/20*uUv.xy+uTime*uUv.zw;
                // Original psWaterMatInterpES then psWaterMatWaveAnimReflES:
                // interpolate packed frames, bx2; local Z-up -> port Y-up.
                vec3 encodedNormal93=mix(texture(uNormalFrames93,vec3(uv,uFrame93.x)).rgb,
                    texture(uNormalFrames93,vec3(uv,uFrame93.y)).rgb,uFrame93.z);
                vec3 wave=2.0*encodedNormal93-1.0;
                n=normalize(vec3(wave.x,wave.z,-wave.y));
            } else {
                vec2 p=world.xz*uNoise.x;
                float e=0.04;
                vec2 slope=vec2(waves(p+vec2(e,0))-waves(p-vec2(e,0)),
                    waves(p+vec2(0,e))-waves(p-vec2(0,e)))/(2*e);
                n=normalize(vec3(-slope.x*uNormalScale*0.12,1,-slope.y*uNormalScale*0.12));
            }
            vec3 view=normalize(uCamera-world);
            if(view.y<0) n=-n;
            // The original cube branch samples the sky in the wave's reflected eye direction.
            vec3 sky = uSkyReflectionAvailable98 != 0
                ? texture(uSkyReflection98, reflect(-view, n)).rgb : uSky;
            float incidence=max(dot(n,uLight),0);
            // Choppy animates the lighting normal over a flat native tile.
            // The tile's receiver depth and slope stay fixed across those frames.
            float sunVisibility=sunShadowVisibility98(world,abs(uLight.y));
            float spec=pow(max(dot(reflect(-uLight,n),view),0),80)*0.35*sunVisibility;
            vec3 color=mix(uColor.rgb*(0.65+0.35*incidence*sunVisibility),sky,fresnel98)+spec;
            vec2 uv=vec2(world.x,-world.z)/20*uUv.xy+uTime*uUv.zw;
            float opacity=mix(1,texture(uOpacityTexture,uv).r,uOpacity);
            float depth=dot(world-uCamera,uCameraForward);
            float fog=1-exp(-uFogDensity*uFogDensity*depth*depth);
            vec3 outColor=mix(color,uFog,clamp(fog,0,1));
            if(uDrawDistance927>0.0){float edge=length(world-uCamera);if(edge>uDrawDistance927)discard;
                outColor=mix(outColor,uFog,smoothstep(uDrawDistance927*0.85,uDrawDistance927,edge));}
            fragColor=vec4(outColor,uColor.a*opacity);
        }
        """;

    private void DrawWater(Scene scene, Camera camera, Matrix4 viewProj)
    {
        var water=scene.Assets.Water;
        if(water is null || scene.WaterMeshes.Count==0) return;
        var selected = ResolveWaterStyle97f11(water.SourceKuid97f11);
        var style = selected?.Style;
        _waterShader ??= new Shader(WaterVertex,WaterFragment);
        _waterShader.Use();
        BindSunShadowReceivers98(_waterShader);
        _waterShader.SetMatrix("uViewProj",viewProj);
        var colour = _worldEnvironmentSettings111?.WaterColour97f11 is { } edit
            ? new Vector4(edit[0], edit[1], edit[2], water.Color.W) : water.Color;
        _waterShader.SetVector4("uColor", colour);
        var scale = style?.Scale ?? water.UvScale;
        var velocity = style?.Velocity ?? water.Scroll;
        _waterShader.SetVector4("uUv",new(scale.X,scale.Y,velocity.X,velocity.Y));
        _waterShader.SetVector4("uNoise",new((style?.Frequency ?? water.Frequency)/(style?.WorldSize ?? water.WorldSize),
            style?.PerlinSpeed ?? water.Speed,0,0));
        _waterShader.SetVector3("uCamera",camera.Position);
        _waterShader.SetVector3("uCameraForward",camera.Forward);
        _waterShader.SetVector3("uLight",_sunDir);
        _waterShader.SetVector3("uSky",_skyHorizon);
        _waterShader.SetVector3("uFog",_fogColor);
        _waterShader.SetFloat("uTime",(float)_waterTime.Elapsed.TotalSeconds);
        _waterShader.SetFloat("uPeriod",style?.Period ?? water.Period);
        _waterShader.SetFloat("uNormalScale",style is null ? water.NormalScale : style.NormalScale * style.MaxHeight);
        _waterShader.SetFloat("uOpacity",style?.Opacity ?? water.OpacityAmount);
        _waterShader.SetFloat("uFogDensity",FogDensity);
        _waterShader.SetFloat("uDrawDistance927",_drawDistance927);
        _waterShader.SetInt("uOctaves",style?.Octaves ?? water.Octaves);
        _waterShader.SetInt("uOpacityTexture",0);
        (selected?.Opacity ?? scene.WaterOpacity!).Bind(TextureUnit.Texture0);
        var animation = selected is not null ? selected.Animation : _waterAnimation93?.Matches(water) is true ? _waterAnimation93 : null;
        var normals = selected is not null ? selected.Frames : _waterNormalFrames93;
        bool original93 = animation is not null && normals is not null;
        _waterShader.SetInt("uOriginalNormal93",original93?1:0);_waterShader.SetInt("uNormalFrames93",1);
        if(original93)
        {
            var frame = animation!.At(_waterClockSeconds97f11);
            _waterShader.SetVector3("uFrame93",new(frame.First,frame.Next,frame.Mix));
            normals!.Bind(TextureUnit.Texture1);
        }
        BindWaterSky98(scene);
        // Leave the conventional active unit for following source renderers.
        GL.ActiveTexture(TextureUnit.Texture0);
        SetBlend(true);
        GL.Disable(EnableCap.CullFace);
        // Terrain/bridge/train depth remains active; no water depth write,
        // so land masks source tiles and multiple levels sort back to front.
        // fix6: water beyond the draw distance (or outside the view) is not drawn; exact per-batch bounds.
        var frustum927=Frustum.FromViewProj(viewProj);
        foreach(var batch in scene.WaterMeshes.OrderByDescending(b=>(b.Centre-camera.Position).LengthSquared))
        {
            if(scene.WaterBounds927.TryGetValue(batch.Mesh,out var bounds)&&
               (BeyondDrawDistance927(bounds.Min,bounds.Max)||!frustum927.IntersectsAabb(bounds.Min,bounds.Max))){WaterBatchesCulled927++;continue;}
            batch.Mesh.Draw(); Count(batch.Mesh.IndexCount,1); WaterBatchesDrawn927++;
            if(original93)OriginalWaterFramesDrawn93++;
        }
        GL.Enable(EnableCap.CullFace); SetBlend(false);
    }
}
