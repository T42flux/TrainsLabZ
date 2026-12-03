"""Give the Build 98 Trackside97 regression a repeatable view of admitted rail."""

import argparse
from pathlib import Path


HERE = Path(__file__).resolve().parent
BASE = HERE.parent / "TrainsLabZ/artifacts/build97-20261111/Trackside97.cs"

OLD_SPOTS = '''   var current=Get(editor,"_currentTrack18")!;var links=((IDictionary)Get(current,"Links")!).Keys.Cast<uint>().ToList();
   var spots=new List<Vector2>();
   foreach(uint h in links)
   {
    var args2=new object?[]{(int)h,0f};bool ok=(bool)nativeRoute.GetType().GetMethod("TryLength")!.Invoke(nativeRoute,args2)!;if(!ok)continue;float len=(float)args2[1]!;if(len<20)continue;
    foreach(float f in new[]{.3f,.5f,.7f})
    {var p=(Vector3)nativeRoute.GetType().GetMethod("Position")!.Invoke(nativeRoute,new object[]{new NativeTrackCoordinate((int)h,len*f,true)})!;if(Pixel(p) is{}px)spots.Add(px);}
    if(spots.Count>=6)break;
   }
   Check("track visible on screen",spots.Count>=3,spots.Count);'''

NEW_SPOTS = '''   var current=Get(editor,"_currentTrack18")!;
   var links=((IDictionary)Get(current,"Links")!).Keys.Cast<uint>().OrderBy(handle=>handle);
   var lengthMethod=nativeRoute.GetType().GetMethod("TryLength")!;
   var positionMethod=nativeRoute.GetType().GetMethod("Position")!;
   Vector3 Rail(uint handle,float arc)=>(Vector3)positionMethod.Invoke(nativeRoute,
       new object[]{new NativeTrackCoordinate((int)handle,arc,true)})!;
   var spots=new List<Vector2>();
   uint? chosenRail=null;
   int tried=0;
   foreach(uint handle in links)
   {
    if(Call(editor,"IsTracksideRail98",handle) is not true||
       Call(editor,"TracksideRailAboveLayer98",handle,slot) is not null)continue;
    var lengthArgs=new object?[]{(int)handle,0f};
    if(lengthMethod.Invoke(nativeRoute,lengthArgs) is not true||(float)lengthArgs[1]!<20f)continue;
    float length=(float)lengthArgs[1]!;
    // Use the same camera entry point as the stock Surveyor window fixtures.
    // The default survey view for a route is free to point away from track.
    Call(window,"TeleportCamera",Rail(handle,length*.5f),new Vector3(8,48,30));
    Pump(5);
    camera=Get(window,"_camera")!;
    tried++;
    foreach(float fraction in new[]{.3f,.5f,.7f})
    {
     if(Pixel(Rail(handle,length*fraction)) is not {} pixel)continue;
     // The exact spline centre can fall between the rendered rails. Require
     // a real hit on this span with the same published picker placement uses.
     foreach(var delta in new Vector2[]{new(0,0),new(-2,0),new(2,0),new(0,-2),new(0,2),
             new(-4,0),new(4,0),new(0,-4),new(0,4),new(-2,-2),new(2,2),new(-2,2),new(2,-2)})
     {
      Vector2 sample=pixel+delta;
      if(Call(editor,"TrackPoint97",RayAt(sample),false) is not
          System.Runtime.CompilerServices.ITuple hit||hit[0] is not int pickedHandle||pickedHandle!=(int)handle)continue;
      if(spots.Any(existing=>(existing-sample).LengthSquared<64f))continue;
      spots.Add(sample);
      break;
     }
    }
    if(spots.Count==3){chosenRail=handle;break;}
    spots.Clear();
   }
   Check("track visible on screen",spots.Count==3,new{count=spots.Count,chosenRail,slot,tried});
   if(spots.Count!=3)throw new InvalidOperationException("The fixture did not find three independently pickable world rail points.");
   samples.Add(new{rail=chosenRail,layer=slot,tried,pixels=spots.Select(pixel=>new{pixel.X,pixel.Y}).ToArray()});'''

OLD_PLACE = '''   if(spots.Count>=3)
   {
    var signal=objects.FirstOrDefault(o=>((uint)Get(o,"Tag")!)==0x73674f62)??objects[0];
    var sign=objects.FirstOrDefault(o=>((uint)Get(o,"Tag")!)==0x74734f32)??objects[^1];
    Place(signal,spots[0],"signal");Place(sign,spots[1],"sign");Place(marks.First(m=>Get(m,"Name")as string=="Track mark"||true),spots[2],"track mark");
   }'''

NEW_PLACE = '''   var signal=objects.First(o=>(uint)Get(o,"Tag")! == 0x73674f62);
   var sign=objects.First(o=>(uint)Get(o,"Tag")! == 0x74734f32 &&
       (Get(o,"Name") as string)?.StartsWith("Sign_",StringComparison.Ordinal)==true);
   var trackmark=marks.Single(m=>Equals(Get(m,"Name"),"Track mark"));
   Place(signal,spots[0],"signal");Place(sign,spots[1],"sign");Place(trackmark,spots[2],"track mark");'''


def replace_once(source, old, new):
    if source.count(old) != 1:
        raise ValueError(f"Expected one Trackside97 fixture anchor: {old[:120]}")
    return source.replace(old, new, 1)


def compose(source):
    source = replace_once(source, OLD_SPOTS, NEW_SPOTS)
    source = replace_once(source, OLD_PLACE, NEW_PLACE)
    source = replace_once(source, "after==before+placed.Count,before+\" -> \"+after",
                          "placed.Count==3&&after==before+3,before+\" -> \"+after")
    source = replace_once(source, "kept==after,kept+\" / \"+after",
                          "kept==after&&kept==before+3,kept+\" / \"+after")
    return source


def standalone(source):
    source = compose(source)
    source = replace_once(source, 'Path.Combine(payload,"assets")', 'Path.Combine(payload,"TrainzResources")')
    source = replace_once(source, 'string copies=Path.Combine(output,"state","surveyor","copies");',
                          'string copies=Path.Combine(output,"state","UserData","local","routes","surveyor");')
    source = replace_once(source, 'Call(editor,"FlipTrackside97",a0)', 'Call(editor,"RotateTrackside98",a0)')
    old = '"TracksidePositions97")'
    if source.count(old) != 4:
        raise ValueError("Expected four implicit TracksidePositions97 calls in the base fixture")
    return source.replace(old, '"TracksidePositions97",false)')


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    text = standalone(BASE.read_text(encoding="utf-8-sig"))
    args.output.write_text(text, encoding="utf-8", newline="\n")
