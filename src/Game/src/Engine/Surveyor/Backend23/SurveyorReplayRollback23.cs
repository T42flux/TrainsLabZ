#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
namespace TrainzLab.Engine.Surveyor.Backend23;

/// <summary>Ordered CPU replay compensation. Actions execute the ACTUAL source
/// Undo/Redo/Restore methods; completion is recorded only after they return.
/// The Session independently verifies the full native+construction fingerprint
/// afterwards. This does not acknowledge any GPU/Scene/World publication.</summary>
public sealed class SurveyorReplayRollback23
{
    private readonly List<(string Owner,Action Restore)> _completed=new();
    private bool _finished;
    public void Apply(string actualOwner,Action actualReplay,Action actualInverse)
    {
        if(_finished)throw new InvalidOperationException("CPU replay transaction has ended.");
        ArgumentNullException.ThrowIfNull(actualReplay);ArgumentNullException.ThrowIfNull(actualInverse);
        // Reserve tracking capacity before mutating an actual source.
        _completed.EnsureCapacity(_completed.Count+1);actualReplay();_completed.Add((actualOwner,actualInverse));
    }
    public void Commit(){if(_finished)throw new InvalidOperationException("CPU replay transaction has ended.");_finished=true;_completed.Clear();}
    public IReadOnlyList<Exception> Rollback()
    {
        if(_finished)throw new InvalidOperationException("CPU replay transaction has ended.");_finished=true;
        var failures=new List<Exception>();
        for(int i=_completed.Count-1;i>=0;i--)try{_completed[i].Restore();}catch(Exception error){failures.Add(new InvalidOperationException("Actual replay compensation failed for "+_completed[i].Owner,error));}
        _completed.Clear();return failures;
    }
}
#endif
