"""Allow only the existing-row LYR4 edits supported by Highland's source banks."""

edit("SurveyorNativeLayers.cs",
    """/// <summary>Original .lyr version1/2, bank1 slots0..63 / bank2 slots128..191.""",
    """/// <summary>Original .lyr v1/v2 and the two retained Highland v4 bank shapes.
/// Bank1 slots0..63 / bank2 slots128..191.""")

edit("SurveyorNativeLayers.cs",
    """    private const string HighlandRouteLayersSha98 = "9747d09e910e3671ea1fb3bd027d9c11ba8e58cf52dde9f5ed2b146479f1553f";
    private const string HighlandSessionLayersSha98 = "ae989a0ed700c6ffa8bce92c663913bfcf64db582ade60270366044e68fe6b7d";
""",
    """    private const byte HighlandEditableLayerFlags98 = 2 | 4;
""")

edit("SurveyorNativeLayers.cs",
    """        if (highland && NativeBytes.Hash(_bytes) != (Bank == 1 ? HighlandRouteLayersSha98 : HighlandSessionLayersSha98))
            throw new InvalidDataException("Unknown Highland LYR4 bank.");
""", "")

edit("SurveyorNativeLayers.cs",
    """            // The two exact source tails stay opaque. Their independent pins
            // authenticate the differing route and profile byte words.
            p = checked(p + 4);""",
    """            // Only names and observed visibility/lock fields can vary. Keep
            // the original single-row identities, default bit, and opaque tails.
            if (_rows.Count != 1 || _rows[0].Slot != (Bank == 1 ? 0 : 128) ||
                (_bytes[_rows[0].Flag] & ~HighlandEditableLayerFlags98) != 1 ||
                (Bank == 2 && (_overrides.Count != 1 || _overrides[0].Slot != 0)) ||
                NativeBytes.U32(_bytes, p) != (Bank == 1 ? 0u : 1u))
                throw new InvalidDataException("Unknown Highland LYR4 bank shape.");
            p = checked(p + 4);""")

edit("SurveyorNativeLayers.cs",
    """    {RequireMutable98();var r=_rows.Single(r=>r.Slot==slot);_bytes[r.Flag]=enabled?(byte)(_bytes[r.Flag]|mask):(byte)(_bytes[r.Flag]&~mask);}
    private void RequireMutable98()
    {
        if (Version == 4) throw new NotSupportedException("Highland layer edits require their original LYR4 writer.");
    }
    public void Rename(byte slot,byte[] nulTerminatedName)
    {
        RequireMutable98();""",
    """    {
        if (Version == 4 && (mask & ~HighlandEditableLayerFlags98) != 0)
            throw new NotSupportedException("Unknown Highland LYR4 row flag mutation.");
        var r=_rows.Single(r=>r.Slot==slot);_bytes[r.Flag]=enabled?(byte)(_bytes[r.Flag]|mask):(byte)(_bytes[r.Flag]&~mask);
    }
    internal void SetHighlandRowFlags98(byte slot, byte value)
    {
        if (Version != 4 || (value & ~HighlandEditableLayerFlags98) != 1)
            throw new NotSupportedException("Unknown Highland LYR4 row flag mutation.");
        var row = _rows.Single(row => row.Slot == slot);
        _bytes[row.Flag] = value;
    }
    internal bool SetHighlandRouteVisibility98(byte routeSlot, bool hidden)
    {
        if (Version != 4 || Bank != 2 || routeSlot != 0)
            throw new NotSupportedException("Only the existing Highland profile visibility entry can be edited.");
        byte value = hidden ? (byte)4 : (byte)0;
        if (_overrides[0].Flags == value) return false;
        // The validated one-entry prefix is version, count, slot, flags.
        _bytes[6] = value;
        _overrides[0] = new(routeSlot, value);
        return true;
    }
    public void Rename(byte slot,byte[] nulTerminatedName)
    {""")

edit("SurveyorLayerMembership18.cs",
    """        if(format is not (1 or 2)||rows.Count>64""",
    """        if(before.Version==4)throw new NotSupportedException("Highland LYR4 layer membership requires its original row extension contract.");
        if(format is not (1 or 2)||rows.Count>64""")

edit("SurveyorLayerMembership18.cs",
    """        rows[at]=rows[at] with{NameBytes=(byte[])originalName.Clone()};Write(bank,rows);return true;""",
    """        var codec=Codec(bank);
        if(codec.Version==4)
        {
            codec.Rename(slot,originalName);
            if(bank==1)_route=codec.Encode();else _session=codec.Encode();
            return true;
        }
        rows[at]=rows[at] with{NameBytes=(byte[])originalName.Clone()};Write(bank,rows);return true;""")

edit("SurveyorLayerMembership18.cs",
    """        rows[at]=rows[at] with{Flags=next};Write(bank,rows);return true;""",
    """        var codec=Codec(bank);
        if(codec.Version==4)
        {
            codec.SetHighlandRowFlags98(slot,next);
            if(bank==1)_route=codec.Encode();else _session=codec.Encode();
            return true;
        }
        rows[at]=rows[at] with{Flags=next};Write(bank,rows);return true;""")

edit("SurveyorLayerMembership18.cs",
    """        var codec=Codec(2);uint version=codec.Version;
        if(version==1)""",
    """        var codec=Codec(2);uint version=codec.Version;
        if(version==4)
        {
            if(hidden is null)throw new NotSupportedException("Highland LYR4 retains the existing profile visibility entry.");
            if(!codec.SetHighlandRouteVisibility98(routeSlot,hidden.Value))return false;
            _session=codec.Encode();
            return true;
        }
        if(version==1)""")

edit("SurveyorLayerDocument.cs",
    """        codec.SetFlags(slot,255,false);codec.SetFlags(slot,value,true);if(bank==1)_route=codec.Encode();else _session=codec.Encode();return true;""",
    """        if(codec.Version==4)codec.SetHighlandRowFlags98(slot,value);
        else {codec.SetFlags(slot,255,false);codec.SetFlags(slot,value,true);}
        if(bank==1)_route=codec.Encode();else _session=codec.Encode();return true;""")

edit("SurveyorLayerDocument.cs",
    """        if(SessionVersion!=2)throw new NotSupportedException("Version1has no override prefix; no implicit original writer-version migration.");""",
    """        var codec=new SurveyorNativeLayers(_session,2);
        if(codec.Version==4)
        {
            if(!codec.SetHighlandRouteVisibility98(routeSlot,hidden))return false;
            _session=codec.Encode();
            return true;
        }
        if(codec.Version!=2)throw new NotSupportedException("Version1has no override prefix; no implicit original writer-version migration.");""")

edit("SurveyorHighlandProfileRetention98.cs",
    """        // Keep the original layer owner while the saved v4 train records remain
        // opaque to the legacy layer editor. The authoring journal is separate.
        foreach (string member in new[] { routeTrack, profile, routeLayers, profileLayers })
            if (!original[member].AsSpan().SequenceEqual(saved[member]))
                throw new InvalidDataException("Highland's saved profile has a changed member outside its current writer: " + member);

        return true;""",
    """        foreach (string member in new[] { routeTrack, profile })
            if (!original[member].AsSpan().SequenceEqual(saved[member]))
                throw new InvalidDataException("Highland's saved profile has a changed member outside its current writer: " + member);

        // Both v4 bank layouts hold membership, identity and the opaque tail
        // fixed, including when the editor baseline came from an earlier edit.
        RequireHighlandLayerShape(original[routeLayers], 1);
        RequireHighlandLayerShape(original[profileLayers], 2);
        RequireHighlandLayerShape(saved[routeLayers], 1);
        RequireHighlandLayerShape(saved[profileLayers], 2);
        return true;
    }

    private static void RequireHighlandLayerShape(byte[] bytes, int bank)
    {
        if (new SurveyorNativeLayers(bytes, bank).Version != 4)
            throw new InvalidDataException("Highland's saved layers require the original LYR4 bank shape.");""")
