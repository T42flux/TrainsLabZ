using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using StbImageSharp;

namespace TrainzLab.Engine;

/// <summary>One VM-decided signal lamp to draw (report 33): world centre,
/// RGB from the asset's own lights block, world-space glow radius.</summary>
public readonly record struct SignalLampDraw(Vector3 Center, Vector3 Color,
    float Size, Vector3? Facing = null, string? TexturePath = null,
    bool Headlight = false, float Intensity = 1f, bool SurfaceLight = true,
    NativeCoronaState? Corona = null,string? SurfaceId = null,
    Vector3? SurfacePosition = null,Vector3? SurfaceFacing = null,
    float SurfacePower = 1,float SurfaceRangeScale = 1,float SurfaceConeScale = 1);

/// <summary>
/// Single-pass directional renderer with a procedural sky gradient and distance
/// fog. One shader covers textured scenery and consist parts (albedo = texture *
/// baseColor), blended terrain ground splat (up to 32 palette layers sampled
/// through per-section weight fields), the ballast bed, textured rails,
/// instanced sleepers and instanced scenery batches. Per-placement frustum
/// culling happens on the CPU before each instanced draw.
/// </summary>
public sealed partial class Renderer : IDisposable
{
    private const string VertexSource = @"#version 430 core
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec3 aColor;
layout(location = 3) in vec2 aUv;
layout(location = 4) in vec4 iM0;
layout(location = 5) in vec4 iM1;
layout(location = 6) in vec4 iM2;
layout(location = 7) in vec4 iM3;
layout(location = 8) in float aSection;
uniform mat4 uModel;
uniform mat4 uViewProj;
uniform int uInstanced;
uniform float uGroundTile;
uniform int uHeadlightCount;
uniform int uHasReflectionMap;
uniform int uFinishMode;
uniform vec4 uFinishSpecularAndPower;
uniform vec3 uSunSpecular;
uniform vec3 uLightDir;
uniform vec3 uCameraPos;
uniform vec3 uHeadlightPosition[64];
uniform vec3 uHeadlightDirection[64];
uniform float uHeadlightPower[64];
uniform float uHeadlightRangeScale[64];
uniform float uHeadlightConeScale[64];
out vec3 vNormal;
out vec3 vColor;
out vec2 vUv;
out vec2 vGroundUv;
out vec3 vWorld;
out vec3 vHeadlight;
out vec2 vReflectionUv;
out vec3 vSurfaceSpecular;
flat out int vSection;
/* STOCK_BUMP_VERTEX_98 */
" + HighlandTrackPbrShader98.Vertex + @"
void main()
{
    mat4 model = (uInstanced == 1) ? mat4(iM0, iM1, iM2, iM3) : uModel;
    vec4 world = model * vec4(aPos, 1.0);
    vNormal = mat3(model) * aNormal;
    vColor = aColor;
    vUv = aUv;
    vGroundUv = world.xz / max(uGroundTile, 0.001);
    vWorld = world.xyz;
    stockBumpVertex98(mat3(model),vNormal,world.xyz,aUv,uLightDir,uCameraPos);
    vHighlandTangent98 = uHighlandPbr98 != 0 ? mat3(model) * aStockTangent98 : vec3(0.0);
    vReflectionUv = vec2(0.5);
    vSurfaceSpecular = vec3(0.0);
    // Keep ANG1 Reflective lighting. Local Classic lighting can also bind
    // the existing direct highlight without installing an environment map.
    if (uFinishMode == 2 || uFinishMode == 3)
    {
        // vs3DCoreGLSLMaterial e44aa0. The model is a rigid pose or uniformly scaled.
        // World-space unit vectors give the same dot product as its object-space inputs.
        vec3 halfAngle = normalize(uLightDir + normalize(uCameraPos - world.xyz));
        float alignment = max(dot(normalize(vNormal), halfAngle), 0.0);
        // Define the zero-exponent case explicitly for GLES pow().
        float intensity = uFinishSpecularAndPower.w == 0.0 ? 1.0 :
                          pow(alignment, uFinishSpecularAndPower.w < 1.0 ?
                              uFinishSpecularAndPower.w * 128.0 : uFinishSpecularAndPower.w); // Build 98: 0-1 shininess
        vSurfaceSpecular = intensity * uSunSpecular * uFinishSpecularAndPower.xyz;
    }
    if (uHasReflectionMap != 0)
    {
        vec3 normal = normalize(vNormal);
        // Source sphere map: the native upload flips its Y row. The port
        // world basis is x,z,-y, so native shader coordinates are x,z,y.
        // Build 98: camera-relative, so the reflection slides as the camera moves (see Renderer.cs history).
        vec3 reflected = reflect(normalize((world.xyz - uCameraPos).xzy), normal.xzy);
        reflected.z += 1.0;
        float lengthSquared = dot(reflected, reflected);
        if (lengthSquared > 0.0)
            vReflectionUv += reflected.xy * (0.5 * inversesqrt(lengthSquared));
    }
    // Original9f5c0c lights vertices and packs each RGB contribution before
    // saturating addition. Interpolate this result, rather than a fragment cone.
    vHeadlight=vec3(0.0);
    // Original9f5c0c consumes the supplied transformed normal verbatim.
    vec3 normal=vNormal;
    for(int i=0;i<uHeadlightCount;i++)
    {
        vec3 delta=world.xyz-uHeadlightPosition[i];
        float distance=length(delta);
        float reach=400.0*uHeadlightRangeScale[i];
        if(distance<=0.0||distance>=reach)continue;
        vec3 ray=delta/distance;
        float incidence=dot(normal,-ray);
        float angle=dot(ray,uHeadlightDirection[i]);
        if(incidence<=0.0||angle<cos(radians(45.0*uHeadlightConeScale[i])))continue;
        float gain=(1.0/0.02)/distance;
        if(angle>0.0)gain*=pow(angle,15.0);
        if(distance<reach*0.1)gain*=(1.0/(reach*0.1))*distance;
        float rgb=gain*(0.3+0.4*incidence)*uHeadlightPower[i];
        float packedLight=clamp(floor(rgb*255.0),0.0,255.0)/255.0;
        vHeadlight=min(vec3(1.0),vHeadlight+vec3(packedLight));
    }
    vSection = int(aSection + 0.5);
    gl_Position = uViewProj * world;
}";

    private static readonly string FragmentSource = @"#version 430 core
in vec3 vNormal;
in vec3 vColor;
in vec2 vUv;
in vec2 vGroundUv;
in vec3 vWorld;
in vec3 vHeadlight;
in vec2 vReflectionUv;
in vec3 vSurfaceSpecular;
uniform sampler2D uReflectionMap;
uniform int uHasReflectionMap;
uniform int uFinishMode;
uniform float uReflectAmount;
flat in int vSection;
uniform sampler2D uTexture;
uniform sampler2DArray uGroundArray;
uniform sampler2DArray uGroundExtraPalette98;
/* GROUND_EXTENT_BANK_DECLARATIONS_98 */
uniform sampler2DArray uGroundPaletteRemap98;
uniform int uGroundMixedPalette98;
uniform sampler2DArray uGroundWeights;
uniform sampler2DArray uGroundPaintLayers98;
uniform vec4 uGroundPaintLayout98;
uniform int uGroundPaintEnabled98;
uniform vec4 uBaseColor;
uniform vec3 uLightDir;
uniform vec3 uCameraPos;
uniform vec3 uSunColor;
uniform vec3 uAmbientSky;
uniform vec3 uAmbientGround;
uniform vec3 uMaterialAmbientRatio;
uniform vec4 uClassicMaterialAmbient98;
uniform vec3 uMaterialEmissive;
uniform vec3 uFogColor;
uniform float uFogDensity;
uniform float uDrawDistance927;
uniform vec3 uCameraForward;
uniform int uHasTexture;
uniform int uTextureAlphaIsOpacity;
uniform int uUseVertexColor;
uniform int uShaded;
uniform int uAlphaCut;
uniform int uDebugFlat;
uniform int uGroundSplat;
uniform int uGroundWeightLayers;
uniform vec4 uGroundWeightAtlas922;
uniform int uSurveyorGrid94;
uniform int uGroundEdges98;
uniform sampler2DArray uGroundEdgeTiles98;
uniform int uSignalGlow;
uniform int uLampGlow;
uniform int uCoverageEnabled87;
uniform int uCoverageCount87;
uniform sampler2D uCoverageBoards87;
out vec4 FragColor;
/* STOCK_BUMP_FRAGMENT_98 */
" + HighlandTrackPbrShader98.Fragment + SunShadowReceiver98 + @"
vec4 sampleGroundWeight922(int field, vec2 uv)
{
    ivec2 tiles = ivec2(uGroundWeightAtlas922.xy);
    vec2 fieldSize = uGroundWeightAtlas922.zw;
    int perPage = tiles.x * tiles.y;
    int tile = field % perPage;
    vec2 origin = vec2(tile % tiles.x, tile / tiles.x) * fieldSize;
    // Reproduce clamp-to-edge and bilinear sampling of each original slice.
    // Texel-centre clamping prevents any bleed into its adjacent packed field.
    vec2 p = clamp(uv * fieldSize, vec2(0.5), fieldSize - vec2(0.5));
    return texture(uGroundWeights, vec3((origin+p)/vec2(textureSize(uGroundWeights,0).xy), float(field/perPage)));
}
// One RGBA8 texel holds a little-endian texture index, raw alpha and the original packed transform.
ivec4 groundPaintRecord98(int field, ivec2 at)
{
    ivec2 dimensions = ivec2(uGroundPaintLayout98.xy);
    int pageSize = dimensions.x * dimensions.y;
    int tile = field % pageSize;
    ivec2 origin = ivec2(tile % dimensions.x, tile / dimensions.x) * 73;
    return ivec4(texelFetch(uGroundPaintLayers98, ivec3(origin + at, field / pageSize), 0) * 255.0 + 0.5);
}

mat2 groundPaintBasis98(int encoded)
{
    // Original ANG1 0xfcef8: XY direction, reflected U, with 16 authored scale steps.
    float angle = (float(encoded & 15) * 0.0625 * 360.0) * 0.01745329238474369;
    float frequency = (1.0 - float(encoded >> 4) / 24.0) / 10.0;
    float c = cos(angle), s = sin(angle);
    return mat2(-c, -s, -s, c) * frequency;
}

struct GroundPaintUv98
{
    vec2 tile;
    vec2 point;
    vec2 dx;
    vec2 dy;
};

vec3 sampleGroundPalette98(int palette, vec2 uv, vec2 dx, vec2 dy)
{
    if (uGroundMixedPalette98 == 0)
        return textureGrad(uGroundArray, vec3(uv, float(palette)), dx, dy).rgb;
    ivec3 entry = ivec3(texelFetch(uGroundPaletteRemap98, ivec3(palette, 0, 0), 0).rgb * 255.0 + 0.5);
    vec3 coords = vec3(uv, float(entry.r | (entry.g << 8)));
    if (entry.b == 0) return textureGrad(uGroundArray, coords, dx, dy).rgb;
    if (entry.b == 1) return textureGrad(uGroundExtraPalette98, coords, dx, dy).rgb;
/* GROUND_EXTENT_BANK_CASES_98 */
    return vec3(0.0);
}

vec3 groundPaintTexture98(ivec4 row, GroundPaintUv98 coords)
{
    int palette = row.r | (row.g << 8);
    mat2 basis = groundPaintBasis98(row.a);
    // The original uses board-local coordinates and repeats the phase of each board.
    vec2 east = basis * vec2(720.0, 0.0);
    vec2 north = basis * vec2(0.0, 720.0);
    vec2 uv = basis * coords.point + coords.tile.x * (east - trunc(east)) + coords.tile.y * (north - trunc(north));
    return sampleGroundPalette98(palette, uv, basis * coords.dx, basis * coords.dy);
}

vec4 groundPaintWeighted98(ivec4 row, float blend, GroundPaintUv98 coords)
{
    float alpha = float(row.b) * blend / 255.0;
    return alpha > 0.0 ? vec4(groundPaintTexture98(row, coords), 1.0) * alpha : vec4(0.0);
}

vec4 groundPaintBoardVertex98(int board, ivec2 at, GroundPaintUv98 coords)
{
    vec4 value = vec4(0.0);
    for (int layer = 0; layer < 3; ++layer)
        value += groundPaintWeighted98(groundPaintRecord98(board * 4 + layer, at), 1.0, coords);
    return value;
}

vec4 groundPaintVertex98(int board, ivec2 at, GroundPaintUv98 coords)
{
    vec4 value = groundPaintBoardVertex98(board, at, coords);
    ivec2 neighbour = ivec2(at.x == 0 ? -1 : at.x == 72 ? 1 : 0,
                            at.y == 0 ? -1 : at.y == 72 ? 1 : 0);
    if (neighbour == ivec2(0)) return value;
    float copies = 1.0;
    // Both sides of an edge read the same physical source vertices, including a diagonal at a board corner.
    for (int y = 0; y <= abs(neighbour.y); ++y)
    for (int x = 0; x <= abs(neighbour.x); ++x)
    {
        if (x == 0 && y == 0) continue;
        ivec4 key = groundPaintRecord98(board * 4 + 3, ivec2(1 + x * neighbour.x, 1 + y * neighbour.y));
        int peer = key.r | (key.g << 8) | (key.b << 16);
        if (peer == 0) continue;
        ivec2 peerAt = ivec2(x == 0 ? at.x : 72 - at.x, y == 0 ? at.y : 72 - at.y);
        value += groundPaintBoardVertex98(peer - 1, peerAt, coords);
        copies += 1.0;
    }
    return value / copies;
}

vec4 sampleGroundPaint98(int board, vec2 uv, vec2 xy)
{
    vec2 grid = clamp(uv * 73.0 - 0.5, vec2(0.0), vec2(72.0));
    ivec2 lo = ivec2(grid);
    ivec2 hi = min(lo + 1, ivec2(72));
    vec2 f = fract(grid);
    vec2 tile = floor(xy / 720.0);
    GroundPaintUv98 coords = GroundPaintUv98(tile, xy - tile * 720.0, dFdx(xy), dFdy(xy));
    if (lo.x > 0 && lo.y > 0 && hi.x < 72 && hi.y < 72)
    {
        vec4 value = vec4(0.0);
        vec4 blend = vec4((1.0-f.x)*(1.0-f.y), f.x*(1.0-f.y), (1.0-f.x)*f.y, f.x*f.y);
        for (int layer = 0; layer < 3; ++layer)
        {
            int field = board * 4 + layer;
            ivec4 a = groundPaintRecord98(field, lo);
            ivec4 b = groundPaintRecord98(field, ivec2(hi.x, lo.y));
            ivec4 c = groundPaintRecord98(field, ivec2(lo.x, hi.y));
            ivec4 d = groundPaintRecord98(field, hi);
            if (a.rga == b.rga && a.rga == c.rga && a.rga == d.rga)
            {
                float weight = dot(vec4(a.b, b.b, c.b, d.b), blend) / 255.0;
                if (weight > 0.0)
                    value += vec4(groundPaintTexture98(a, coords), 1.0) * weight;
            }
            else
            {
                value += groundPaintWeighted98(a, blend.x, coords);
                value += groundPaintWeighted98(b, blend.y, coords);
                value += groundPaintWeighted98(c, blend.z, coords);
                value += groundPaintWeighted98(d, blend.w, coords);
            }
        }
        return value;
    }
    vec4 a = groundPaintVertex98(board, lo, coords);
    vec4 b = groundPaintVertex98(board, ivec2(hi.x, lo.y), coords);
    vec4 c = groundPaintVertex98(board, ivec2(lo.x, hi.y), coords);
    vec4 d = groundPaintVertex98(board, hi, coords);
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

void main()
{
    if (uCoverageEnabled87 == 1)
    {
        bool covered = false;
        for (int i = 0; i < uCoverageCount87; i++)
        {
            int width = textureSize(uCoverageBoards87, 0).x;
            vec4 b = texelFetch(uCoverageBoards87, ivec2(i % width, i / width), 0);
            if (vWorld.x >= b.x && vWorld.x <= b.z && vWorld.z >= b.y && vWorld.z <= b.w)
            { covered = true; break; }
        }
        if (!covered) discard;
    }
    vec3 base = mix(uBaseColor.rgb, vColor, float(uUseVertexColor));
    vec3 materialTexture = vec3(1.0);
    float alpha = uBaseColor.a;
    float baseTextureAlpha = 1.0;
    float unpainted95 = 1.0;
    bool openEdge = uGroundEdges98 == 1 && vSection >= 100000;
    // The edge has its own material, but the Surveyor grid still uses the
    // original ground weights at the edge of the board.
    if (uGroundSplat == 1 && uDebugFlat == 0 && (!openEdge || uSurveyorGrid94 == 1))
    {
        // Blended splat: each palette texture owns one bilinearly interpolated
        // weight field (4 fields per RGBA8 texel, 8 array layers per section),
        // so every texture's influence fades continuously across cells.
        vec3 ground = vec3(0.0);
        float wsum = 0.0;
        int board = vSection % 100000;
        vec2 paintUv = openEdge ? vColor.rg : vUv;
        int layerBase = board * uGroundWeightLayers;
        vec2 groundDx = dFdx(vGroundUv), groundDy = dFdy(vGroundUv);
        if (uGroundPaintEnabled98 == 1)
        {
            vec4 painted = sampleGroundPaint98(board, paintUv, vec2(vWorld.x, -vWorld.z));
            ground = painted.rgb;
            wsum = painted.a;
        }
        else for (int l = 0; l < uGroundWeightLayers; ++l)
        {
            vec4 w = sampleGroundWeight922(layerBase + l, paintUv);
            if (w.r + w.g + w.b + w.a > 0.0)
            {
                int p = l * 4;
                if (w.r > 0.0)
                {
                    ground += w.r * (uGroundMixedPalette98 == 0
                        ? texture(uGroundArray, vec3(vGroundUv, float(p))).rgb
                        : sampleGroundPalette98(p, vGroundUv, groundDx, groundDy));
                    wsum += w.r;
                }
                if (w.g > 0.0)
                {
                    ground += w.g * (uGroundMixedPalette98 == 0
                        ? texture(uGroundArray, vec3(vGroundUv, float(p + 1))).rgb
                        : sampleGroundPalette98(p + 1, vGroundUv, groundDx, groundDy));
                    wsum += w.g;
                }
                if (w.b > 0.0)
                {
                    ground += w.b * (uGroundMixedPalette98 == 0
                        ? texture(uGroundArray, vec3(vGroundUv, float(p + 2))).rgb
                        : sampleGroundPalette98(p + 2, vGroundUv, groundDx, groundDy));
                    wsum += w.b;
                }
                if (w.a > 0.0)
                {
                    ground += w.a * (uGroundMixedPalette98 == 0
                        ? texture(uGroundArray, vec3(vGroundUv, float(p + 3))).rgb
                        : sampleGroundPalette98(p + 3, vGroundUv, groundDx, groundDy));
                    wsum += w.a;
                }
            }
        }
        unpainted95 = 1.0 - clamp(wsum, 0.0, 1.0);
        ground = wsum > 0.0009765625
            ? ground / wsum
            : (uGroundMixedPalette98 == 0 ? texture(uGroundArray, vec3(vGroundUv, 0.0)).rgb
                : sampleGroundPalette98(0, vGroundUv, groundDx, groundDy));
        // Subtle height/slope shading from the export's vertex colours so cliffs
        // read against the palette blend, without darkening the textures.
        float lum = dot(vColor, vec3(0.299, 0.587, 0.114)) / 0.334;
        vec3 tint = mix(vec3(1.0), vColor / 0.334, 0.35);
        base = ground * clamp(lum, 0.55, 1.35) *
               clamp(tint, vec3(0.75), vec3(1.25));
        alpha = 1.0;
    }
    if (openEdge && uDebugFlat == 0)
    {
        float edgeLayer = vSection >= 200000 ? 1.0 : 0.0;
        base = texture(uGroundEdgeTiles98, vec3(vUv, edgeLayer)).rgb;
        alpha = 1.0;
    }
    if (uHasTexture == 1 && uDebugFlat == 0)
    {
        vec4 tex = texture(uTexture, vUv);
        materialTexture = tex.rgb;
        baseTextureAlpha = tex.a;
        base *= tex.rgb;
        if (uTextureAlphaIsOpacity == 1) alpha *= tex.a;
    }
    if (uDebugFlat == 1)
    {
        base = vec3(0.72, 0.74, 0.68);
        alpha = 1.0;
    }
    if (uAlphaCut == 1 && alpha < 0.5)
        discard;
    vec3 c = base;
    float ndl = max(dot(normalize(vNormal), normalize(uLightDir)), 0.0);
    float sunVisibility = uShaded == 1 && uDebugFlat == 0
        ? sunShadowVisibility98(vWorld, ndl) : 1.0;
    if (uHighlandPbr98 != 0 && uShaded == 1 && uDebugFlat == 0)
        c = highlandPbrFragment98(materialTexture, sunVisibility);
    else if (uBumpMode98 != 0)
        c = stockBumpFragment98(vUv, materialTexture, sunVisibility);
    else if (uShaded == 1)
    {
        vec3 n = normalize(vNormal);
        float hemi = 0.5 + 0.5 * n.y;
        vec3 ambient = mix(uAmbientGround, uAmbientSky, hemi);
        // The catalog base already contains source diffuse. Only the ambient
        // ratio differs; original COLOR_X2 cancels the source half-emissive.
        if (uClassicMaterialAmbient98.a != 0.0)
            c = materialTexture * (ambient * uClassicMaterialAmbient98.rgb) + base * (uSunColor * (ndl * sunVisibility));
        else
            c = base * (ambient * uMaterialAmbientRatio + uSunColor * (ndl * sunVisibility));
        if (uDebugFlat == 0) c += materialTexture * uMaterialEmissive;
        // e555b8 and e52370 add the interpolated term after doubled diffuse,
        // before the environment blend. Gloss uses the diffuse texture's own alpha.
        c += vSurfaceSpecular * sunVisibility;
        if (uHasReflectionMap != 0)
        {
            float amount = uFinishMode == 2 ? baseTextureAlpha : uReflectAmount;
            c = mix(c, texture(uReflectionMap, vReflectionUv).rgb, amount);
        }
    }
    else if (uShaded == 2 && uDebugFlat == 0)
    {
        // Classic light=0 uses ambient lighting with uniform colouring.
        if (uClassicMaterialAmbient98.a != 0.0)
            c = materialTexture * uAmbientSky * uClassicMaterialAmbient98.rgb;
        else
            c = base * uAmbientSky * uMaterialAmbientRatio;
        c += materialTexture * uMaterialEmissive;
    }
    // Signal lens paint stays paint: only the selected source ATCH corona
    // emits. Boosting all saturated lens texels illuminated every aspect.
    // Lamps (report 25): the lamp assets keep the lit bulb (saturated) or the
    // near-white lamp strip as their only bright texels - boost those and the
    // posts/walls stay grey.
    if (uLampGlow == 1)
    {
        float mx = max(max(base.r, base.g), base.b);
        float mn = min(min(base.r, base.g), base.b);
        float sat = smoothstep(0.20, 0.55, mx - mn) *
                    smoothstep(0.25, 0.55, mx);
        float lum = dot(base, vec3(0.299, 0.587, 0.114));
        float strip = smoothstep(0.80, 0.95, lum);
        c += base * (max(sat, strip) * 1.3);
    }
    // Native DLight contribution is packed at vertices. The surrounding sky,
    // material and fog adapters remain separate from this recovered light law.
    if (uShaded == 1 && uDebugFlat == 0)
    {
        c+=base*vHeadlight;
    }
    // build94: the Surveyor's 10 m terrain tiles (original Surveyor/Grid.tga cell border, drawn yellow)
    // while a terrain tool group is open.
    if (uSurveyorGrid94 == 1)
    {
        vec2 g94 = vWorld.xz * 0.1;
        vec2 w94 = max(fwidth(g94), vec2(0.0001));
        vec2 d94 = abs(fract(g94 + 0.5) - 0.5) / w94;
        float line94 = 1.0 - clamp(min(d94.x, d94.y) - 0.6, 0.0, 1.0);
        float fade94 = 1.0 - smoothstep(300.0, 700.0, length(vWorld - uCameraPos));
        // build95: only on unpainted (Grid) ground; any painted texture covers the grid, as in the original.
        c = mix(c, vec3(0.97, 0.88, 0.36), line94 * fade94 * 0.9 * unpainted95);
    }
    // Original MAIN fog uses model-view Z, not radial distance. Smooth
    // per-fragment evaluation preserves desktop quality without lowp bands.
    float fogDepth = dot(vWorld - uCameraPos, uCameraForward);
    float fog = 1.0 - exp(-uFogDensity * uFogDensity * fogDepth * fogDepth);
    c = mix(c, uFogColor, clamp(fog, 0.0, 1.0));
    // fix7: nothing is drawn past the draw distance (whole-route track meshes and the far parts of culled
    // chunks used to show beyond it); the last 15 % fades into the fog/horizon colour, so no hard line.
    if (uDrawDistance927 > 0.0)
    {
        float edgeDistance = length(vWorld - uCameraPos);
        if (edgeDistance > uDrawDistance927) discard;
        c = mix(c, uFogColor, smoothstep(uDrawDistance927 * 0.85, uDrawDistance927, edgeDistance));
    }
    FragColor = vec4(c, alpha);
}";

    // Original vsSkyBox/fsSkyBox, desktop precision. Source dome UVs and
    // per-vertex colour index supply the gradient; no equirectangular stamping.
    private const string SkyVertexSource = """
        #version 430 core
        layout(location=0)in vec3 position;layout(location=1)in vec2 uv;layout(location=2)in float colorIndex;
        uniform mat4 uViewProj;uniform vec4 uSkyColor[3];uniform vec4 uFogColor[3];uniform vec4 uTexOffset;
        out vec2 tex;out vec4 sky;out vec4 fog;
        void main(){gl_Position=uViewProj*vec4(position,1);tex=uv+uTexOffset.xy;
        int index=int(colorIndex);sky=uSkyColor[index];fog=uFogColor[index];}
        """;
    private const string SkyFragmentSource = """
        #version 430 core
        in vec2 tex;in vec4 sky;in vec4 fog;out vec4 color;
        uniform sampler2D uSkyTexture0,uSkyTexture1,uSkyTexture2,uSkyTexture3;
        uniform float uWeather,uNight;uniform int uFogOnly;
        void main(){if(uFogOnly==1){color=fog;return;}
        vec4 c=texture(uSkyTexture0,tex);
        if(uWeather>=1)c=texture(uSkyTexture1,tex);
        else if(uWeather>.01)c=mix(c,texture(uSkyTexture1,tex),uWeather);
        if(uNight>=1)c=texture(uSkyTexture3,tex);
        else if(uNight>.01){c=mix(c,texture(uSkyTexture2,tex),uNight);c=mix(c,texture(uSkyTexture3,tex),uNight);}
        color=c*sky+fog;}
        """;

    private const string LampVertexSource = @"#version 430 core
layout(location = 0) in vec2 aCorner;
uniform mat4 uViewProj;
uniform vec3 uCamRight;
uniform vec3 uCamUp;
uniform vec3 uCenter;
uniform float uSize;
out vec2 vUv;
void main()
{
    vUv = aCorner;
    vec3 p = uCenter + (uCamRight * aCorner.x + uCamUp * aCorner.y) * uSize;
    gl_Position = uViewProj * vec4(p, 1.0);
}";

    private const string LampFragmentSource = @"#version 430 core
in vec2 vUv;
uniform vec3 uColor;
uniform float uAlpha;
uniform sampler2D uCorona;
uniform int uHasCorona;
out vec4 FragColor;
void main()
{
    if (uHasCorona == 1)
    {
        vec4 corona=texture(uCorona,vec2((vUv.x+1.0)*0.5,(1.0-vUv.y)*0.5));
        FragColor=vec4(corona.rgb*uColor,corona.a*uAlpha);
    }
    else
    {
        float a=smoothstep(1.0,0.1,length(vUv));
        FragColor=vec4(uColor*a,a*uAlpha);
    }
}";

    private readonly Shader _shader;
    private readonly Shader _skyShader;
    private readonly Shader _lampShader;
    private readonly Mesh _portalText;
    private readonly int _skyVao;
    private readonly int _lampVao;
    private readonly int _lampVbo;
    private readonly Dictionary<string,Texture> _coronaTextures=new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string,bool>? _coronaAvailability931;
    private Vector3 _sunDir = Vector3.Normalize(new Vector3(0.45f, 0.62f, 0.52f));
    private Vector3 _sunColor = new(0.72f, 0.68f, 0.58f);
    private Vector3 _ambientSky = new(0.40f, 0.44f, 0.50f);
    private Vector3 _ambientGround = new(0.30f, 0.29f, 0.26f);
    private Vector3 _fogColor = new(0.71f, 0.78f, 0.86f);
    private Vector3 _skyZenith = new(0.34f, 0.52f, 0.80f);
    private Vector3 _skyHorizon = new(0.71f, 0.78f, 0.86f);
    private Vector3 _sunTint = new(1.0f, 0.96f, 0.86f);
    private float FogDensity = .00025f;
    private string? _worldEnvironmentMap111;
    private NativeWorldSettings? _worldEnvironmentSettings111;
    /// <summary>Report 72 E01: sampled environment lighting; the noon key is
    /// the v41 daylight baseline.</summary>
    public EnvironmentState Environment { get; private set; } =
        EnvironmentPalette.Sample(12.0);
    /// <summary>True when the last frame drew source-tagged night meshes.</summary>
    public bool NightVisible { get; private set; }
    public int NightBatchesDrawn { get; private set; }
    public int NightInstancesDrawn { get; private set; }
    /// <summary>Night meshes fade in through dusk; below this factor the
    /// source-tagged night-only placements stay hidden (71B behaviour).</summary>
    public const float NightMeshThreshold = 0.2f;
    private readonly Matrix4 _identity = Matrix4.Identity;
    private bool _blendOn;
    private bool _additiveBlend;
    private Vector3 _boundMaterialAmbientRatio = new(float.NaN);
    private Vector3 _boundMaterialEmissive = new(float.NaN);
    private int _starsA,_starsB;
    public bool OriginalStarsLoaded => _starsA!=0 && _starsB!=0 && SkyWeatherAssetsLoaded113;
    // Original stars have no hour-dependent rotation. Keep the public clock seam.
    public void SetStarRotation(double hours) { }
    public void LoadOriginalStars(string assetsDir)
    {
        if(OriginalStarsLoaded)return;
        int Load(string name)
        {
            string path=System.IO.Path.Combine(assetsDir,"ui",name);
            if(!System.IO.File.Exists(path))return 0;
            using var stream=System.IO.File.OpenRead(path);
            var im=StbImageSharp.ImageResult.FromStream(stream,StbImageSharp.ColorComponents.RedGreenBlueAlpha);
            int id=GL.GenTexture();GL.BindTexture(TextureTarget.Texture2D,id);
            GL.TexImage2D(TextureTarget.Texture2D,0,PixelInternalFormat.Rgba8,im.Width,im.Height,0,PixelFormat.Rgba,PixelType.UnsignedByte,im.Data);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMinFilter,(int)TextureMinFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMagFilter,(int)TextureMagFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureWrapS,(int)TextureWrapMode.Repeat);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureWrapT,(int)TextureWrapMode.Repeat);
            return id;
        }
        _starsA=Load("hud_nightsky_stars_a.png");_starsB=Load("hud_nightsky_stars_b.png");
        LoadSkyWeatherAssets113(assetsDir);
        LoadOriginalWaterAnimation93(assetsDir);
    }

    public int DrawCalls { get; private set; }
    /// <summary>Monotonic count of actual draws from original mesh-slot
    /// occurrence lists; inspection of matrices alone is not GPU acceptance.</summary>
    public long SourceInstanceDrawCalls {get;private set;}
    public int TrianglesDrawn { get; private set; }
    public int InstancesDrawn { get; private set; }
    public int PlacementsCulled { get; private set; }
    // Existing counts cover CPU-known draws only; indirect visibility counts
    // remain GPU-resident, not invented as zero or obtained with a readback stall.
    public bool VisibilityCountsExact=>GpuVisibilityBatches==0&&GpuTerrainDraws==0&&GpuPoseDraws==0;
    public int GpuPoseDraws {get;private set;}
    public string GpuPoseStatus {get;private set;}="CPU visual poses.";
    private readonly GpuVisualPoseBatch? _gpuPoses;
    public int GpuTerrainDraws {get;private set;}
    public string GpuTerrainStatus {get;private set;}="CPU terrain draw.";
    private readonly bool _gpuTerrainEnabled=GpuTerrainVisibility.Enabled;
    private GpuTerrainVisibility? _gpuTerrain;
    private Mesh? _gpuTerrainMesh;
    public int GpuVisibilityBatches {get;private set;}
    public int GpuVisibilityCandidates {get;private set;}
    public string GpuVisibilityStatus {get;private set;}="CPU visibility (GPU path not enabled).";
    private readonly GpuInstanceVisibility? _gpuVisibility;
    /// <summary>CAB-CATALOGUE: the imported cockpit's own draw counters for the
    /// last frame (zero when the eye is not inside the interior).</summary>
    public int CabDrawCalls { get; private set; }
    public int CabTrianglesDrawn { get; private set; }
    public int CabVerticesDrawn { get; private set; }
    /// <summary>CAB-CATALOGUE: the interior kuid the cockpit was bound to, the
    /// vehicle whose own config declared it, and why none was drawn.</summary>
    public string CabBoundKuid { get; private set; } = "";
    public string CabBoundVehicle { get; private set; } = "";
    public string CabNoInteriorReason { get; private set; } = "";
    public int CabHostConsistIndex { get; private set; } = -1;
    public int CabHostVehicleIndex { get; private set; } = -1;
    /// <summary>Measured basis agreement with the travel tangent (the 90 deg error
    /// guard published as numbers).</summary>
    public float CabBasisForwardDotTravel { get; private set; }
    public float CabBasisRightDotTravel { get; private set; }

    /// <summary>Debug: skip terrain, scenery and consists (structures only).</summary>
    public bool StructuresOnly { get; set; }

    public Renderer()
    {
        int groundPaletteBanks = GroundPaletteBankBindings98.Capacity();
        string fragment = GroundPaletteBankBindings98.ExpandFragment(FragmentSource, groundPaletteBanks);
        _shader = new Shader(StockBumpShader98.Vertex(VertexSource), StockBumpShader98.Fragment(fragment));
        _skyShader = new Shader(SkyVertexSource, SkyFragmentSource);
        _skyVao = GL.GenVertexArray();
        _lampShader = new Shader(LampVertexSource, LampFragmentSource);
        _portalText = WorldLabel.CreatePortalText();
        _lampVao = GL.GenVertexArray();
        _lampVbo = GL.GenBuffer();
        GL.BindVertexArray(_lampVao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _lampVbo);
        float[] quad =
        {
            -1f, -1f, 1f, -1f, 1f, 1f,
            -1f, -1f, 1f, 1f, -1f, 1f,
        };
        GL.BufferData(BufferTarget.ArrayBuffer, quad.Length * sizeof(float),
            quad, BufferUsageHint.StaticDraw);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false,
            2 * sizeof(float), 0);
        GL.BindVertexArray(0);
        GL.Enable(EnableCap.DepthTest);
        GL.Enable(EnableCap.CullFace);
        GL.CullFace(TriangleFace.Back);
        GL.FrontFace(FrontFaceDirection.Ccw);
        GL.Enable(EnableCap.Multisample);
        GL.Enable(EnableCap.LineSmooth);
        _shader.Use();
        _shader.SetInt("uTexture", 0);
        for (int bank = 0; bank < groundPaletteBanks; bank++)
            _shader.SetInt(GroundPaletteBankBindings98.Sampler(bank),
                (int)GroundPaletteBankBindings98.Unit(bank) - (int)TextureUnit.Texture0);
        _shader.SetInt("uGroundPaletteRemap98", 12);
        _shader.SetInt("uGroundWeights", 2);
        _shader.SetInt("uGroundPaintLayers98", 8);
        _shader.SetInt("uGroundEdgeTiles98", 9);
        _shader.SetInt("uCoverageBoards87", 3);
        _shader.SetInt("uReflectionMap", 4);
        StockBumpShader98.BindSamplers(_shader);
        if(GpuVisualPoseBatch.Enabled){_gpuPoses=GpuVisualPoseBatch.TryCreate(out string status);GpuPoseStatus=status;}
        if(EnvironmentVariableGpuVisibility())
        {
            _gpuVisibility=GpuInstanceVisibility.TryCreate(out string status);
            GpuVisibilityStatus=status;
        }
    }

    private static bool EnvironmentVariableGpuVisibility()
        =>GpuAccelerationPolicy.Enabled("TRAINZLAB_GPU_VISIBILITY");

    /// <summary>Applies one sampled environment state to the sun, ambient,
    /// sky and fog values used by the scenery, sky and water shaders.</summary>
    internal PreparedRouteWorldEnvironment98? PreparedWorldEnvironment98 { get; private set; }

    public void ConfigureWorldEnvironment111(string mapId, NativeWorldSettings? settings)
        => ConfigureWorldEnvironment111(mapId, settings, _worldEnvironmentMap111 == mapId ? PreparedWorldEnvironment98 : null);

    internal void ConfigureWorldEnvironment111(SceneAssets assets, NativeWorldSettings? settings)
        => ConfigureWorldEnvironment111(assets.MapId, settings, PreparedRouteWorldEnvironment98.Read(assets));

    private void ConfigureWorldEnvironment111(string mapId, NativeWorldSettings? settings, PreparedRouteWorldEnvironment98? prepared)
    {
        _worldEnvironmentMap111 = mapId;
        _worldEnvironmentSettings111 = settings;
        PreparedWorldEnvironment98 = prepared;
        ApplyEnvironment(Environment);
    }

    public void ApplyEnvironment(in EnvironmentState sampled)
    {
        var environment = _worldEnvironmentMap111 is null ? sampled :
            NativeWorldEnvironment111.Apply(_worldEnvironmentMap111, sampled, _worldEnvironmentSettings111, PreparedWorldEnvironment98);
        Environment = environment;
        FogDensity = EditorFog97(environment.FogDensity * Visibility136.FogDensityMultiplier); // build97: capped in the Surveyor
        _sunDir = environment.SunDirection;
        _sunColor = environment.SunColor;
        _ambientSky = environment.AmbientSky;
        _ambientGround = environment.AmbientGround;
        _fogColor = environment.FogColor;
        _skyZenith = environment.SkyZenith;
        _skyHorizon = environment.SkyHorizon;
        _sunTint = environment.SunTint;
    }

    // fix8: when the world step runs on its worker during this draw, the two presentation polls that read live
    // world state (junction point bytes, industry particle clock) run on the main thread before the step starts.
    private bool _junctionPolled929, _industryTicked929;
    public void PrepareWorldDraw929(Scene scene)
    {
        scene.UpdateJunctionVisual89();
        if (scene.ViewerSim is { } sim) scene.TickIndustryPfx922(sim.FrameTime.Seconds, sim.WorldSettings.TimeFraction);
        _junctionPolled929 = _industryTicked929 = true;
    }

    private uint _traceWorldDraw97f11;
    private static readonly bool TraceWorldDraw97f11 =
        System.Environment.GetEnvironmentVariable("TRAINZLAB_TRACE_INITIAL_DRAW97F11") == "1";

    public void Draw(Scene scene, Camera camera, float aspect, bool wireframe,
        bool debugFlat, IReadOnlyList<SignalLampDraw>? lamps = null)
    {
        scene.UpdateVehicleNumbers98();
        bool trace = TraceWorldDraw97f11 && scene.Assets.MapId == NativeRouteContent111.Rosworth &&
            ++_traceWorldDraw97f11 <= 4;
        long lastTiming = trace ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        long lastAllocation = trace ? GC.GetAllocatedBytesForCurrentThread() : 0;
        void RecordDrawPhase(string name)
        {
            if (!trace) return;
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            Console.WriteLine($"initial-world-draw {_traceWorldDraw97f11} {name}: " +
                $"{System.Diagnostics.Stopwatch.GetElapsedTime(lastTiming, now).TotalMilliseconds:F1} ms, {bytes - lastAllocation} bytes");
            lastTiming = now;
            lastAllocation = bytes;
        }
        if (!_junctionPolled929) scene.UpdateJunctionVisual89();
        _junctionPolled929 = false;
        var settings = _surveyorEnvironmentOwner97f11 ?? scene.ViewerSim?.WorldSettings;
        if (_worldEnvironmentMap111 != scene.Assets.MapId ||
            (settings is not null && _worldEnvironmentSettings111 != settings))
            ConfigureWorldEnvironment111(scene.Assets, settings);
        else ApplyEnvironment(Environment); // current retained weather; no clock advance
        BindWeatherScene113(scene);
        DrawCalls = 0;
        TrianglesDrawn = 0;
        InstancesDrawn = 0;
        PlacementsCulled = 0;
        _sceneryUploadTicks97f11 = 0;
        ResetSceneryTransferTrace98();
        PendingVisibleScenery97f11 = 0;
        SceneryUploads97f11 = 0;
        UpdateSceneryPreparation97f11();
        _initialScenery97f11 = IsInitialSceneryView97f11(camera);
        GpuVisibilityBatches=GpuVisibilityCandidates=0;
        GpuTerrainDraws=0;
        GpuPoseDraws=0;
        NightBatchesDrawn = 0;
        NightInstancesDrawn = 0;
        NightVisible = false;

        GL.ClearColor(_fogColor.X, _fogColor.Y, _fogColor.Z, 1f);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        Matrix4 viewProj = camera.ViewMatrix * camera.ProjectionMatrix(aspect);
        TerrainChunksCulled136=0;
        var frustum = Frustum.FromViewProj(viewProj);
        scene.SetGpuPoseConsumer(_gpuPoses is not null);
        if(_gpuPoses is not null)
        {
            _gpuPoses.BeginFrame(scene);
            if(!StructuresOnly)scene.AppendGpuVisualPoses(_gpuPoses);
            _gpuPoses.Dispatch(frustum);
        }

        RecordDrawPhase("environment");
        UpdateWaterSky98(scene, camera, frustum);
        DrawSky(camera, aspect);

        _shader.Use();
        _shader.SetMatrix("uViewProj", viewProj);
        _shader.SetVector3("uLightDir", _sunDir);
        _shader.SetVector3("uCameraPos", camera.Position);
        _shader.SetVector3("uCameraForward", camera.Forward);
        _shader.SetVector3("uSunColor", _sunColor);
        _shader.SetVector3("uSunSpecular", Environment.SunSpecular);
        _shader.SetVector3("uAmbientSky", _ambientSky);
        _shader.SetVector3("uAmbientGround", _ambientGround);
        _shader.SetVector3("uFogColor", _fogColor);
        _shader.SetFloat("uFogDensity", FogDensity);
        _shader.SetInt("uDebugFlat", debugFlat ? 1 : 0);
        _shader.SetFloat("uGroundTile", Scene.GroundTileMetres);
        // fix6: draw distance is real culling now (BeginCells927), not the per-pixel board mask.
        _shader.SetInt("uCoverageEnabled87", 0);
        BeginCells927(scene, camera, frustum);
        EarlyFleetSceneryUploads98 = 0;
        if (_initialScenery97f11 && _fleetViewStartFrame98.HasValue &&
            !StructuresOnly && scene.SurveyorScenery is null)
            PrepareReadyFleetScenery98(scene, debugFlat);
        _shader.SetFloat("uDrawDistance927", _drawDistance927);
        BindHeadlights(lamps);
        if (!StructuresOnly)
        {
            // Both passes select the same visible vehicle LOD for this frame.
            scene.ApplyVehicleLod97f9(camera.Position, camera.Forward, _focalPixels927, MathF.Max(_viewport927[2], _viewport927[3]));
        }
#if TRAINZLAB_SURVEYOR_90S1
        PrepareClassicSceneryDetail98(scene, camera.Position);
#endif
        PrepareSunShadows98(scene, camera, wireframe, debugFlat);
        BindSunShadowReceivers98(_shader);

        if (wireframe)
            GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Line);

        RecordDrawPhase("shader and cells");
        // Terrain: ground palette blend (per-texture weight fields) + vertex shading.
        _shader.SetMatrix("uModel", _identity);
        _shader.SetInt("uInstanced", 0);
        _shader.SetInt("uUseVertexColor", 1);
        _shader.SetInt("uShaded", 1);
        _shader.SetInt("uHasTexture", 0);
        _shader.SetInt("uAlphaCut", 0);
        _shader.SetVector4("uBaseColor", Vector4.One);
        bool splat = scene.GroundArray is not null && scene.GroundWeights is not null;
        _shader.SetInt("uGroundSplat", splat ? 1 : 0);
        _shader.SetInt("uGroundMixedPalette98", splat && scene.GroundArray?.ExtraGroundPalette98 is not null ? 1 : 0);
        bool groundEdges = !StructuresOnly && scene.Boards97f1 is not null;
        _shader.SetInt("uGroundEdges98", groundEdges ? 1 : 0);
        if (groundEdges) BindOpenBaseboardEdges98(scene.Assets.AssetsDir);
        _shader.SetInt("uSurveyorGrid94", SurveyorGrid94 ? 1 : 0);
        _shader.SetInt("uGroundWeightLayers", scene.GroundWeightLayers);
        var paintLayers = scene.GroundWeights?.PaintLayers98;
        _shader.SetInt("uGroundPaintEnabled98", paintLayers is null ? 0 : 1);
        if (paintLayers is not null)
        {
            _shader.SetVector4("uGroundPaintLayout98", new Vector4(paintLayers.Layout.Columns, paintLayers.Layout.Rows, 0f, 0f));
            paintLayers.Texture.Bind(TextureUnit.Texture8);
        }
        if (scene.GroundWeightAtlasLayout922 is {} weightAtlas)
            _shader.SetVector4("uGroundWeightAtlas922", new Vector4(
                weightAtlas.Columns,weightAtlas.Rows,GroundWeightAtlas922.FieldSize,GroundWeightAtlas922.FieldSize));
        _shader.SetInt("uSignalGlow", 0);
        _shader.SetInt("uLampGlow", 0);
        BindMaterialLighting96(Vector3.One, Vector3.Zero);
        BindMaterialFinish97f12(null, null);
        BindStockBump98(null);
        if (splat)
        {
            scene.GroundArray!.Bind(GroundPaletteBankBindings98.Unit(0));
            scene.GroundWeights!.Bind(TextureUnit.Texture2);
            if (scene.GroundArray.AdditionalGroundPalettes98 is { } banks)
                for (int i = 0; i < banks.Count; i++)
                    banks[i].Bind(GroundPaletteBankBindings98.Unit(i + 1));
            scene.GroundArray.GroundPaletteRemap98?.Bind(TextureUnit.Texture12);
        }
        if (!StructuresOnly)
        {
            // Shared board-prism fragment coverage replaces terrain-only range
            // rejection. One complete draw keeps tunnel cuts/authored geometry,
            // while the SAME mask clips trees, scenery and long rail segments.
            // No ground-only frustum rejection: tall visible objects need ground.
            DrawTerrain927(scene, frustum);
        }

        RecordDrawPhase("terrain");
        // report 20: the real spline assets (track, roads, fences, wires,
        // trees) and the bridges2 asset modules, instanced. These draw in the
        // --structs pass too (they ARE the structures now).
        _shader.SetInt("uGroundSplat", 0);
        _shader.SetInt("uGroundEdges98", 0);
        _shader.SetInt("uSurveyorGrid94", 0);
        _batchLimit94 = _trackLimit94;
        DrawBatches(scene.SplineBatches, frustum, debugFlat, blended: false);
        DrawBatches(scene.SplineBatches, frustum, debugFlat, blended: true);
        DrawExternalRouteLod98(scene, camera, frustum, debugFlat, settings);

        // Legacy bridges.bin fallback decks (spans bridges2 does not cover).
        if (scene.BridgeStoneMesh is not null && scene.BridgeStoneMaterial is not null)
            DrawTrackMesh(scene.BridgeStoneMesh, scene.BridgeStoneMaterial, debugFlat);
        if (scene.BridgeSteelMesh is not null && scene.BridgeSteelMaterial is not null)
            DrawTrackMesh(scene.BridgeSteelMesh, scene.BridgeSteelMaterial, debugFlat);

        // report 29: bridges2 modules skinned along their span curve (merged
        // per material) - the smooth curved viaducts.
        // fix6: distance/view culled, resident by distance, prepared on workers (Renderer.Cells927).
        RecordDrawPhase("splines");
        DrawStructures927(scene, frustum, debugFlat);

        // Portal frame at the decoded "Portal 1" placement.
        if (scene.PortalMesh is not null && scene.PortalMaterial is not null)
            DrawTrackMesh(scene.PortalMesh, scene.PortalMaterial, debugFlat);

        RecordDrawPhase("structures");
        // Scenery: opaque batches, then alpha-blended ones.
        if (!StructuresOnly)
        {
            DrawScenery(scene, frustum, debugFlat, blended: false);
            DrawScenery(scene, frustum, debugFlat, blended: true);
            DrawClassicCarz98(scene, camera, frustum, debugFlat);
            // Report 72 E01: source-tagged night meshes (night windows,
            // night lights) only exist on their night schedule. They were
            // retained by 71B but hidden in daylight; here they draw once the
            // sampled night factor crosses the dusk threshold.
            if (Environment.NightFactor > NightMeshThreshold &&
                scene.NightSceneryBatches.Count > 0)
            {
                int before = DrawCalls;
                int beforeInstances = InstancesDrawn;
                // Some authored day/night replacements share the same
                // geometry. Their night pass owns equal-depth fragments and
                // still respects anything physically in front of the surface.
                var dayDepth=(DepthFunction)GL.GetInteger(GetPName.DepthFunc);
                GL.DepthFunc(DepthFunction.Lequal);
                try
                {
                    DrawBatches(scene.NightSceneryBatches, frustum, debugFlat,
                        blended: false, allowGpu: false,surveyor:scene.SurveyorScenery);
                    DrawBatches(scene.NightSceneryBatches, frustum, debugFlat,
                        blended: true, allowGpu: false,surveyor:scene.SurveyorScenery);
                }
                finally { GL.DepthFunc(dayDepth); }
                NightVisible = DrawCalls > before;
                NightBatchesDrawn = DrawCalls - before;
                NightInstancesDrawn = InstancesDrawn - beforeInstances;
            }
        }

        RecordDrawPhase("scenery");
        // Coverage is world-draw-only. Never cull vehicles or cab interiors,
        // nor change their simulation/native managers or source queues.
        _shader.SetInt("uCoverageEnabled87", 0);

        // Consists: all 3 rakes, body and bogey parts at their world transforms.
        _shader.SetInt("uInstanced", 0);
        _shader.SetInt("uUseVertexColor", 0);
        _shader.SetInt("uShaded", 1);
        // CAB-CATALOGUE: resolve the cockpit for the vehicle the eye sits in
        // (its own kuid decides the interior) before the consists, so the host
        // body's own window glass is skipped while the eye is inside the cab.
        CabBoundKuid = "";
        CabBoundVehicle = "";
        CabNoInteriorReason = "";
        CabBasisForwardDotTravel = 0f;
        CabBasisRightDotTravel = 0f;
        CabHostConsistIndex = -1;
        CabHostVehicleIndex = -1;
        CabInterior? cab = null;
        if (!StructuresOnly && scene.Cabs is not null)
        {
            // The cockpit basis is the travel tangent at the eye, never the host
            // body's local axes (which are 90 deg off for the BR HST and SD40-2).
            cab = scene.PlaceCab(camera.Position, camera.Forward, out CabHost host);
            CabHostConsistIndex = host.ConsistIndex;
            CabHostVehicleIndex = host.VehicleIndex;
            CabBoundVehicle = host.VehicleName;
            if (cab is not null)
            {
                CabBoundKuid = cab.AssetKuid;
                CabBasisForwardDotTravel = cab.BasisForwardDotTravel;
                CabBasisRightDotTravel = cab.BasisRightDotTravel;
            }
            else
            {
                CabNoInteriorReason = scene.CabRefusalReason;
            }
        }
        bool cabPlaced = cab is { Visible: true };
        if (!StructuresOnly)
        {
            DrawVehicleAnimationConsists(scene, frustum, debugFlat, camera, viewProj, cabPlaced ? cab : null);
        }

        RecordDrawPhase("vehicles");
        // Weather is behind the cockpit/glass pass; the interior can occlude
        // particles and its authored window opacity still tints the world.
        if (!StructuresOnly) { DrawPrecipitation113(camera, viewProj); _shader.Use(); }

        // CAB-CATALOGUE: the imported original cockpit. Drawn only while the eye
        // point is inside a host vehicle, so chase/lineside/free cameras never see
        // interior geometry; the eye itself is the asset's recovered camera entry.
        CabDrawCalls = 0;
        CabTrianglesDrawn = 0;
        CabVerticesDrawn = 0;
        if (cabPlaced && cab is not null)
        {
            DrawCab(cab, debugFlat,camera.Position);
            CabDrawCalls = cab.DrawCalls;
            CabTrianglesDrawn = cab.TrianglesDrawn;
            CabVerticesDrawn = cab.VerticesDrawn;
        }

        RecordDrawPhase("weather and cab");
        if (!StructuresOnly) DrawWater(scene, camera, viewProj);
        RecordDrawPhase("water");
        if (!StructuresOnly)
        {
#if TRAINZLAB_SURVEYOR_90S1
            DrawAllParticleInputs27(camera,viewProj);
#else
            DrawEngineSmoke(camera, viewProj);
            DrawIndustrySmoke922(scene,camera,viewProj);
#endif
        }
        if (!StructuresOnly) DrawNativeSparks(camera, viewProj);

        // report 33: VM-decided signal lamps (asset-config colour per state).
        if (lamps is { Count: > 0 })
            DrawSignalLamps(lamps, viewProj, camera);

#if TRAINZLAB_SURVEYOR_90S1
        if (!StructuresOnly)
        {
            DrawWorldSignalNames98(scene, viewProj, frustum);
            DrawMissingScenery98(scene, camera, viewProj, frustum);
        }
#endif
        DrawPortalLabels(scene, camera, viewProj);
        AdmitResidualSunShadowCaster98(scene);

        if (wireframe)
            GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
        SetBlend(false);
        GL.Enable(EnableCap.CullFace);
        GL.DepthMask(true);
        // fix7: other users of the shared world shader (showroom, railyard) never inherit the edge cut.
        _shader.Use();
        _shader.SetFloat("uDrawDistance927", 0f);
        BindMaterialFinish97f12(null, null);
        BindStockBump98(null);
    }

    /// <summary>Additive camera-facing glow quads at the signal heads; drawn
    /// only when the VM is live and has decided an aspect (zero cost/visuals
    /// otherwise, matching v13).</summary>
    private void DrawSignalLamps(IReadOnlyList<SignalLampDraw> lamps,
        Matrix4 viewProj, Camera camera)
    {
        _lampShader.Use();
        _lampShader.SetMatrix("uViewProj", viewProj);
        _lampShader.SetVector3("uCamRight", camera.Right);
        _lampShader.SetVector3("uCamUp",
            Vector3.Normalize(Vector3.Cross(camera.Right, camera.Forward)));
        _lampShader.SetInt("uCorona",0);
        SetBlend(true, additive: true);
        // Coronas test opaque world depth but do not write their billboard
        // plane into it; adjacent bulbs cannot occlude one another.
        GL.DepthMask(false);
        GL.Disable(EnableCap.CullFace);
        GL.BindVertexArray(_lampVao);
        // Packaged content is immutable for this renderer's lifetime. Missing
        // paths are cached too; a new renderer/world performs fresh admission.
        // fix6: no lamp glows floating beyond the draw distance (their signals and track are not drawn there).
        float lampLimit927=_drawDistance927>0?_drawDistance927*_drawDistance927:float.PositiveInfinity;
        foreach (SignalLampDraw lamp in lamps)
        {
            if((lamp.Center-camera.Position).LengthSquared>lampLimit927){LampsCulled927++;continue;}
            float alpha=lamp.Intensity,size=lamp.Size;Vector3 center=lamp.Center;
            if(lamp.Corona is {} corona)
            {
                Vector3 delta=center-camera.Position;
                float depth=Vector3.Dot(camera.Forward,delta);
                // The native near-plane return precedes its alpha-state update.
                if(depth<=0)continue;
                float distanceSquared=delta.LengthSquared;
                float facing=lamp.Facing is {} direction?Vector3.Dot(direction,-camera.Forward):1;
                bool visible=(!corona.Directional||facing>=0)&&
                    distanceSquared<=corona.MaximumDistance*corona.MaximumDistance&&
                    distanceSquared>=corona.MinimumDistance*corona.MinimumDistance;
                corona.Alpha=NativeLighting.AdvanceAlpha(corona.Alpha,alpha,visible);
                if(corona.Alpha<=0)continue;
                alpha=NativeLighting.RenderAlpha(corona.Alpha,distanceSquared,corona.MinimumDistance,
                    corona.MaximumDistance,facing,corona.Directional,corona.DistanceFade);
                size=NativeLighting.Radius(size,depth,corona.DistanceScale,corona.Growth);
                float bias=NativeLighting.DepthBiasScale(depth);
                center=camera.Position+delta*bias;size*=bias;
            }
            else if(lamp.Facing is Vector3 face&&Vector3.Dot(face,camera.Position-center)<=0)continue;
            _lampShader.SetVector3("uCenter", center);
            _lampShader.SetVector3("uColor", lamp.Color);
            _lampShader.SetFloat("uSize", size);
            _lampShader.SetFloat("uAlpha",alpha);
            bool textured=CoronaTextureAvailableForPass(lamp.TexturePath,ref _coronaAvailability931);
            _lampShader.SetInt("uHasCorona",textured?1:0);
            if(textured)
            {
                string path=lamp.TexturePath!;
                if(!_coronaTextures.TryGetValue(path,out Texture? texture))
                {
                    var pixels=ImageResult.FromMemory(File.ReadAllBytes(path),ColorComponents.RedGreenBlueAlpha);
                    texture=new Texture(new TextureImage{Path=path,Width=pixels.Width,Height=pixels.Height,Rgba=pixels.Data,HasAlpha=true});
                    _coronaTextures[path]=texture;
                }
                texture.Bind(TextureUnit.Texture0);
            }
            GL.DrawArrays(PrimitiveType.Triangles, 0, 6);
            Count(6, 1);
        }
        GL.BindVertexArray(0);
        GL.DepthMask(true);
        GL.Enable(EnableCap.CullFace);
        SetBlend(false);
    }

    private static bool CoronaTextureAvailableForPass(string? path,
        ref Dictionary<string,bool>? availability,Func<string,bool>? exists=null)
    {
        if(path is null)return false;
        availability??=new(StringComparer.Ordinal);
        if(availability.TryGetValue(path,out bool present))return present;
        present=exists?.Invoke(path)??File.Exists(path);
        availability.Add(path,present);
        return present;
    }

    private void DrawPortalLabels(Scene scene, Camera camera, Matrix4 viewProj)
    {
        _shader.Use();
        _shader.SetMatrix("uViewProj", viewProj);
        _shader.SetInt("uInstanced", 0);
        _shader.SetInt("uUseVertexColor", 0);
        _shader.SetInt("uShaded", 0);
        _shader.SetInt("uHasTexture", 0);
        _shader.SetInt("uAlphaCut", 0);
        _shader.SetInt("uSignalGlow", 0);
        _shader.SetInt("uLampGlow", 0);
        _shader.SetInt("uDebugFlat", 0);
        _shader.SetVector4("uBaseColor", new Vector4(0.95f, 0.02f, 0.01f, 1f));
        Vector3 up = Vector3.Normalize(Vector3.Cross(camera.Right, camera.Forward));
        GL.Disable(EnableCap.CullFace);
        foreach (var portal in scene.Assets.Portals)
        {
            Vector3 p = portal.Position + new Vector3(0, 9.5f, 0);
            Matrix4 model = new(new Vector4(camera.Right, 0), new Vector4(up, 0),
                new Vector4(-camera.Forward, 0), new Vector4(p, 1));
            _shader.SetMatrix("uModel", model);
            _portalText.Draw();
            Count(_portalText.IndexCount, 1);
        }
        GL.Enable(EnableCap.CullFace);
    }

    /// <summary>Fullscreen-triangle procedural sky: horizon-to-zenith gradient
    /// with a soft sun glow, drawn depth-less behind everything.</summary>
    private void DrawSky(Camera camera, float aspect)
        => DrawOriginalSkyWeather113(camera, aspect);

    private void DrawTrackMesh(Mesh mesh, SceneMaterial material, bool debugFlat,
        bool forceOpaque = true)
    {
        _shader.SetInt("uInstanced", 0);
        _shader.SetInt("uUseVertexColor", 0);
        _shader.SetInt("uShaded", 1);
        _shader.SetMatrix("uModel", _identity);
        ApplyMaterial(material, debugFlat, forceOpaque);
        mesh.Draw();
        Count(mesh.IndexCount, 1);
    }

    private void DrawScenery(Scene scene, Frustum frustum, bool debugFlat, bool blended)
    { _batchLimit94 = _sceneryLimit94; DrawBatches(scene.SceneryBatches, frustum, debugFlat, blended,surveyor:scene.SurveyorScenery); }

    private bool DrawGpuTerrain(Mesh mesh,Frustum frustum)
    {
        if(!_gpuTerrainEnabled)return false;
        if(!ReferenceEquals(mesh,_gpuTerrainMesh))
        {
            _gpuTerrain?.Dispose();_gpuTerrain=null;_gpuTerrainMesh=mesh;
            _gpuTerrain=GpuTerrainVisibility.TryCreate(mesh,out string status);GpuTerrainStatus=status;
        }
        if(mesh.TerrainChunks is null){_gpuTerrain?.Dispose();_gpuTerrain=null;return false;}
        if(_gpuTerrain is null)return false;
        _gpuTerrain.Prepare(frustum);_shader.Use();
        mesh.DrawIndirectIndices(_gpuTerrain.OutputIndices,_gpuTerrain.Command);
        DrawCalls++;GpuTerrainDraws++;return true;
    }

    // fix6: the compute visibility path re-uploaded every big batch each frame and dispatched three kernels with
    // barriers per batch (heavy on phones). Static batches use DrawStaticBatch927; the rest use the CPU loop.
    private static readonly bool GpuInstancePath927 = false;
    private void DrawBatches(List<SceneryBatch> batches, Frustum frustum,
        bool debugFlat, bool blended, bool allowGpu=true,
        TrainzLab.Engine.Surveyor.SceneIntegration.SurveyorSceneryScene? surveyor=null)
    {
        _shader.SetInt("uInstanced", 1);
        // Catalog meshes carry pos/nrm/uv only - no colour attribute. Terrain
        // leaves uUseVertexColor=1, so reset it or every spline/scenery batch
        // reads the default (0,0,0) colour and renders pure black.
        _shader.SetInt("uUseVertexColor", 0);
        MaterialSubmission89 materialSubmission=default;
        foreach (SceneryBatch batch in batches)
        {
            if (batch.Material.Blend != blended)
                continue;
            // build94: track marks / direction markers / triggers are Surveyor-only helpers.
            if (!Scene.EditorMarkersVisible94 && Scene.IsEditorMarker94(batch))
                continue;
            // fix6: static batches keep their uploaded instance list until their visible cells change.
            bool editorOverrides = false;
#if TRAINZLAB_SURVEYOR_90S1
            editorOverrides = batch.ClassicDetailSlots98 is not null || batch.SurveyorTracksideTransformed98 ||
                Scene.EditorMarkersVisible94 &&
                (batch.SurveyorReplacedSlots21 is not null || batch.SurveyorOriginalHiddenSlots26 is not null);
            if (editorOverrides && _batchCells927.TryGetValue(batch,out var staticBatch)) staticBatch.Signature = ulong.MaxValue;
#endif
            if(!editorOverrides&&surveyor is null&&DrawStaticBatch927(batch,debugFlat,ref materialSubmission))
                continue;
            if(!editorOverrides&&allowGpu&&GpuInstancePath927&&(batch.HiddenSlots89 is not {} driverHidden921||!Array.Exists(driverHidden921,static hidden=>hidden))&&
                (surveyor is null||!surveyor.HasHidden(batch))
#if TRAINZLAB_SURVEYOR_90S1
                &&batch.SurveyorReplacedSlots21 is null&&batch.SurveyorOriginalHiddenSlots26 is null
#endif
                &&_gpuVisibility is not null&&batch.Count>=GpuInstanceVisibility.MinimumBatch&&
                _gpuVisibility.Prepare(batch.Models,batch.WorldMin,batch.WorldMax,batch.Mesh.InstanceBuffer,batch.Mesh.IndexCount,frustum))
            {
                _shader.Use(); // Compute changed the current program, not raster uniforms.
                // GPU and CPU submissions share ONE material-state history.
                // A separate uncached submission here left the cache describing
                // A after GPU B, so the following CPU A incorrectly kept B's
                // colour/alpha/glow flags. Do not disable the compute path.
                ApplyMaterialScoped89(batch.Material,debugFlat,forceOpaque:false,ref materialSubmission);
                batch.Mesh.DrawIndirect(_gpuVisibility.CommandBuffer);
                DrawCalls++;GpuVisibilityBatches++;GpuVisibilityCandidates+=batch.Count;
                continue;
            }
            int visible = 0;
            for (int i = 0; i < batch.Count; i++)
            {
                if (batch.HiddenSlots89 is { } hidden&&hidden[i])continue;
#if TRAINZLAB_SURVEYOR_90S1
                if (batch.ClassicDetailSlots98?[i] is { IsVisible: false }) continue;
                if(batch.SurveyorReplacedSlots21 is{}replaced21&&replaced21[i])continue;
                if(batch.SurveyorOriginalHiddenSlots26 is{}originalHidden26&&originalHidden26[i])continue;
#endif
                if(surveyor is not null&&!surveyor.IsVisible(batch,i))continue;
                var (model,min,max) = (batch.Models[i],batch.WorldMin[i],batch.WorldMax[i]);
#if TRAINZLAB_SURVEYOR_90S1
                if (batch.SurveyorTracksideTransformed98)
                    (model,min,max) = Surveyor.EditorIntegration.SurveyorTracksideDraw98.Resolve(batch,i);
#endif
                if (!BeyondDrawDistance927(min,max) && !BeyondBatchLimit94(min,max) && frustum.IntersectsAabb(min,max))
                    batch.Mesh.Scratch[visible++] = model;
                else
                    PlacementsCulled++;
            }
            if (visible == 0 || !AdmitVisibleScenery97f11(batch))
                continue;
            ApplyMaterialScoped89(batch.Material,debugFlat,forceOpaque:false,ref materialSubmission);
            batch.Mesh.Upload(visible);
            batch.Mesh.Draw(visible);
            Count(batch.Mesh.IndexCount, visible);
        }
        SetBlend(false);
    }

    private void DrawConsists(Scene scene, Frustum frustum, bool debugFlat, bool blended,
        CabInterior? hostCab = null)
    {
        for (int ci = 0; ci < scene.Consists.Count; ci++)
        {
            ConsistInstance consist = scene.Consists[ci];
            if (consist.Hidden) continue;
            bool hostConsist = hostCab is { Visible: true } &&
                hostCab.HostConsistIndex == ci;
            int partIndex=-1;
            foreach (ConsistDraw draw in consist.Parts)
            {
                partIndex++;
#if TRAINZLAB_SURVEYOR_90S1
                if(!scene.IsSurveyorVehicleVisible90(ci,consist.VehicleIndexForPart(partIndex)))continue;
#endif
                if(draw.Hidden)continue;
                // Port view policy replaces only the actual host's source body
                // group; other cars, bogies and named attachments remain.
                if (hostConsist && CabExteriorViewPolicy89.Exclude(hostCab,ci,consist.VehicleIndexForPart(partIndex),draw))
                    continue;
                if (draw.Material.Blend != blended)
                    continue;
                if (!frustum.IntersectsAabb(draw.WorldMin, draw.WorldMax))
                {
                    PlacementsCulled++;
                    continue;
                }
                DrawConsistPart(draw, debugFlat);
            }
        }
        SetBlend(false);
    }

    private void DrawConsistPart(ConsistDraw draw, bool debugFlat)
    {
        ApplyMaterial(draw.Material, debugFlat, forceOpaque: false);
        _shader.SetInt("uInstanced", 0);
        if(draw.SourceInstanceModels is {} instances)
        {
            foreach(var model in instances)
            {
                _shader.SetMatrix("uModel",model);
                draw.Mesh.Draw();Count(draw.Mesh.IndexCount,1);SourceInstanceDrawCalls++;
            }
        }
        else
        {
            _shader.SetMatrix("uModel", draw.Model);
            draw.Mesh.Draw();Count(draw.Mesh.IndexCount, 1);
        }
    }

    /// <summary>CAB-CATALOGUE: draws the imported cockpit. The camera sits inside
    /// the interior shell, so face culling is off (the walls are authored
    /// outward-facing) and every part keeps its catalog material/texture.</summary>
    private void DrawCab(CabInterior cab, bool debugFlat,Vector3 eye)
    {
        CabCrashDiagnostics87.Phase("cab-draw");
        try { DrawCabCore87(cab,debugFlat,eye); }
        catch(Exception error) { CabCrashDiagnostics87.Report(error); throw; }
    }

    private void DrawCabCore87(CabInterior cab, bool debugFlat,Vector3 eye)
    {
        cab.ResetDrawCounters();
        _shader.SetInt("uInstanced", 0);
        _shader.SetInt("uUseVertexColor", 0);
        _shader.SetInt("uShaded", 1);
        foreach (CabPartDraw part in cab.Parts.Where(p=>p.Opacity>0&&p.Visible)
            .OrderBy(p=>p.Opacity<1||p.Material.Blend?1:0)
            .ThenByDescending(p=>p.Opacity<1||p.Material.Blend?
                ((p.WorldMin+p.WorldMax)*.5f-eye).LengthSquared:0))
        {
            CabCrashDiagnostics87.Part(part.Name,part.MeshId,part.Material.Name);
            ApplyMaterial(part.Material, debugFlat, forceOpaque: false);
            // OneTexture native9aa6c8/a309e0 multiplies geometry opacity and
            // material alpha. Source windows are authored translucent overlays.
            var color=part.AnimatedColor??part.Material.BaseColor;color.W*=part.Opacity;
            _shader.SetVector4("uBaseColor",color);
            // The ordinary original OneTexture shader multiplies geometry
            // opacity into the output alpha. A coverage-only desktop .5 cut
            // must not erase an explicitly translucent source control.
            if(part.Opacity<1)_shader.SetInt("uAlphaCut",0);
            SetBlend((part.Opacity<1||part.Material.Blend)&&!debugFlat,part.Material.AdditiveGlow);
            // ApplyMaterial re-enables culling for single-sided materials; the
            // interior is seen from the inside, so keep it off for the whole pass.
            GL.Disable(EnableCap.CullFace);
            _shader.SetMatrix("uModel", part.Model);
            part.Mesh.Draw();
            Count(part.Mesh.IndexCount, 1);
            cab.NoteDraw(part.MeshId,part.Mesh.IndexCount);
            cab.NoteVertices(part.Mesh.VertexCount);
        }
        SetBlend(false);
        GL.Enable(EnableCap.CullFace);
    }

    private void ApplyMaterial(SceneMaterial material, bool debugFlat, bool forceOpaque)
    {
        MaterialSubmission89 submission=default;
        ApplyMaterialScoped89(material,debugFlat,forceOpaque,ref submission);
    }

    private struct MaterialSubmission89
    {
        public int ValidInts,IntValues;
        public bool HasColor;
        public Vector4 Color;
    }
    private void MaterialInt89(ref MaterialSubmission89 state,int slot,string name,int value)
    {
        int bit=1<<slot;
        if((state.ValidInts&bit)!=0&&((state.IntValues&bit)!=0?1:0)==value)return;
        _shader.SetInt(name,value);
        state.ValidInts|=bit;
        if(value!=0)state.IntValues|=bit;else state.IntValues&=~bit;
    }
    private void MaterialColor89(ref MaterialSubmission89 state,Vector4 color)
    {
        if(state.HasColor&&
            BitConverter.SingleToInt32Bits(state.Color.X)==BitConverter.SingleToInt32Bits(color.X)&&
            BitConverter.SingleToInt32Bits(state.Color.Y)==BitConverter.SingleToInt32Bits(color.Y)&&
            BitConverter.SingleToInt32Bits(state.Color.Z)==BitConverter.SingleToInt32Bits(color.Z)&&
            BitConverter.SingleToInt32Bits(state.Color.W)==BitConverter.SingleToInt32Bits(color.W))return;
        _shader.SetVector4("uBaseColor",color);state.Color=color;state.HasColor=true;
    }

    private void ApplyMaterialScoped89(SceneMaterial material, bool debugFlat, bool forceOpaque,
        ref MaterialSubmission89 submission,Vector4? finalBaseColor=null)
    {
        BindMaterialLighting96(debugFlat ? Vector3.One : material.AmbientRatio,
            debugFlat ? Vector3.Zero : material.Emissive, debugFlat ? null : material.ClassicLighting98?.Ambient);
        MaterialColor89(ref submission,finalBaseColor??material.BaseColor);
        MaterialInt89(ref submission,0,"uHasTexture", material.Texture is not null ? 1 : 0);
        MaterialInt89(ref submission,1,"uTextureAlphaIsOpacity", material.TextureAlphaIsOpacity ? 1 : 0);
        int shading = material.AdditiveGlow || material.Unlit98 ? 0 : material.AmbientOnly98 ? 2 : 1;
        MaterialInt89(ref submission,2,"uShaded", shading);
        MaterialInt89(ref submission,3,"uSignalGlow", material.SignalGlow ? 1 : 0);
        MaterialInt89(ref submission,4,"uLampGlow", material.LampGlow ? 1 : 0);
        var finish = debugFlat || material.AdditiveGlow ? null : material.Finish97f12;
        BindMaterialFinish97f12(finish, finish is null ? null : material.FinishTexture97f12);
        BindStockBump98(debugFlat || material.AdditiveGlow ? null : material.StockBump98);
        if (material.Texture is not null)
            material.Texture.Bind(TextureUnit.Texture0);

        bool alphaCut = material.AlphaCut && !debugFlat && !forceOpaque &&
                        !material.AdditiveGlow;
        MaterialInt89(ref submission,5,"uAlphaCut", alphaCut ? 1 : 0);
        SetBlend(material.Blend && !debugFlat, material.AdditiveGlow);

        if (material.DoubleSided)
            GL.Disable(EnableCap.CullFace);
        else
            GL.Enable(EnableCap.CullFace);
    }

    private StockBumpSurface98? _boundBump98;
    private void BindStockBump98(StockBumpSurface98? bump)
    {
        if (ReferenceEquals(_boundBump98, bump)) return;
        _boundBump98 = bump;
        if (bump is null) _shader.SetInt("uBumpMode98", 0);
        else bump.Bind(_shader, _ambientSky * .5f, _sunColor * .5f);
    }

    private WorldMaterialFinish97f12? _boundFinish97f12;
    private Texture? _boundFinishTexture97f12;

    private void BindMaterialFinish97f12(WorldMaterialFinish97f12? finish, Texture? texture)
    {
        var previous = _boundFinish97f12;
        if (previous?.Mode != finish?.Mode)
            _shader.SetInt("uFinishMode", finish is null ? 0 : (int)finish.Mode);
        if (finish is not null)
        {
            if (previous?.SpecularAndPower != finish.SpecularAndPower)
                _shader.SetVector4("uFinishSpecularAndPower", finish.SpecularAndPower);
            if (previous?.Amount != finish.Amount)
                _shader.SetFloat("uReflectAmount", finish.Amount);
        }
        if (!ReferenceEquals(_boundFinishTexture97f12, texture))
        {
            if ((_boundFinishTexture97f12 is null) != (texture is null))
                _shader.SetInt("uHasReflectionMap", texture is null ? 0 : 1);
            texture?.Bind(TextureUnit.Texture4);
            _boundFinishTexture97f12 = texture;
        }
        _boundFinish97f12 = finish;
    }

    private Vector4 _boundClassicMaterialAmbient98;

    private void BindMaterialLighting96(Vector3 ambientRatio, Vector3 emissive, Vector3? authoredAmbient = null)
    {
        var classicAmbient = authoredAmbient is { } color ? new Vector4(color, 1f) : Vector4.Zero;
        if (_boundClassicMaterialAmbient98 != classicAmbient)
        {
            _shader.SetVector4("uClassicMaterialAmbient98", classicAmbient);
            _boundClassicMaterialAmbient98 = classicAmbient;
        }
        // Most source materials use identity terms. Keep their existing draw
        // cost: upload only on a material transition, including terrain reset.
        if (_boundMaterialAmbientRatio != ambientRatio)
        {
            _shader.SetVector3("uMaterialAmbientRatio", ambientRatio);
            _boundMaterialAmbientRatio = ambientRatio;
        }
        if (_boundMaterialEmissive != emissive)
        {
            _shader.SetVector3("uMaterialEmissive", emissive);
            _boundMaterialEmissive = emissive;
        }
    }

    private void SetBlend(bool on, bool additive = false)
    {
        if (on == _blendOn && (!on || additive == _additiveBlend))
            return;
        _blendOn = on;
        _additiveBlend = on && additive;
        if (on)
        {
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha,
                additive ? BlendingFactor.One : BlendingFactor.OneMinusSrcAlpha);
            GL.DepthMask(false);
        }
        else
        {
            GL.Disable(EnableCap.Blend);
            GL.DepthMask(true);
        }
    }

    private void Count(int indexCount, int instances)
    {
        DrawCalls++;
        InstancesDrawn += instances;
        TrianglesDrawn += indexCount / 3 * instances;
    }

    private Texture2DArray? _openBaseboardEdges98;

    private void BindOpenBaseboardEdges98(string assets)
    {
        if (_openBaseboardEdges98 is null)
        {
            var parent = Directory.GetParent(assets);
            if (parent?.Name.Equals("surveyor-contexts", StringComparison.OrdinalIgnoreCase) == true &&
                parent.Parent is { } package)
                assets = package.FullName;
            string directory = Path.Combine(assets, "local", "terrain");
            byte[] Read(string filename)
            {
                string path = Path.Combine(directory, filename);
                var image = ImageResult.FromMemory(File.ReadAllBytes(path), ColorComponents.RedGreenBlueAlpha);
                if (image.Width != 64 || image.Height != 64 || image.Data.Length != 64 * 64 * 4)
                    throw new InvalidDataException("Original baseboard texture must be 64×64 RGBA: " + path);
                return image.Data;
            }
            var wall = Read("rubbermesh.tga");
            var lip = Read("rubbertop.tga");
            var texture = new Texture2DArray(64, 64, 2, TextureMinFilter.LinearMipmapLinear,
                TextureMagFilter.Linear, mipmaps: true, repeat: true);
            try
            {
                texture.UploadLayer97f11(0, wall, transferPixels: true, generateMipmaps: false);
                texture.UploadLayer97f11(1, lip, transferPixels: true, generateMipmaps: true);
                _openBaseboardEdges98 = texture;
            }
            catch
            {
                texture.Dispose();
                throw;
            }
        }
        _openBaseboardEdges98.Bind(TextureUnit.Texture9);
    }

    public void Dispose()
    {
#if TRAINZLAB_SURVEYOR_90S1
        ClearWorldSignalNameMeshes98();
        _missingSceneryBox98?.Dispose();
        _missingSceneryLabel98?.Dispose();
#endif
        _openBaseboardEdges98?.Dispose();
        DisposeCoverage87();
        _gpuVisibility?.Dispose();
        _gpuTerrain?.Dispose();
        DisposeVehicleBatches930();
        DisposeSunShadows98();
        DisposeContactShadows98();
        _gpuPoses?.Dispose();
        DisposeEngineSmoke();
        DisposeNativeSparks();
        DisposeSkyWeather113();
        if(_starsA!=0)GL.DeleteTexture(_starsA);
        if(_starsB!=0)GL.DeleteTexture(_starsB);
        _shader.Dispose();
        _skyShader.Dispose();
        _lampShader.Dispose();
        foreach(var texture in _coronaTextures.Values)texture.Dispose();
        DisposeWaterSky98();
        _waterShader?.Dispose();
        _waterNormalFrames93?.Dispose();
        DisposeWaterChoices97f11();
        _portalText.Dispose();
        GL.DeleteVertexArray(_skyVao);
        GL.DeleteVertexArray(_lampVao);
        GL.DeleteBuffer(_lampVbo);
    }
}
