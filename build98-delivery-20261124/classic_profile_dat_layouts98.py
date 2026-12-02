"""Reuse the validated v3/v4 packet owner in native Surveyor and Driver."""

add("NativeProfileDat98.cs")

edit("SurveyorProfileTrains20.cs", '''/// <summary>Original profile3 leading length-delimited blocks: rule records,''',
     '''/// <summary>Classic profile leading length-delimited blocks: rule records,''')
edit("SurveyorProfileTrains20.cs", '''            if(NativeBytes.U32(_original,0)!=3)throw new NotSupportedException("Unknown original profile leading version.");
            int p=4;var blocks=new List<(int Offset,int Length)>();
            for(int i=0;i<3;i++)
            {
                int n=NativeBytes.Size(NativeBytes.U32(_original,p));int start=checked(p+4);NativeBytes.Bounds(_original,start,n);blocks.Add((start,n));p=checked(start+n);
            }
            var rules=new SurveyorNativeRecords(NativeBytes.Slice(_original,blocks[0].Offset,blocks[0].Length));
            if(rules.EndOffset!=blocks[0].Length)throw new NotSupportedException("Unknown rule-container suffix in profile3.");''',
     '''            var blocks=TrainzLab.Engine.NativeProfileDat98.EditablePrefix(_original,3);
            var rules=new SurveyorNativeRecords(NativeBytes.Slice(_original,blocks[0].Offset,blocks[0].Length));
            if(rules.EndOffset!=blocks[0].Length)throw new NotSupportedException("Unknown rule-container suffix in native profile DAT.");''')
edit("NativeVehiclePopulation93.cs", '''    public static IReadOnlyList<(int Offset,int Length)> ProfileBlocks(byte[] profile)
    {
        if(NativeDomainBytes93.U(profile,0)!=3)throw new NotSupportedException("Native edited profile needs the actual profile3 envelope.");
        var result=new List<(int,int)>();int p=4;
        for(int i=0;i<3;i++){int length=NativeDomainBytes93.Extent(profile,p);p=checked(p+4);if(p>profile.Length-length)throw new InvalidDataException("Profile block exceeds its owning DAT extent.");result.Add((p,length));p=checked(p+length);}
        return result;
    }''', '''    public static IReadOnlyList<(int Offset,int Length)> ProfileBlocks(byte[] profile)
        => NativeProfileDat98.EditablePrefix(profile,3);''')
edit("SurveyorProfileJunctions98.cs", '''            if (U(dat,0)!=3) throw new NotSupportedException("Unknown native profile version for junction points.");
            int lengthAt=checked(8+(int)U(dat,4));
            int offset=checked(lengthAt+4),length=checked((int)U(dat,lengthAt));''',
     '''            var (offset,length)=NativeProfileDat98.EditablePrefix(dat,2)[1];''')
