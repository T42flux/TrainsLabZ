namespace TrainzLab.Engine;

/// <summary>Source single-texture light composition isolated from route shaders.
/// The original default_vsh evaluates lighting per vertex and doubles RGB
/// conditionally in its MAIN_LIGHT/MULTI_LIGHTS branches.
/// The port also admits the source Gloss and Reflective finish programs.
/// The default GLES MAIN path uses the enabled parallel receiver, with zero device ambient;
/// the separate CPU AmbientLight receiver must not be counted a second time.</summary>
internal static class RailyardShader
{
    internal static Shader Create()=>new(StockBumpShader98.Vertex(Vertex),StockBumpShader98.Fragment(Fragment));
    private const string Vertex="""
        #version 430 core
        layout(location=0) in vec3 aPos;
        layout(location=1) in vec3 aNormal;
        layout(location=3) in vec2 aUv;
        uniform mat4 uModel;
        uniform mat4 uViewProj;
        uniform vec3 uLightDir;
        uniform vec3 uAmbient;
        uniform vec3 uParallelAmbient;
        uniform vec3 uParallelDiffuse;
        uniform vec3 uMatAmbient;
        uniform vec3 uMatDiffuse;
        uniform vec3 uMatEmissive;
        uniform int uFinishMode;
        uniform int uHasReflectionMap;
        uniform vec3 uSunSpecular;
        uniform vec3 uCameraPos;
        uniform vec4 uSpecularAndPower;
        out vec3 vSpecular;
        out vec2 vReflectionUv;
        out vec3 vLight;
        out vec3 vDirect;
        out vec3 vWorld;
        out float vSunIncidence;
        out vec2 vUv;
        /* STOCK_BUMP_VERTEX_98 */
        void main(){
            vec3 normal=mat3(uModel)*aNormal;
            float intensity=max(dot(normal,uLightDir),0.0);
            vDirect=intensity*uParallelDiffuse*uMatDiffuse;
            vLight=(uAmbient+uParallelAmbient)*uMatAmbient+uMatEmissive*0.5+vDirect;
            vSunIncidence=intensity;
            vUv=aUv;
            vec4 world=uModel*vec4(aPos,1.0);
            vWorld=world.xyz;
            stockBumpVertex98(mat3(uModel),normal,world.xyz,aUv,uLightDir,uCameraPos);
            vSpecular=vec3(0.0);
            vReflectionUv=vec2(0.5);
            // Reflective uses the captured OneTexture light response and the port's map blend.
            if (uFinishMode == 2)
            {
                vec3 halfAngle=normalize(uLightDir+normalize(uCameraPos-world.xyz));
                float alignment=max(dot(normalize(normal),halfAngle),0.0);
                // Build 98: a shininess below 1 is a 0-1 fraction of the 128 exponent range (narrow glint, no wash).
                float intensity=uSpecularAndPower.w==0.0 ? 1.0 :
                    pow(alignment,uSpecularAndPower.w<1.0 ? uSpecularAndPower.w*128.0 : uSpecularAndPower.w);
                vSpecular=intensity*uSunSpecular*uSpecularAndPower.xyz;
            }
            if (uHasReflectionMap != 0)
            {
                // Build 98: camera-relative, so the showroom reflection slides as the camera orbits.
                vec3 reflected=reflect(normalize((world.xyz-uCameraPos).xzy),normalize(normal.xzy));
                reflected.z+=1.0;
                float lengthSquared=dot(reflected,reflected);
                if (lengthSquared>0.0)
                    vReflectionUv+=reflected.xy*(0.5*inversesqrt(lengthSquared));
            }
            gl_Position=uViewProj*world;
        }
        """;
    private static readonly string Fragment="""
        #version 430 core
        in vec3 vLight;
        in vec3 vDirect;
        in vec3 vWorld;
        in float vSunIncidence;
        in vec3 vSpecular;
        in vec2 vReflectionUv;
        uniform sampler2D uReflectionMap;
        uniform int uHasReflectionMap;
        uniform int uFinishMode;
        uniform float uReflectAmount;
        in vec2 vUv;
        uniform sampler2D uTexture;
        uniform int uHasTexture;
        uniform int uAlphaCut;
        uniform int uTextureAlphaIsOpacity;
        uniform float uOpacity;
        out vec4 FragColor;
        /* STOCK_BUMP_FRAGMENT_98 */
        """ + "\n" + Renderer.SunShadowReceiver98 + "\n" + """
        void main(){
            vec4 tex=uHasTexture==1?texture(uTexture,vUv):vec4(1.0);
            float alpha=uOpacity*(uTextureAlphaIsOpacity==1?tex.a:1.0);
            if(uAlphaCut==1&&alpha<0.5)discard;
            float sunVisibility=sunShadowVisibility98(vWorld,vSunIncidence);
            vec3 color=uBumpMode98 != 0 ? stockBumpFragment98(vUv,tex.rgb,sunVisibility) :
                2.0*(vLight-(1.0-sunVisibility)*vDirect)*tex.rgb+sunVisibility*vSpecular;
            if (uHasReflectionMap != 0)
                color=mix(color,texture(uReflectionMap,vReflectionUv).rgb,uFinishMode==2 ? tex.a : uReflectAmount);
            FragColor=vec4(color,alpha);
        }
        """;
}
