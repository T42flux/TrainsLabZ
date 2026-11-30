#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class PlacedSceneryPfx27
{
    // Reuse the last published native poses; do not decode/allocate entire OBS
    // containers for every animated frame. Publication is still Session-owned.
    internal void RefreshAnimationFrames28(AttachmentFrame actualFrame)
    {
        var frames = ReadAttachmentFrames98(actualFrame);
        for (int i = 0; i < frames.Length; i++) _emitters[i].Frame = frames[i];
        _epoch++;
    }

    internal bool OwnsPlacedEmitter98(object source, uint actorId)
    {
        Ready();
        if (!ReferenceEquals(_source,source) || !_published)
            throw new InvalidOperationException("Placed PFX ownership requires the current published source.");
        return _emitters.Any(owner=>owner.Identity.RecordId==actorId);
    }

    internal Prepared PrepareHeldAttachmentFrames98(AttachmentFrame actualFrame)
    {
        long epoch = _epoch;
        var frames = ReadAttachmentFrames98(actualFrame);
        var rows = new Publication[frames.Length];
        for (int i = 0; i < frames.Length; i++)
            rows[i] = new(frames[i], _emitters[i].Visible, _emitters[i].Pose28!);
        if (_epoch != epoch) throw new InvalidOperationException("Placed PFX changed during frame preparation.");
        return Prepared.Create(this, epoch, rows);
    }

    private Matrix4[] ReadAttachmentFrames98(AttachmentFrame actualFrame)
    {
        Ready();if(!_published)throw new InvalidOperationException("Publish native PFX poses before animation refresh.");
        var frames=new Matrix4[_emitters.Count];
        for(int i=0;i<_emitters.Count;i++)
        {
            var emitter=_emitters[i];var pose=emitter.Pose28??throw new InvalidOperationException("No published native emitter pose.");
            frames[i]=actualFrame(pose,emitter.Definition);Validate(frames[i]);
            if(Vector3.TransformVector(new Vector3(0,0,-1),frames[i]).LengthSquared<1e-12f)throw new InvalidDataException("Degenerate live attachment axis.");
        }
        return frames;
    }
}
#endif
