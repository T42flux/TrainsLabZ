#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;
public sealed partial class ScenerySoundSystem
{
    private SurveyorJunctionRecovery28? _junctionEditorRecovery28;
    internal void BindJunctionEditorRecovery28(SurveyorJunctionRecovery28 recovery)
    {
        recovery.RequireAssets(_sourceAssets);
        if(_editorEnvironment27 is null||_editorLayers26 is not null||_admitted.Count!=0||_events.Count!=0||Started!=0)throw new InvalidOperationException("Recovered junction sound policy must bind before any activation/readonly lease.");
        if(_junctionEditorRecovery28 is not null&&!ReferenceEquals(_junctionEditorRecovery28,recovery))throw new InvalidOperationException("Foreign editor recovery owner.");_junctionEditorRecovery28=recovery;
    }
    private bool IsRecoveredJunctionSound28(Instance owner)
        =>_junctionEditorRecovery28 is{}recovery&&owner.OriginalRow26 is{}row&&recovery.ReplacesSoundRow28(row);
    private bool RefuseJunctionEditorEvent28(GslSoundEvent message,Asset asset)
    {
        if(_junctionEditorRecovery28 is not{}recovery||asset.Kind!="mojunction")return false;
        recovery.RequireActive();string key=message.SourceKey??message.Source??throw new InvalidDataException("Junction event lacks actual receiver identity.");
        if(_events.TryGetValue(key,out var existing))return IsRecoveredJunctionSound28(existing);
        var exact=_instances.SingleOrDefault(i=>i.Asset.Kuid==asset.Kuid&&i.Key==key);
        if(exact is not null)return IsRecoveredJunctionSound28(exact);
        int marker=key.LastIndexOf(":scenery:",StringComparison.Ordinal);
        if(marker>=0&&int.TryParse(key[(marker+9)..],out int index))
        {
            var placed=_instances.SingleOrDefault(i=>i.Asset.Kuid==asset.Kuid&&i.Indices.Contains(index));
            if(placed is not null)return IsRecoveredJunctionSound28(placed);
        }
        // No new receiver is fabricated in this editor. Actual unrelated original
        // placed receivers keep their existing path. Unbound Driver is unchanged.
        return true;
    }
}
#endif
