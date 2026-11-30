#if !TRAINZLAB_PLAYER
// GENERATED from original GSL bytes. Do not hand edit.
#nullable enable
using TrainzLab.Engine.GeneratedScript83;
namespace TrainzLab.Engine.GeneratedIndustry83;
static partial class Lifted
{
public const string SourceSha256 = "04abda70501a7eb0a7d41558f1a61256ea25587c760aa1f4498ba5a75653ae70";
public static readonly Dictionary<string,string?> Parents = new() { ["Asset"] = "GSObject", ["BaseIndustry"] = "Industry", ["Buildable"] = "SceneryWithTrack", ["Constructors"] = "ConstructorsBase", ["ConstructorsBase"] = null, ["GSObject"] = null, ["GameObject"] = "GSObject", ["HTMLWindow"] = null, ["IPICProcess"] = null, ["IPICQueue"] = null, ["Industry"] = "Buildable", ["IndustryProductInfoCollection"] = null, ["IndustryProductInfoComplete"] = null, ["IndustryProductInfoProcess"] = null, ["IndustryProductInfoQueues"] = null, ["IndustryProductInfoTracks"] = null, ["IndustryTrainController"] = "GSObject", ["Interface"] = null, ["KUID"] = "GSObject", ["LinkedData"] = null, ["LinkedList"] = null, ["LoadingReport"] = "GSObject", ["MapObject"] = "MeshObject", ["MeshObject"] = "PropertyObject", ["MultipleIndustryNew"] = "BaseIndustry", ["ProductFilter"] = "GSObject", ["ProductQueue"] = "GSObject", ["PropertyObject"] = null, ["Requirement"] = null, ["ResourceRequirement"] = "Requirement", ["SceneryWithTrack"] = "MapObject", ["Soup"] = "GSObject", ["Str"] = null, ["StringTable"] = "GSObject", ["Trackside"] = "MapObject", ["Train"] = "GameObject", ["TrainzGameObject"] = "GameObject", ["TrainzScriptBase"] = "TrainzGameObject", ["Vehicle"] = "Trackside", ["World"] = "TrainzScriptBase" };
public static readonly Dictionary<string, Dictionary<int,string>> Tables = new() {
["Asset"] = new() { [28] = "$bool@Asset::GetIsFaulty()" },
["BaseIndustry"] = new() { [28] = "$string@GameObject::GetName()", [110] = "$float@Buildable::GetBuildingProgress()", [112] = "$void@Buildable::SetBuildingProgress(float)", [158] = "$bool@BaseIndustry::PerformMassStoppedLoad(Vehicle,string)" },
["Buildable"] = new() { [28] = "$string@GameObject::GetName()", [110] = "$float@Buildable::GetBuildingProgress()", [112] = "$void@Buildable::SetBuildingProgress(float)" },
["Constructors"] = new() {  },
["ConstructorsBase"] = new() {  },
["GSObject"] = new() {  },
["GameObject"] = new() {  },
["HTMLWindow"] = new() { [28] = "$string@HTMLWindow::MakeFontColorWhite(string)" },
["IPICProcess"] = new() {  },
["IPICQueue"] = new() {  },
["Industry"] = new() { [28] = "$string@GameObject::GetName()", [110] = "$float@Buildable::GetBuildingProgress()", [112] = "$void@Buildable::SetBuildingProgress(float)" },
["IndustryProductInfoCollection"] = new() { [28] = "$void@IndustryProductInfoCollection::SetProductQueueInitialAmount(BaseIndustry,Asset,ProductQueue,int)" },
["IndustryProductInfoComplete"] = new() {  },
["IndustryProductInfoProcess"] = new() { [28] = "$bool@IndustryProductInfoProcess::GetUiIsExpanded(bool)" },
["IndustryProductInfoQueues"] = new() {  },
["IndustryProductInfoTracks"] = new() {  },
["IndustryTrainController"] = new() {  },
["Interface"] = new() { [28] = "$void@Interface::SetMapView(bool)" },
["KUID"] = new() {  },
["LinkedList"] = new() {  },
["LoadingReport"] = new() {  },
["MapObject"] = new() { [28] = "$string@GameObject::GetName()" },
["MeshObject"] = new() { [28] = "$string@GameObject::GetName()" },
["MultipleIndustryNew"] = new() { [28] = "$string@GameObject::GetName()", [110] = "$float@Buildable::GetBuildingProgress()", [112] = "$void@Buildable::SetBuildingProgress(float)", [158] = "$bool@BaseIndustry::PerformMassStoppedLoad(Vehicle,string)", [159] = "$bool@MultipleIndustryNew::TriggerSupportsStoppedLoad(Vehicle,string)", [201] = "$bool@MultipleIndustryNew::TriggerSupportsStoppedLoad(Vehicle,string)" },
["ProductFilter"] = new() {  },
["ProductQueue"] = new() {  },
["PropertyObject"] = new() {  },
["ResourceRequirement"] = new() {  },
["SceneryWithTrack"] = new() { [28] = "$string@GameObject::GetName()" },
["Soup"] = new() {  },
["Str"] = new() {  },
["StringTable"] = new() {  },
["Trackside"] = new() { [28] = "$string@GameObject::GetName()" },
["Train"] = new() { [28] = "$bool@Train::IsStopped()", [110] = "$Junction@Train::GetAutopilotStopJunction()", [112] = "$Track@Train::GetLastVisitedTrack()", [158] = "$bool@Train::HasTrainBeforeJunction(JunctionBase)" },
["TrainzGameObject"] = new() {  },
["TrainzScriptBase"] = new() {  },
["Vehicle"] = new() { [28] = "$string@GameObject::GetName()", [110] = "$Train@Vehicle::GetMyTrain()", [112] = "$bool@Vehicle::GetFacingRelativeToTrain()", [158] = "$int@Vehicle::GetRelationToTrack(Buildable,string)" },
["World"] = new() { [28] = "$Train@World::CreateTrain(KUID[],string,bool)" },
};
public static Frame Create(string signature, Obj self, params object?[] args) => new(signature, self, args);
public static void Run(Frame f, Host host) { switch(f.Signature) {
case "$bool@MultipleIndustryNew::TriggerSupportsStoppedLoad(Vehicle,string)": E4(f, host); return;
default: throw new InvalidOperationException("Untranslated method: " + f.Signature); } }
public static readonly HashSet<string> Signatures = new() { "$bool@MultipleIndustryNew::TriggerSupportsStoppedLoad(Vehicle,string)" };
static void E4(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 8: goto L8;
case 11: goto L11;
case 14: goto L14;
case 17: goto L17;
case 20: goto L20;
case 23: goto L23;
case 28: goto L28;
case 31: goto L31;
case 34: goto L34;
case 35: goto L35;
case 40: goto L40;
case 43: goto L43;
case 44: goto L44;
case 47: goto L47;
case 50: goto L50;
case 55: goto L55;
case 56: goto L56;
case 57: goto L57;
case 62: goto L62;
case 63: goto L63;
case 66: goto L66;
case 69: goto L69;
case 70: goto L70;
case 71: goto L71;
case 76: goto L76;
case 77: goto L77;
case 78: goto L78;
case 81: goto L81;
case 82: goto L82;
case 83: goto L83;
case 84: goto L84;
case 89: goto L89;
case 90: goto L90;
case 93: goto L93;
case 96: goto L96;
case 97: goto L97;
case 98: goto L98;
case 103: goto L103;
case 104: goto L104;
case 105: goto L105;
case 108: goto L108;
case 111: goto L111;
case 112: goto L112;
case 113: goto L113;
case 118: goto L118;
case 119: goto L119;
case 122: goto L122;
case 125: goto L125;
case 126: goto L126;
case 127: goto L127;
case 132: goto L132;
case 133: goto L133;
case 136: goto L136;
case 139: goto L139;
case 140: goto L140;
case 141: goto L141;
case 146: goto L146;
case 147: goto L147;
case 150: goto L150;
case 153: goto L153;
case 154: goto L154;
case 155: goto L155;
case 160: goto L160;
case 163: goto L163;
case 168: goto L168;
case 173: goto L173;
case 178: goto L178;
case 179: goto L179;
case 180: goto L180;
case 181: goto L181;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(4, 0);
f.Push(f.Local(1));
L3:
host.Hit(4, 3);
f.Invoke(host, 0, 112);
L8:
host.Hit(4, 8);
f.SetLocal(3, f.Pop());
L11:
host.Hit(4, 11);
f.Push(f.Local(1));
L14:
host.Hit(4, 14);
f.Push(f.Local(0));
L17:
host.Hit(4, 17);
f.Cast(host, "Buildable");
L20:
host.Hit(4, 20);
f.Push("out_track0");
L23:
host.Hit(4, 23);
f.Invoke(host, 2, 158);
L28:
host.Hit(4, 28);
f.SetLocal(4, f.Pop());
L31:
host.Hit(4, 31);
f.Push(f.Local(3));
L34:
host.Hit(4, 34);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L35:
host.Hit(4, 35);
if (!Values.Truth(f.Pop())) goto L47;
L40:
host.Hit(4, 40);
f.Push(f.Local(4));
L43:
host.Hit(4, 43);
f.Push(unchecked(-Values.Int(f.Pop())));
L44:
host.Hit(4, 44);
f.SetLocal(4, f.Pop());
L47:
host.Hit(4, 47);
f.Push(f.Local(4));
L50:
host.Hit(4, 50);
f.Push(unchecked((int)4294967295L));
L55:
host.Hit(4, 55);
f.Subtract();
L56:
host.Hit(4, 56);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L57:
host.Hit(4, 57);
if (!Values.Truth(f.Peek())) goto L71;
L62:
host.Hit(4, 62);
f.Pop();
L63:
host.Hit(4, 63);
f.Push(f.Local(2));
L66:
host.Hit(4, 66);
f.Push("trig3");
L69:
host.Hit(4, 69);
f.CompareStrings();
L70:
host.Hit(4, 70);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L71:
host.Hit(4, 71);
if (!Values.Truth(f.Pop())) goto L78;
L76:
host.Hit(4, 76);
f.Push(1);
L77:
host.Hit(4, 77);
f.Result = f.Pop(); f.Done = true; return;
L78:
host.Hit(4, 78);
f.Push(f.Local(4));
L81:
host.Hit(4, 81);
f.Push(1);
L82:
host.Hit(4, 82);
f.Subtract();
L83:
host.Hit(4, 83);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L84:
host.Hit(4, 84);
if (!Values.Truth(f.Peek())) goto L98;
L89:
host.Hit(4, 89);
f.Pop();
L90:
host.Hit(4, 90);
f.Push(f.Local(2));
L93:
host.Hit(4, 93);
f.Push("trig0");
L96:
host.Hit(4, 96);
f.CompareStrings();
L97:
host.Hit(4, 97);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L98:
host.Hit(4, 98);
if (!Values.Truth(f.Pop())) goto L105;
L103:
host.Hit(4, 103);
f.Push(1);
L104:
host.Hit(4, 104);
f.Result = f.Pop(); f.Done = true; return;
L105:
host.Hit(4, 105);
f.Push(f.Local(2));
L108:
host.Hit(4, 108);
f.Push("trig0");
L111:
host.Hit(4, 111);
f.CompareStrings();
L112:
host.Hit(4, 112);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L113:
host.Hit(4, 113);
if (Values.Truth(f.Peek())) goto L127;
L118:
host.Hit(4, 118);
f.Pop();
L119:
host.Hit(4, 119);
f.Push(f.Local(2));
L122:
host.Hit(4, 122);
f.Push("trig1");
L125:
host.Hit(4, 125);
f.CompareStrings();
L126:
host.Hit(4, 126);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L127:
host.Hit(4, 127);
if (Values.Truth(f.Peek())) goto L141;
L132:
host.Hit(4, 132);
f.Pop();
L133:
host.Hit(4, 133);
f.Push(f.Local(2));
L136:
host.Hit(4, 136);
f.Push("trig2");
L139:
host.Hit(4, 139);
f.CompareStrings();
L140:
host.Hit(4, 140);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L141:
host.Hit(4, 141);
if (Values.Truth(f.Peek())) goto L155;
L146:
host.Hit(4, 146);
f.Pop();
L147:
host.Hit(4, 147);
f.Push(f.Local(2));
L150:
host.Hit(4, 150);
f.Push("trig3");
L153:
host.Hit(4, 153);
f.CompareStrings();
L154:
host.Hit(4, 154);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L155:
host.Hit(4, 155);
if (!Values.Truth(f.Pop())) goto L180;
L160:
host.Hit(4, 160);
f.Push(f.Local(1));
L163:
host.Hit(4, 163);
f.Invoke(host, 0, 110);
L168:
host.Hit(4, 168);
f.Invoke(host, 0, 28);
L173:
host.Hit(4, 173);
if (!Values.Truth(f.Pop())) goto L180;
L178:
host.Hit(4, 178);
f.Push(1);
L179:
host.Hit(4, 179);
f.Result = f.Pop(); f.Done = true; return;
L180:
host.Hit(4, 180);
f.Push(0);
L181:
host.Hit(4, 181);
f.Result = f.Pop(); f.Done = true; return;
}
}

#endif
