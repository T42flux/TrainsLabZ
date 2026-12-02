"""Supplier edits added with wq.py."""

edit('SurveyorTrainLayers20.cs', r'''    private readonly byte[] _original;''',
    r'''    // Original Trainz 12 Highland route manager 6. The common frames are
    // source-verified. Its Vehicle13 state and second pass remain read-only.
    internal const int RetainedVehicle13Bytes98 = 5907;
    internal const string RetainedVehicle13Sha98 = "06ab73ede6189603ca1daf14eb2b7a75e233c1d99fef5e81a36dfebac58d6dc9";

    internal static bool IsRetainedVehicle13Train98(ReadOnlySpan<byte> record)
        => record.Length == RetainedVehicle13Bytes98 &&
           Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(record))
               .Equals(RetainedVehicle13Sha98, StringComparison.OrdinalIgnoreCase);

    private readonly byte[] _original;''')

edit('SurveyorTrainLayers20.cs', r'''            if(count==0)continue;Bound(start,28);
            for(int ordinal=0;ordinal<count;ordinal++)''',
    r'''            if(count==0)continue;Bound(start,28);
            bool verifiedVehicle13 = false;
            for(int ordinal=0;ordinal<count;ordinal++)''')

edit('SurveyorTrainLayers20.cs', r'''                if(NativeBytes.U32(bytes,body) is not (9 or 10 or 11)||NativeBytes.U32(bytes,body+4)!=4)throw new NotSupportedException("Train layer decoder requires admitted original Vehicle9/10/11 and MapObject4.");''',
    r'''                uint vehicleVersion = NativeBytes.U32(bytes, body);
                if (NativeBytes.U32(bytes, body + 4) != 4)
                    throw new NotSupportedException("Train layer decoder requires original MapObject4.");
                if (vehicleVersion == 13)
                {
                    if (!verifiedVehicle13)
                        verifiedVehicle13 = IsRetainedVehicle13Train98(bytes.AsSpan(train.Offset, 20 + train.PayloadLength));
                    if (!verifiedVehicle13)
                        throw new NotSupportedException("Vehicle13 requires the exact verified legacy TrainControls record.");
                }
                else if (vehicleVersion is not (9 or 10 or 11))
                    throw new NotSupportedException("Train layer decoder requires admitted original Vehicle9/10/11.");''')

edit('SurveyorTrainLayers20.cs', r'''    public bool Reassign(byte source,byte target)
    {
        Owner();Layer(source);Layer(target);if(source==target)return false;bool changed=false;''',
    r'''    private void RequireWritableLayer98(Member member)
    {
        if (NativeBytes.U32(_bytes, member.BodyOffset) == 13)
            throw new NotSupportedException("The retained Trainz 12 Vehicle13 layer is read-only.");
    }

    public bool Reassign(byte source,byte target)
    {
        Owner();Layer(source);Layer(target);if(source==target)return false;bool changed=false;
        foreach (var member in _members.Where(member => _bytes[member.LayerOffset] == source))
            RequireWritableLayer98(member);''')

edit('SurveyorTrainLayers20.cs', r'''        foreach(var member in _members){Layer(restored[member.LayerOffset]);restored[member.LayerOffset]=_original[member.LayerOffset];}''',
    r'''        foreach (var member in _members)
        {
            byte requested = restored[member.LayerOffset];
            Layer(requested);
            if (requested != _original[member.LayerOffset]) RequireWritableLayer98(member);
            restored[member.LayerOffset] = _original[member.LayerOffset];
        }''')

edit('NativeTrainAuthoringBank93.cs', r'''        var rows=container.Records.ToDictionary(r=>r.Id,r=>block.AsSpan(r.Offset,20+r.PayloadLength).ToArray());if(record is null){if(!rows.Remove(id))throw new KeyNotFoundException("Native train is absent.");}else rows[id]=(byte[])record.Clone();''',
    r'''        var rows=container.Records.ToDictionary(r=>r.Id,r=>block.AsSpan(r.Offset,20+r.PayloadLength).ToArray());
        if ((rows.TryGetValue(id, out var currentRecord) && SurveyorTrainLayers20.IsRetainedVehicle13Train98(currentRecord)) ||
            (record is not null && SurveyorTrainLayers20.IsRetainedVehicle13Train98(record)))
            throw new NotSupportedException("The retained Trainz 12 Vehicle13 formation is read-only.");
        if(record is null){if(!rows.Remove(id))throw new KeyNotFoundException("Native train is absent.");}else rows[id]=(byte[])record.Clone();''')

edit('NativeTrainStockBroker93.cs', r'''            if (cars.Count == 0) continue;
            if (source.LocalSelection98 is not null''',
    r'''            if (cars.Count == 0 || train.Sha256 == Backend20.SurveyorTrainLayers20.RetainedVehicle13Sha98) continue;
            if (source.LocalSelection98 is not null''')

edit('NativeTrainAuthoring93.cs', r'''            if(train.Vehicles.Count==0||NativeTrainAuthoringBank93.U(record,24)!=9||''',
    r'''            if(train.Vehicles.Count==0||train.Sha256==Backend20.SurveyorTrainLayers20.RetainedVehicle13Sha98||
                NativeTrainAuthoringBank93.U(record,24)!=9||''')

edit('NativeTrainAuthoring93.cs', r'''    public IReadOnlyList<NativeEditorTrain93> Templates {get{Ready();return templates.Values.Select(v=>v.Description).Where(v=>v.Vehicles.Count>0).ToArray();}}''',
    r'''    public IReadOnlyList<NativeEditorTrain93> Templates
    {
        get
        {
            Ready();
            return templates.Values.Select(value => value.Description)
                .Where(train => train.Vehicles.Count > 0 &&
                    train.Sha256 != Backend20.SurveyorTrainLayers20.RetainedVehicle13Sha98).ToArray();
        }
    }''')
