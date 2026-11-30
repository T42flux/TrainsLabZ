namespace TrainzLab.Runtime.Systems;

public static class IndustryStopPolicy
{
    public static bool SupportsStoppedLoad(bool facing,int relation,string trigger,bool stopped)
    {
        if(relation is <-1 or >1)throw new InvalidDataException("Track relation must be -1, 0 or 1.");
        int direction=facing?relation:-relation;
        if(direction==-1&&trigger=="trig3"||direction==1&&trigger=="trig0")return true;
        return stopped&&trigger is "trig0" or "trig1" or "trig2" or "trig3";
    }
}
