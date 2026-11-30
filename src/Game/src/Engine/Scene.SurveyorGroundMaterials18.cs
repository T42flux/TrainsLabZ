#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTK.Graphics.OpenGL4;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

// ROOT shared partial proposal: actual GPU array preparation, not an ACK sink.
public sealed partial class Scene
{
    internal sealed class SurveyorGroundArrays18 : IDisposable
    {
        private readonly Scene _owner;private Texture2DArray? _palette,_weights;private readonly int _layers;
        private bool _retired21;private GroundWeightAtlas922 _atlas94;
        internal SurveyorGroundArrays18(Scene owner,GroundData ground,TerrainData terrain)
        {
            _owner=owner;_layers=Math.Max(1,(ground.Palette.Count+3)/4);
            try
            {
                _palette=BuildGroundPalette98(ground, owner.Assets.Textures);
                int texels=73*73,channels=_layers*4;var fields=new float[terrain.Sections.Count][];var at=new Dictionary<(int,int),int>();
                for(int s=0;s<terrain.Sections.Count;s++)
                {
                    var section=terrain.Sections[s];if(section.VertexCount!=texels)throw new InvalidOperationException("Actual original ground section topology changed.");at.Add((section.H,section.V),s);
                    var values=new float[texels*channels];for(int local=0;local<texels;local++)
                        foreach(var layer in ground.Layers[section.VertexStart+local]){if(layer.TextureIndex>=ground.Palette.Count)throw new InvalidOperationException("Unresolved actual ground texture layer.");values[local*channels+layer.TextureIndex]+=layer.Weight;}
                    fields[s]=values;
                }
                for(int s=0;s<terrain.Sections.Count;s++)
                {
                    var section=terrain.Sections[s];
                    if(at.TryGetValue((section.H+1,section.V),out int east))for(int k=0;k<73;k++)AverageGroundVertex(fields[s],k*73+72,fields[east],k*73,channels);
                    if(at.TryGetValue((section.H,section.V+1),out int south))for(int k=0;k<73;k++)AverageGroundVertex(fields[s],72*73+k,fields[south],k,channels);
                }
                // build94: the terrain shader samples packed 73x73 fields (GroundWeightAtlas922, build92-fix2);
                // per-section 73x73 layers here made every edited ground read the wrong texels/layers.
                _atlas94=GroundWeightAtlas922.Create(checked(terrain.Sections.Count*_layers));
                _weights=new Texture2DArray(_atlas94.Width,_atlas94.Height,_atlas94.Pages,TextureMinFilter.Linear,TextureMagFilter.Linear,mipmaps:false,repeat:false);
                _weights.PaintLayers98 = GroundPaintLayers98.Build(ground, terrain);
                var rgba=new byte[texels*4];var page94=new byte[_atlas94.Width*_atlas94.Height*4];
                for(int s=0;s<fields.Length;s++)for(int l=0;l<_layers;l++)
                {
                    for(int t=0;t<texels;t++)for(int c=0;c<4;c++)rgba[t*4+c]=ToWeightByte(fields[s][t*channels+l*4+c]);
                    int field94=s*_layers+l;_atlas94.CopyField(field94,rgba,page94);
                    if((field94+1)%_atlas94.FieldsPerPage==0||field94==_atlas94.Fields-1){_weights.UploadLayer(field94/_atlas94.FieldsPerPage,page94);Array.Clear(page94);}
                }
            }
            catch(Exception error){using var failed=new TrainzLab.Engine.Surveyor.Backend21.SurveyorOwnedResources21();failed.Own(this);failed.Abort(error);throw;}
        }
        internal (Texture2DArray? Palette,Texture2DArray? Weights,int Layers) Commit()
        {
            if(_palette is null||_weights is null)throw new InvalidOperationException("Actual ground arrays are not prepared/already consumed.");
            var previous=(_owner.GroundArray,_owner.GroundWeights,_owner.GroundWeightLayers);
            if(previous.GroundWeights is{}oldWeights94&&_owner.GroundWeightAtlasLayout922 is{}oldAtlas94)_owner.RememberAtlas94(oldWeights94,oldAtlas94);
            _owner.RememberAtlas94(_weights,_atlas94);_owner.GroundWeightAtlasLayout922=_atlas94;
            _owner.GroundArray=_palette;_owner.GroundWeights=_weights;_owner.GroundWeightLayers=_layers;_palette=null;_weights=null;return previous;
        }
        public void Dispose()
        {
            if(_retired21)return;_retired21=true;var palette=_palette;var weights=_weights;_palette=null;_weights=null;
            using var retired=new TrainzLab.Engine.Surveyor.Backend21.SurveyorOwnedResources21();if(palette is not null)retired.Own(palette);if(weights is not null)retired.Own(weights);
        }
    }
    internal SurveyorGroundArrays18 PrepareSurveyorGroundArrays18(GroundData actualGround,TerrainData actualTerrain)=>new(this,actualGround,actualTerrain);
    internal void RestoreSurveyorGroundArrays18(Texture2DArray? palette,Texture2DArray? weights,int layers)
    {GroundArray=palette;GroundWeights=weights;GroundWeightLayers=layers;if(weights is not null&&AtlasOf94(weights) is{}atlas94)GroundWeightAtlasLayout922=atlas94;}
}
#endif
