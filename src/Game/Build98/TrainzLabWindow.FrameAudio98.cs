using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Build 98 (user, 28 Nov 2026: horn Doppler in Chase and other views). The audio tick ran at the end of the
/// world frame, before OnUpdateFrame moved the Driver camera to the new train position (with the pipelined step, after a
/// camera computed from the previous step). The listener was sampled one world step behind the emitters, so with uneven
/// step lengths the original 0x18c698 velocity filter read a false relative speed and the horn pitch wobbled in every
/// view that rides with the train. The original samples the listener (0x18cb2c) and the sources (0x18c8e0) in the same
/// frame, after the camera update. The world frame now queues its audio tick and OnUpdateFrame runs it after the camera
/// update; queued ticks merge their frame time and world-step time. The Doppler law itself is unchanged.</summary>
public sealed partial class TrainzLabWindow
{
    private bool _frameAudioPending98;
    private double _frameAudioSeconds98, _frameAudioMotionSeconds98;

    private void QueueFrameAudio98(double frameSeconds, int worldSteps)
    {
        if (_audio is null) return;
        _frameAudioPending98 = true;
        _frameAudioSeconds98 += frameSeconds;
        _frameAudioMotionSeconds98 += _simulationCadence.LastStepSeconds * worldSteps;
    }

    private void FlushFrameAudio98()
    {
        if (!_frameAudioPending98) return;
        double frameSeconds = _frameAudioSeconds98, motionSeconds = _frameAudioMotionSeconds98;
        _frameAudioPending98 = false;
        _frameAudioSeconds98 = _frameAudioMotionSeconds98 = 0;
        if (_audio is null || _camera is null) return;
        if (_trainAudio is not null)
        {
            // I5 single-owner mask (unchanged from the world frame): the legacy scheduler skips classes the
            // installed native seam owns.
            _trainAudio.Suppressed = NativeAudioOwner?.Ownership.LegacySuppressed ?? NativeAudioClasses.None;
            if (_sim is not null)
                _trainAudio.Update((float)Math.Min(frameSeconds, 0.1), _sim, _camera.Position);
        }
        _audio.SetListener(_camera.Position, _camera.Forward, Vector3.UnitY);
        // Claude, 2 Dec 2026: the listener's Doppler velocity follows the camera's target (original 0x5512d8), not
        // the eye, so zooming, orbiting and the free camera no longer swing the pitch.
        var anchor98 = DopplerListenerAnchor98();
        _audio.SetListenerMotionAnchor98(anchor98.Kind, anchor98.Point, anchor98.Identity);
        // build97-fix9: velocities over the simulated step; a free camera moves in real time.
        _audio.MotionSeconds97f9 = (float)motionSeconds;
        _audio.ListenerMotionSeconds97f9 = FreeCameraActive ? (float)frameSeconds : _audio.MotionSeconds97f9;
        _audio.Tick((float)frameSeconds);
    }
}
