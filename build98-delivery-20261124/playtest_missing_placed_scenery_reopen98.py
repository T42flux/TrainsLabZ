"""Supplier edits added with wq.py."""

edit('SurveyorS1Source.cs', r'''    private static byte[] Construct(uint id,SurveyorS1Resource resource,SurveyorNativeCoordinate p,uint yaw,byte layer)
    {
        // 4dc558/182548/8692fc and both actual R15 snapshots: v4,
        // opaque black, empty script, common v1, zero pitch/roll, nonnull empty name.
        var row=new byte[64];NativeBytes.U32(row,0,id);NativeBytes.U32(row,4,0x6d4f424a);NativeBytes.U32(row,8,resource.Key.Content);NativeBytes.U32(row,12,resource.Key.PackedUser);NativeBytes.U32(row,16,44);''',
    r'''    private static byte[] Construct(uint id,SurveyorS1Resource resource,SurveyorNativeCoordinate p,uint yaw,byte layer)
        => Construct(id,resource.Key,p,yaw,layer);
    private static byte[] Construct(uint id,SurveyorNativeKuid key,SurveyorNativeCoordinate p,uint yaw,byte layer)
    {
        // 4dc558/182548/8692fc and both actual R15 snapshots: v4,
        // opaque black, empty script, common v1, zero pitch/roll, nonnull empty name.
        var row=new byte[64];NativeBytes.U32(row,0,id);NativeBytes.U32(row,4,0x6d4f424a);NativeBytes.U32(row,8,key.Content);NativeBytes.U32(row,12,key.PackedUser);NativeBytes.U32(row,16,44);''')

edit('SurveyorS1Source.cs', r'''            var actor=after.ReadActor(id);var resource=_catalog.Resolve(actor.Asset);resource.ValidateResolved();Position(actor.Position);Layer(actor.Layer);NativeBytes.Finite(BitConverter.UInt32BitsToSingle(actor.YawBits));
            var r=afterRows[id];byte[] expected=Construct(id,resource,actor.Position,actor.YawBits,actor.Layer);''',
    r'''            var actor=after.ReadActor(id);
            Position(actor.Position);Layer(actor.Layer);NativeBytes.Finite(BitConverter.UInt32BitsToSingle(actor.YawBits));
            var r=afterRows[id];
            SurveyorNativeKuid constructorKey;
#if TRAINZLAB_SURVEYOR_90S1
            // A cold authenticated save can carry a lost body. Its full
            // JBOm record still has to match the ordinary creator below;
            // creating or otherwise resolving an asset stays resource-owned.
            if (!requireCreatorProvenance && _catalog.ClaimedRouteActors97 is not null && r.Tag == 0x6d4f424a &&
                MissingSceneryOccurrence98.IsOrdinary(r.Tag, r.Asset) && !_catalog.TryResolve97(actor.Asset, out _))
                constructorKey = actor.Asset;
            else
#endif
            {
                var resource = _catalog.Resolve(actor.Asset);
                resource.ValidateResolved();
                constructorKey = resource.Key;
            }
            byte[] expected=Construct(id,constructorKey,actor.Position,actor.YawBits,actor.Layer);''')
