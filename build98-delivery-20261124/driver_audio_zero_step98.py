"""Retain positional audio history on Driver frames with no world step."""

edit("SpatialMotion93.cs",
     '''        if(!_ready||!Finite(position)||!float.IsFinite(seconds)||seconds<=0)
        {Reset(position);return Velocity;}
        Velocity=Filter(Velocity,_position,position,seconds);
        _position=position;''',
     '''        if(!_ready||!Finite(position)||!float.IsFinite(seconds))
        {Reset(position);return Velocity;}
        // The original setters sample the position even when time has not advanced.
        if(seconds>0f)Velocity=Filter(Velocity,_position,position,seconds);
        _position=position;''')

edit("AudioEngine.cs",
     '''        if(listenerSeconds97f9>0f)
        {
            var listener=_listenerMotion93.Advance(_listenerPosition,listenerSeconds97f9);
            ApplyListenerVelocity93(SpatialSoundEnabled?listener:Vector3.Zero);
        }
        if(!(sourceSeconds97f9>0f))return;
        for(int i=0;i<_sources.Length;i++)''',
     '''        var listener=_listenerMotion93.Advance(_listenerPosition,listenerSeconds97f9);
        ApplyListenerVelocity93(SpatialSoundEnabled?listener:Vector3.Zero);
        for(int i=0;i<_sources.Length;i++)''')
