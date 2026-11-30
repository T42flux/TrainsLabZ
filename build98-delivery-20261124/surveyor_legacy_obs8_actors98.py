"""Read and save the original OBS8 Actor1 layout without inventing an OBS9 suffix."""

edit("SurveyorNativeRecords.cs",
     """/// format prefix (OBS9/TRK2/RLR14 or no prefix for TRC). Unknown record payloads""",
     """/// format prefix (OBS9 family/TRK2/RLR14 or no prefix for TRC). Unknown record payloads""")

edit("SurveyorNativeRecords.cs",
     """        if(prefix is {} expected){if(NativeBytes.U32(_bytes,p)!=expected)throw new InvalidDataException("Original container prefix mismatch.");p+=4;}""",
     """        bool legacyObjects = offset == 0 && prefix == 9 && HasLegacyObjectHeader98(_bytes);
        if (prefix is { } expected)
        {
            if (NativeBytes.U32(_bytes, p) != expected && !legacyObjects)
                throw new InvalidDataException("Original container prefix mismatch.");
            p += 4;
        }""")

edit("SurveyorNativeRecords.cs",
     """        EndOffset=p+tail;
    }
    public byte[] Encode()""",
     """        EndOffset=p+tail;
        if (legacyObjects && (tail != 16 || EndOffset != _bytes.Length ||
            NativeBytes.U32(_bytes, p + 4) != 5 || NativeBytes.U32(_bytes, p + 8) != 8 ||
            NativeBytes.U32(_bytes, p + 12) != uint.MaxValue))
            throw new InvalidDataException("Invalid legacy OBS8 tail container.");
    }

    internal static bool HasLegacyObjectHeader98(byte[] bytes) => bytes.Length >= 12 &&
        NativeBytes.U32(bytes, 0) == 8 && NativeBytes.U32(bytes, 4) == 5 && NativeBytes.U32(bytes, 8) == 8;

    // OBS8 calls the Actor reader but omits the later resolved-spec suffix.
    // The on-disk Actor1 layer is retained, including a promoted Actor0 default.
    internal static bool IsLegacyCompactActor98(byte[] bytes, int start, int length) =>
        start >= 32 && length == 30 && start <= bytes.Length - length &&
        bytes[start] == 1 && HasLegacyObjectHeader98(bytes);

    public byte[] Encode()""")

edit("SurveyorNativeRecords.cs",
     """        int p=ActorCommonOffset(r,b);""",
     """        int p=ActorCommonOffset(r,bytes,r.PayloadOffset);""")

edit("SurveyorNativeRecords.cs",
     """    private static int ActorCommonOffset(SurveyorNativeRecord r, byte[] b)
        => TryCommonPoseOffset97f11(r.Tag, b, 0, b.Length, out int actor) ? actor :""",
     """    private static int ActorCommonOffset(SurveyorNativeRecord r, byte[] b, int start = 0)
        => TryCommonPoseOffset97f11(r.Tag, b, start, r.PayloadLength, out int actor) ? actor :""")

edit("SurveyorNativeRecords.cs",
     """        if (tag == 0x6d6f6273) return length == 41 && b[start] == 1 && b[start + 30] == 1;""",
     """        if (tag == 0x6d6f6273)
            return HasLegacyObjectHeader98(b) ? IsLegacyCompactActor98(b, start, length) :
                length == 41 && b[start] == 1 && b[start + 30] == 1;""")

edit("SurveyorNativeRecords.cs",
     """var r=Record(id);int p=r.PayloadOffset+ActorCommonOffset(r,Payload(id));position.Bytes().CopyTo(_bytes,p+1);""",
     """var r=Record(id);int p=r.PayloadOffset+ActorCommonOffset(r,_bytes,r.PayloadOffset);position.Bytes().CopyTo(_bytes,p+1);""")

edit("SurveyorObsLayerAuthority25.cs",
     """        if(row.Tag==0x6d6f6273) // sbom: existing speedboard Actor1 + legacy suffix
        {
            Bound(start,41);if(row.PayloadLength!=41||bytes[start+30]!=1)throw new NotSupportedException("Unknown sbom subclass layout.");
        }""",
     """        if (row.Tag == 0x6d6f6273)
        {
            if (SurveyorNativeRecords.HasLegacyObjectHeader98(bytes))
            {
                if (!SurveyorNativeRecords.IsLegacyCompactActor98(bytes, start, row.PayloadLength))
                    throw new NotSupportedException("Unknown legacy OBS8 compact actor layout.");
            }
            else
            {
                Bound(start, 41);
                if (row.PayloadLength != 41 || bytes[start + 30] != 1)
                    throw new NotSupportedException("Unknown sbom subclass layout.");
            }
        }""")
