using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

internal static class SurveyorTrackWire98
{
    internal static int EmptyLabelEnd(byte[] row,int offset)
    {
        if(row.Length<offset+4)return -1;
        return NativeBytes.U32(row,offset) switch
        {
            0 => offset+4,
            1 when row.Length>offset+4&&row[offset+4]==0 => offset+5,
            _ => -1
        };
    }

    internal static bool PlainWithEmptyLabel(byte[] row) =>
        EmptyLabelEnd(row,45)==row.Length&&NativeBytes.U32(row,4)==0x746b5374&&NativeBytes.U32(row,20)==6;

    internal static bool NewPlainStretch(byte[] row,uint bridgeFlags=0) =>
        PlainWithEmptyLabel(row)&&(NativeBytes.U32(row,40)&~(0x30u|(bridgeFlags&8u)))==0&&
        NativeBytes.U32(row,8)==NativeBytes.U32(row,32)&&NativeBytes.U32(row,12)==NativeBytes.U32(row,36);
}
