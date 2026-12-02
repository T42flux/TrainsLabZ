"""Keep exact Classic OBS9 attachment poses on unchanged original rail hosts."""

edit("NativeObsSceneProjection93.cs", '''            bool originalClassicAttachment = actor.Tag == 0x74734f32 && poseSource == "original OBS8 attachment";''',
    '''            bool originalClassicAttachment = actor.Tag == 0x74734f32 &&
                poseSource is "original OBS8 attachment" or "original saved pose and coordinate";''')
