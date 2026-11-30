#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend19;

namespace TrainzLab.Engine.Surveyor.Backend20;

public sealed record SurveyorTrainReference20(uint TrainId,int Ordinal,SurveyorNativeCoordinate Position,uint TrackHandle,uint DistanceBits,uint Orientation);
public static class SurveyorTrainReferences20
{
    /// <summary>Continue the already bounded Vehicle11 frame through the
    /// MapObject name and Trackside2 writer4bd058. The two optional floats precede
    /// the actual16BTrackCoordinate. No byte-pattern or nearest-rail join.</summary>
    public static IReadOnlyList<SurveyorTrainReference20> Read(SurveyorTrainLayers19 actualOwner)
        =>ReadFrames(actualOwner.Encode(),actualOwner.Members.Select(m=>(m.TrainId,m.Ordinal,m.LayerOffset,m.BodyOffset,m.BodyLength)));
    public static IReadOnlyList<SurveyorTrainReference20> Read(SurveyorTrainLayers20 actualOwner)
        =>ReadFrames(actualOwner.Encode(),actualOwner.Members.Select(m=>(m.TrainId,m.Ordinal,m.LayerOffset,m.BodyOffset,m.BodyLength)));
    public static IReadOnlyList<SurveyorTrainReference20> Read(SurveyorProfileTrains20 actualOwner)
        =>ReadFrames(actualOwner.Encode(),actualOwner.Members.Select(m=>(m.TrainId,m.Ordinal,m.LayerOffset,m.BodyOffset,m.BodyLength)));
    private static IReadOnlyList<SurveyorTrainReference20> ReadFrames(byte[] bytes,IEnumerable<(uint TrainId,int Ordinal,int LayerOffset,int BodyOffset,int BodyLength)> members)
    {
        var result=new List<SurveyorTrainReference20>();
        foreach(var member in members)
        {
            int end=checked(member.BodyOffset+member.BodyLength),actor=member.LayerOffset-29;
            int name=NativeBytes.Size(NativeBytes.U32(bytes,member.LayerOffset+1),1024*1024),p=checked(member.LayerOffset+5+name);
            void Bound(int at,int n){if(at<member.BodyOffset||n<0||(long)at+n>end)throw new InvalidDataException("Train track reference exceeds its actual vehicle frame.");}
            Bound(p,5);if(NativeBytes.U32(bytes,p)!=2||bytes[p+4]>1)throw new NotSupportedException("Unknown original Trackside base version/flags.");
            bool extra=bytes[p+4]!=0;p+=5;if(extra){Bound(p,8);p+=8;}
            Bound(p,16);if(NativeBytes.U32(bytes,p)!=0)throw new NotSupportedException("Unknown original TrackCoordinate version.");
            uint handle=NativeBytes.U32(bytes,p+4),distance=NativeBytes.U32(bytes,p+8),orientation=NativeBytes.U32(bytes,p+12);
            if(orientation>1||!float.IsFinite(BitConverter.UInt32BitsToSingle(distance)))throw new InvalidDataException("Invalid original train track coordinate.");
            result.Add(new(member.TrainId,member.Ordinal,SurveyorNativeCoordinate.Read(bytes,actor+1),handle,distance,orientation));
        }
        return result;
    }
}
#endif
