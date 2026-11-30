#if !TRAINZLAB_PLAYER
// GENERATED from original GSL bytes. Do not hand edit.
#nullable enable
using TrainzLab.Engine.GeneratedScript83;
namespace TrainzLab.Engine.GeneratedConsist83;
static partial class Lifted
{
public const string SourceSha256 = "8ca099c8ca3a7374637edf39c626f9f6c7f46ae534ed75f8b35febe0cbb0a9a7";
public static readonly Dictionary<string,string?> Parents = new() { ["Asset"] = "GSObject", ["CheckBoxHandler"] = "GenericBoolHandler", ["ConditionalScenarioBehavior"] = "ScenarioBehavior", ["ConfigAssetHandler"] = "HTMLPropertyHandler", ["ConsistCheckRule"] = "ConditionalScenarioBehavior", ["Constructors"] = "ConstructorsBase", ["ConstructorsBase"] = null, ["GSObject"] = null, ["GameObject"] = "GSObject", ["GenericBoolHandler"] = "ConfigAssetHandler", ["HTMLPropertyGroup"] = "HTMLPropertyHandler", ["HTMLPropertyHandler"] = "GSObject", ["HTMLWindow"] = null, ["Interface"] = null, ["Message"] = null, ["PropertyObject"] = null, ["ScenarioBehavior"] = "TrainzGameObject", ["SpecificVehiclesInfo"] = "HTMLPropertyHandler", ["StringTable"] = "GSObject", ["Train"] = "GameObject", ["TrainFilterInfoStrict"] = "TrainHelperInfo", ["TrainHelperInfo"] = "HTMLPropertyGroup", ["TrainzGameObject"] = "GameObject", ["TrainzScriptBase"] = "TrainzGameObject", ["World"] = "TrainzScriptBase" };
public static readonly Dictionary<string, Dictionary<int,string>> Tables = new() {
["Asset"] = new() { [0] = "$string@GSObject::GetGSClassName()", [31] = "$Soup@Asset::GetSessionRuleData(string)" },
["CheckBoxHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [31] = "$bool@GenericBoolHandler::GetBoolValue()", [36] = "$string@CheckBoxHandler::GetDescriptionHTML()", [37] = "$string@GenericBoolHandler::GetPropertyType(string)" },
["ConditionalScenarioBehavior"] = new() { [0] = "$string@GSObject::GetGSClassName()", [31] = "$void@PropertyObject::SetPropertyValue(string,float)", [36] = "$HTMLPropertyHandler@PropertyObject::GetPropertyHandler()", [37] = "$string@PropertyObject::LibraryCall(string,string[],GSObject[])", [55] = "$string@ScenarioBehavior::GetSessionString(string)" },
["ConfigAssetHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()" },
["ConsistCheckRule"] = new() { [0] = "$string@GSObject::GetGSClassName()", [31] = "$void@PropertyObject::SetPropertyValue(string,float)", [36] = "$HTMLPropertyHandler@PropertyObject::GetPropertyHandler()", [37] = "$string@PropertyObject::LibraryCall(string,string[],GSObject[])", [55] = "$string@ScenarioBehavior::GetSessionString(string)", [60] = "$bool@ConsistCheckRule::GetConditionResult()", [70] = "$bool@ConsistCheckRule::GetConditionResult()" },
["Constructors"] = new() { [0] = "$Soup@ConstructorsBase::NewSoup()" },
["ConstructorsBase"] = new() { [0] = "$Soup@ConstructorsBase::NewSoup()" },
["GSObject"] = new() { [0] = "$string@GSObject::GetGSClassName()" },
["GameObject"] = new() { [0] = "$string@GSObject::GetGSClassName()" },
["GenericBoolHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [31] = "$bool@GenericBoolHandler::GetBoolValue()", [36] = "$string@GenericBoolHandler::GetDescriptionHTML()", [37] = "$string@GenericBoolHandler::GetPropertyType(string)" },
["HTMLPropertyGroup"] = new() { [0] = "$string@GSObject::GetGSClassName()", [31] = "$string[]@HTMLPropertyGroup::GetPropertyElementList(string)", [36] = "$Soup@HTMLPropertyGroup::GetProperties()", [37] = "$void@HTMLPropertyGroup::SetPrefix(string)" },
["HTMLPropertyHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()" },
["HTMLWindow"] = new() { [0] = "$string@HTMLWindow::StartTable(string)", [31] = "$string@HTMLWindow::EndRow()", [36] = "$string@HTMLWindow::MakeCell(string)", [37] = "$string@HTMLWindow::MakeSpacerCell(int)", [55] = "$string@HTMLWindow::CheckBox(string,bool)" },
["Interface"] = new() { [0] = "$void@Interface::Log(string)", [31] = "$bool@Interface::GetDecoupleMode()", [36] = "$bool@Interface::HasUnseenMessages()", [37] = "$bool@Interface::GetInterfaceVisible()" },
["PropertyObject"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)" },
["ScenarioBehavior"] = new() { [0] = "$string@GSObject::GetGSClassName()", [31] = "$void@PropertyObject::SetPropertyValue(string,float)", [36] = "$HTMLPropertyHandler@PropertyObject::GetPropertyHandler()", [37] = "$string@PropertyObject::LibraryCall(string,string[],GSObject[])", [55] = "$string@ScenarioBehavior::GetSessionString(string)" },
["SpecificVehiclesInfo"] = new() { [0] = "$string@GSObject::GetGSClassName()", [31] = "$void@SpecificVehiclesInfo::SetPropertyValue(string,PropertyValue)", [36] = "$bool@SpecificVehiclesInfo::DoesMatchAnd(Train)", [37] = "$bool@SpecificVehiclesInfo::DoesMatchAndExlcude(Train)" },
["StringTable"] = new() { [0] = "$string@GSObject::GetGSClassName()" },
["Train"] = new() { [0] = "$string@GSObject::GetGSClassName()", [31] = "$void@Train::AddVelocity(float)", [36] = "$void@Train::StopTrainGently()", [37] = "$void@Train::SetManualThrottle(int)", [55] = "$void@Train::SetBellState(bool)", [76] = "$void@Train::SetAutopilotTarget(Trackside)" },
["TrainFilterInfoStrict"] = new() { [0] = "$string@GSObject::GetGSClassName()", [31] = "$string[]@HTMLPropertyGroup::GetPropertyElementList(string)", [36] = "$Soup@TrainHelperInfo::GetProperties()", [37] = "$void@HTMLPropertyGroup::SetPrefix(string)", [55] = "$bool@TrainFilterInfoStrict::DoesMatch(Train,bool)" },
["TrainHelperInfo"] = new() { [0] = "$string@GSObject::GetGSClassName()", [31] = "$string[]@HTMLPropertyGroup::GetPropertyElementList(string)", [36] = "$Soup@TrainHelperInfo::GetProperties()", [37] = "$void@HTMLPropertyGroup::SetPrefix(string)" },
["TrainzGameObject"] = new() { [0] = "$string@GSObject::GetGSClassName()" },
["TrainzScriptBase"] = new() { [0] = "$Library@TrainzScriptBase::GetLibrary(KUID)" },
["World"] = new() { [0] = "$Library@TrainzScriptBase::GetLibrary(KUID)", [31] = "$void@World::DeleteTrain(Train)", [36] = "$bool@World::SetCamera(MapObject)", [37] = "$void@World::SetCameraFlags(int)", [55] = "$void@World::SetGoodWeatherFog(float)", [76] = "$Train[]@World::GetTrainList()" },
};
public static Frame Create(string signature, Obj self, params object?[] args) => new(signature, self, args);
public static void Run(Frame f, Host host) { switch(f.Signature) {
case "$bool@TrainFilterInfoStrict::DoesMatch(Train,bool)": E2(f, host); return;
case "$bool@ConsistCheckRule::GetConditionResult()": E5(f, host); return;
default: throw new InvalidOperationException("Untranslated method: " + f.Signature); } }
public static readonly HashSet<string> Signatures = new() { "$bool@TrainFilterInfoStrict::DoesMatch(Train,bool)", "$bool@ConsistCheckRule::GetConditionResult()" };
static void E2(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 4: goto L4;
case 9: goto L9;
case 10: goto L10;
case 11: goto L11;
case 12: goto L12;
case 15: goto L15;
case 18: goto L18;
case 21: goto L21;
case 22: goto L22;
case 23: goto L23;
case 24: goto L24;
case 29: goto L29;
case 32: goto L32;
case 35: goto L35;
case 36: goto L36;
case 39: goto L39;
case 42: goto L42;
case 45: goto L45;
case 46: goto L46;
case 51: goto L51;
case 54: goto L54;
case 59: goto L59;
case 62: goto L62;
case 65: goto L65;
case 70: goto L70;
case 71: goto L71;
case 76: goto L76;
case 77: goto L77;
case 78: goto L78;
case 83: goto L83;
case 86: goto L86;
case 89: goto L89;
case 94: goto L94;
case 95: goto L95;
case 100: goto L100;
case 101: goto L101;
case 102: goto L102;
case 105: goto L105;
case 106: goto L106;
case 107: goto L107;
case 110: goto L110;
case 111: goto L111;
case 116: goto L116;
case 119: goto L119;
case 122: goto L122;
case 127: goto L127;
case 128: goto L128;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(2, 0);
f.Push(f.Local(1));
L3:
host.Hit(2, 3);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L4:
host.Hit(2, 4);
if (!Values.Truth(f.Pop())) goto L11;
L9:
host.Hit(2, 9);
f.Push(0);
L10:
host.Hit(2, 10);
f.Result = f.Pop(); f.Done = true; return;
L11:
host.Hit(2, 11);
f.Push(0);
L12:
host.Hit(2, 12);
f.SetLocal(3, f.Pop());
L15:
host.Hit(2, 15);
f.Push(f.Local(3));
L18:
host.Hit(2, 18);
f.Push(f.Self.Field(11));
L21:
host.Hit(2, 21);
f.Push(Values.Array(f.Pop()).Count);
L22:
host.Hit(2, 22);
f.Subtract();
L23:
host.Hit(2, 23);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L24:
host.Hit(2, 24);
if (!Values.Truth(f.Pop())) goto L116;
L29:
host.Hit(2, 29);
f.Push(f.Self.Field(11));
L32:
host.Hit(2, 32);
f.Push(f.Local(3));
L35:
host.Hit(2, 35);
f.LoadArray();
L36:
host.Hit(2, 36);
f.Cast(host, "SpecificVehiclesInfo");
L39:
host.Hit(2, 39);
f.SetLocal(4, f.Pop());
L42:
host.Hit(2, 42);
f.Push(f.Local(4));
L45:
host.Hit(2, 45);
f.Push(Values.Truth(f.Pop()) ? 1 : 0);
L46:
host.Hit(2, 46);
if (!Values.Truth(f.Pop())) goto L102;
L51:
host.Hit(2, 51);
f.Push(f.Local(2));
L54:
host.Hit(2, 54);
if (!Values.Truth(f.Pop())) goto L83;
L59:
host.Hit(2, 59);
f.Push(f.Local(4));
L62:
host.Hit(2, 62);
f.Push(f.Local(1));
L65:
host.Hit(2, 65);
f.Invoke(host, 1, 37);
L70:
host.Hit(2, 70);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L71:
host.Hit(2, 71);
if (!Values.Truth(f.Pop())) goto L78;
L76:
host.Hit(2, 76);
f.Push(0);
L77:
host.Hit(2, 77);
f.Result = f.Pop(); f.Done = true; return;
L78:
host.Hit(2, 78);
goto L102;
L83:
host.Hit(2, 83);
f.Push(f.Local(4));
L86:
host.Hit(2, 86);
f.Push(f.Local(1));
L89:
host.Hit(2, 89);
f.Invoke(host, 1, 36);
L94:
host.Hit(2, 94);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L95:
host.Hit(2, 95);
if (!Values.Truth(f.Pop())) goto L102;
L100:
host.Hit(2, 100);
f.Push(0);
L101:
host.Hit(2, 101);
f.Result = f.Pop(); f.Done = true; return;
L102:
host.Hit(2, 102);
f.Push(f.Local(3));
L105:
host.Hit(2, 105);
f.Push(f.Peek());
L106:
host.Hit(2, 106);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L107:
host.Hit(2, 107);
f.SetLocal(3, f.Pop());
L110:
host.Hit(2, 110);
f.Pop();
L111:
host.Hit(2, 111);
goto L15;
L116:
host.Hit(2, 116);
f.Push(new ClassValue("Interface"));
L119:
host.Hit(2, 119);
f.Push("# TrainFilterInfoStrict.DoesMatch> Train matchup successfull!");
L122:
host.Hit(2, 122);
f.Invoke(host, 1, 0);
L127:
host.Hit(2, 127);
f.Push(1);
L128:
host.Hit(2, 128);
f.Result = f.Pop(); f.Done = true; return;
}
static void E5(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 8: goto L8;
case 11: goto L11;
case 12: goto L12;
case 15: goto L15;
case 18: goto L18;
case 21: goto L21;
case 22: goto L22;
case 23: goto L23;
case 24: goto L24;
case 29: goto L29;
case 32: goto L32;
case 35: goto L35;
case 38: goto L38;
case 39: goto L39;
case 42: goto L42;
case 47: goto L47;
case 52: goto L52;
case 57: goto L57;
case 60: goto L60;
case 63: goto L63;
case 68: goto L68;
case 69: goto L69;
case 70: goto L70;
case 73: goto L73;
case 74: goto L74;
case 75: goto L75;
case 78: goto L78;
case 79: goto L79;
case 84: goto L84;
case 85: goto L85;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(5, 0);
f.Push(new ClassValue("World"));
L3:
host.Hit(5, 3);
f.Invoke(host, 0, 76);
L8:
host.Hit(5, 8);
f.SetLocal(1, f.Pop());
L11:
host.Hit(5, 11);
f.Push(0);
L12:
host.Hit(5, 12);
f.SetLocal(2, f.Pop());
L15:
host.Hit(5, 15);
f.Push(f.Local(2));
L18:
host.Hit(5, 18);
f.Push(f.Local(1));
L21:
host.Hit(5, 21);
f.Push(Values.Array(f.Pop()).Count);
L22:
host.Hit(5, 22);
f.Subtract();
L23:
host.Hit(5, 23);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L24:
host.Hit(5, 24);
if (!Values.Truth(f.Pop())) goto L84;
L29:
host.Hit(5, 29);
f.Push(f.Self.Field(22));
L32:
host.Hit(5, 32);
f.Push(f.Local(1));
L35:
host.Hit(5, 35);
f.Push(f.Local(2));
L38:
host.Hit(5, 38);
f.LoadArray();
L39:
host.Hit(5, 39);
f.Push(f.Self.Field(21));
L42:
host.Hit(5, 42);
f.Invoke(host, 0, 31);
L47:
host.Hit(5, 47);
f.Invoke(host, 2, 55);
L52:
host.Hit(5, 52);
if (!Values.Truth(f.Pop())) goto L70;
L57:
host.Hit(5, 57);
f.Push(new ClassValue("Interface"));
L60:
host.Hit(5, 60);
f.Push("# ConsistCheckRule.GetConditionResult> Rule complete, filter match for train found!");
L63:
host.Hit(5, 63);
f.Invoke(host, 1, 0);
L68:
host.Hit(5, 68);
f.Push(1);
L69:
host.Hit(5, 69);
f.Result = f.Pop(); f.Done = true; return;
L70:
host.Hit(5, 70);
f.Push(f.Local(2));
L73:
host.Hit(5, 73);
f.Push(f.Peek());
L74:
host.Hit(5, 74);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L75:
host.Hit(5, 75);
f.SetLocal(2, f.Pop());
L78:
host.Hit(5, 78);
f.Pop();
L79:
host.Hit(5, 79);
goto L15;
L84:
host.Hit(5, 84);
f.Push(0);
L85:
host.Hit(5, 85);
f.Result = f.Pop(); f.Done = true; return;
}
}

#endif
