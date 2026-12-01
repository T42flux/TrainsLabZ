#if TRAINZLAB_SURVEYOR_90S1
using System.IO;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Backend25;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.ManagedS1
{
    public sealed partial class SurveyorS1Source
    {
        internal Vector3 StockJunctionToggleBody98(uint id)
        {
            Ready();
            var row = ObsRow98(id);
            if (row.Tag != 0x6a6e4f62)
                throw new InvalidDataException("Toggle Junction lost its current native lever.");
            var position = SurveyorObsLayerAuthority25.Read(_bytes,row).Position;
            return new((float)(position.SectorX*720d+position.X),position.Z,-(float)(position.SectorY*720d+position.Y));
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorEditorSession
    {
        internal Vector3 JunctionToggleBody98(SurveyorActorKey key)
            => _junctionActors27.TryGetValue(key,out var generated)
                ? generated.Model.Row3.Xyz : HighlandJunctionTarget98(key)?.Position ?? Source(key.Session).StockJunctionToggleBody98(key.Id);
    }
}
#endif
