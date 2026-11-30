#if !TRAINZLAB_PLAYER
// GENERATED from original GSL bytes. Do not hand edit.
#nullable enable
using TrainzLab.Engine.GeneratedScript83;
namespace TrainzLab.Engine.GeneratedTrainHelper83;
static partial class Lifted
{
public const string SourceSha256 = "3b2038eefece34cc7512707d5c701217c4d494f4538d3cff85a61afbb7982422";
public static readonly Dictionary<string,string?> Parents = new() { ["Asset"] = "GSObject", ["BrowserInterface"] = null, ["Constructors"] = "ConstructorsBase", ["ConstructorsBase"] = null, ["DriverCharacter"] = "ModuleScript", ["DriversInfo"] = "SpecificVehiclesInfo", ["GSObject"] = null, ["GameObject"] = "GSObject", ["HTMLPropertyGroup"] = "HTMLPropertyHandler", ["HTMLPropertyHandler"] = "GSObject", ["HTMLWindow"] = null, ["Interface"] = null, ["KUID"] = "GSObject", ["MapObject"] = "MeshObject", ["MeshObject"] = "PropertyObject", ["ModuleScript"] = "TrainzGameObject", ["PropertyObject"] = null, ["PropertyValue"] = null, ["Soup"] = "GSObject", ["SpecificVehiclesInfo"] = "HTMLPropertyHandler", ["Str"] = null, ["StringTable"] = "GSObject", ["Trackside"] = "MapObject", ["Train"] = "GameObject", ["TrainHelperInfo"] = "HTMLPropertyGroup", ["TrainUtil"] = null, ["TrainzGameObject"] = "GameObject", ["TrainzScriptBase"] = "TrainzGameObject", ["Vehicle"] = "Trackside", ["VehicleTypesInfo"] = "SpecificVehiclesInfo", ["World"] = "TrainzScriptBase" };
public static readonly Dictionary<string, Dictionary<int,string>> Tables = new() {
["Asset"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@Asset::GetCreatorName()", [12] = "$StringTable@Asset::GetStringTable()", [13] = "$Soup@Asset::GetConfigSoup()", [15] = "$string@Asset::GetName()", [28] = "$bool@Asset::GetIsFaulty()", [31] = "$Soup@Asset::GetSessionRuleData(string)" },
["BrowserInterface"] = new() { [0] = "$Browser@BrowserInterface::CreateBrowser()", [3] = "$void@BrowserInterface::FadeScreen(GameObject,float,float,float,float,float)" },
["Constructors"] = new() { [0] = "$Soup@ConstructorsBase::NewSoup()", [3] = "$ProductFilter@Constructors::NewProductFilter()" },
["ConstructorsBase"] = new() { [0] = "$Soup@ConstructorsBase::NewSoup()" },
["DriverCharacter"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [12] = "$void@DriverCharacter::Init(Asset)", [13] = "$Asset@TrainzGameObject::GetAsset()", [15] = "$SecurityToken@TrainzGameObject::IssueSecurityToken(SecurityToken,KUID,string[])", [28] = "$void@DriverCharacter::DriverIssueSchedule()", [31] = "$void@DriverCharacter::SetDriverCommands(DriverCommands)", [35] = "$string@DriverCharacter::GetOwnerPlayer()", [40] = "$void@DriverCharacter::SetTrain(Train,bool)" },
["DriversInfo"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [12] = "$string@HTMLPropertyHandler::GetPropertyValue(string)", [13] = "$void@SpecificVehiclesInfo::SetPropertyValue(string,PropertyValue)", [15] = "$void@HTMLPropertyHandler::SetPropertyAttribute(string,string,PropertyValue)", [28] = "$string@SpecificVehiclesInfo::GetPropertyName(string)", [31] = "$void@SpecificVehiclesInfo::SetPropertyValue(string,PropertyValue)", [35] = "$bool@DriversInfo::DoesMatch(Train)", [36] = "$bool@DriversInfo::DoesMatchAnd(Train)", [37] = "$bool@DriversInfo::DoesMatchAndExlcude(Train)", [40] = "$bool@DriversInfo::DoesMatch(Train)", [41] = "$bool@DriversInfo::DoesMatchAnd(Train)", [42] = "$bool@DriversInfo::DoesMatchAndExlcude(Train)" },
["GSObject"] = new() { [0] = "$string@GSObject::GetGSClassName()" },
["GameObject"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)" },
["HTMLPropertyGroup"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [12] = "$string@HTMLPropertyGroup::GetPropertyValue(string)", [13] = "$void@HTMLPropertyGroup::SetPropertyValue(string,PropertyValue)", [15] = "$void@HTMLPropertyGroup::SetPropertyAttribute(string,string,PropertyValue)", [28] = "$string@HTMLPropertyGroup::GetPropertyType(string)", [31] = "$string[]@HTMLPropertyGroup::GetPropertyElementList(string)", [35] = "$void@HTMLPropertyGroup::SetProperties(Soup)" },
["HTMLPropertyHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [12] = "$string@HTMLPropertyHandler::GetPropertyValue(string)", [13] = "$void@HTMLPropertyHandler::SetPropertyValue(string,PropertyValue)", [15] = "$void@HTMLPropertyHandler::SetPropertyAttribute(string,string,PropertyValue)" },
["HTMLWindow"] = new() { [0] = "$string@HTMLWindow::StartTable(string)", [3] = "$string@HTMLWindow::StartLink(string,string,string)", [12] = "$string@HTMLWindow::MakeImage(string,bool,int,int)", [13] = "$string@HTMLWindow::MakeImage(string)", [15] = "$string@HTMLWindow::MakeImage(string,bool,int)", [28] = "$string@HTMLWindow::MakeFontColorWhite(string)", [31] = "$string@HTMLWindow::EndRow()", [35] = "$string@HTMLWindow::MakeCell(string,string)", [40] = "$string@HTMLWindow::MakeTable(string,string)" },
["Interface"] = new() { [0] = "$void@Interface::Log(string)", [3] = "$void@Interface::HighlightButtonBarElement(int,bool)", [12] = "$void@Interface::LogResult(string)", [13] = "$void@Interface::ResetResults()", [15] = "$int@Interface::GetDisplayHeight()", [28] = "$void@Interface::SetMapView(bool)", [31] = "$bool@Interface::GetDecoupleMode()", [35] = "$bool@Interface::GetMessageWindowVisible()", [40] = "$void@Interface::SetElementProperty(string,string,string)" },
["KUID"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@KUID::GetLogString()" },
["MapObject"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)", [12] = "$void@PropertyObject::SetPropertyValue(string,int)", [13] = "$void@PropertyObject::LinkPropertyValue(string)", [15] = "$void@PropertyObject::SetPropertyHandler(HTMLPropertyHandler)", [28] = "$string@GameObject::GetName()", [31] = "$Asset@TrainzGameObject::GetAsset()", [35] = "$bool@TrainzGameObject::Validate(SecurityToken,TrainzGameObject,string)", [40] = "$bool@MeshObject::HasMesh(string)", [88] = "$void@MapObject::SetPFXEmitterEmitParticles(int,int,float)" },
["MeshObject"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)", [12] = "$void@PropertyObject::SetPropertyValue(string,int)", [13] = "$void@PropertyObject::LinkPropertyValue(string)", [15] = "$void@PropertyObject::SetPropertyHandler(HTMLPropertyHandler)", [28] = "$string@GameObject::GetName()", [31] = "$Asset@TrainzGameObject::GetAsset()", [35] = "$bool@TrainzGameObject::Validate(SecurityToken,TrainzGameObject,string)", [40] = "$bool@MeshObject::HasMesh(string)" },
["ModuleScript"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [12] = "$void@TrainzGameObject::Init(Asset)", [13] = "$Asset@TrainzGameObject::GetAsset()", [15] = "$SecurityToken@TrainzGameObject::IssueSecurityToken(SecurityToken,KUID,string[])" },
["PropertyObject"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)", [12] = "$void@PropertyObject::SetPropertyValue(string,int)", [13] = "$void@PropertyObject::LinkPropertyValue(string)", [15] = "$void@PropertyObject::SetPropertyHandler(HTMLPropertyHandler)" },
["PropertyValue"] = new() { [0] = "$int@PropertyValue::GetType()", [3] = "$string@PropertyValue::AsString()" },
["Soup"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$Soup@Soup::GetNamedSoup(string)", [12] = "$void@Soup::RemoveNamedTag(string)", [13] = "$void@Soup::SetNamedTag(string,string)", [15] = "$void@Soup::SetNamedTag(string,int)" },
["SpecificVehiclesInfo"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [12] = "$string@HTMLPropertyHandler::GetPropertyValue(string)", [13] = "$void@SpecificVehiclesInfo::SetPropertyValue(string,PropertyValue)", [15] = "$void@HTMLPropertyHandler::SetPropertyAttribute(string,string,PropertyValue)", [28] = "$string@SpecificVehiclesInfo::GetPropertyName(string)", [31] = "$void@SpecificVehiclesInfo::SetPropertyValue(string,PropertyValue)", [35] = "$bool@SpecificVehiclesInfo::DoesMatch(Train)", [36] = "$bool@SpecificVehiclesInfo::DoesMatchAnd(Train)", [37] = "$bool@SpecificVehiclesInfo::DoesMatchAndExlcude(Train)" },
["Str"] = new() { [0] = "$void@Str::TrimLeft(string,string)", [3] = "$void@Str::Right(string,int)", [12] = "$string@Str::UnpackString(string)", [13] = "$string@Str::CloneString(string)" },
["StringTable"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$void@StringTable::SetParam(int,string)", [12] = "$string@StringTable::GetString7(string,string,string,string,string,string,string,string)", [13] = "$string@StringTable::GetString8(string,string,string,string,string,string,string,string,string)", [15] = "$string@StringTable::GetString10(string,string,string,string,string,string,string,string,string,string,string)" },
["Trackside"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)", [12] = "$void@PropertyObject::SetPropertyValue(string,int)", [13] = "$void@PropertyObject::LinkPropertyValue(string)", [15] = "$void@PropertyObject::SetPropertyHandler(HTMLPropertyHandler)", [28] = "$string@GameObject::GetName()", [31] = "$Asset@TrainzGameObject::GetAsset()", [35] = "$bool@TrainzGameObject::Validate(SecurityToken,TrainzGameObject,string)", [40] = "$bool@MeshObject::HasMesh(string)", [88] = "$void@MapObject::SetPFXEmitterEmitParticles(int,int,float)" },
["Train"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [12] = "$Vehicle[]@Train::GetVehicles()", [13] = "$Locomotive@Train::GetFrontmostLocomotive()", [15] = "$void@Train::SetAutopilotMode(int)", [28] = "$bool@Train::IsStopped()", [31] = "$void@Train::AddVelocity(float)", [35] = "$void@Train::SetHandBrake(bool)", [40] = "$void@Train::SetTrainBrakes(float)", [88] = "$DriverCharacter@Train::GetActiveDriver()" },
["TrainHelperInfo"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [12] = "$string@HTMLPropertyGroup::GetPropertyValue(string)", [13] = "$void@TrainHelperInfo::SetPropertyValue(string,PropertyValue)", [15] = "$void@HTMLPropertyGroup::SetPropertyAttribute(string,string,PropertyValue)", [28] = "$string@TrainHelperInfo::GetPropertyType(string)", [31] = "$string[]@HTMLPropertyGroup::GetPropertyElementList(string)", [35] = "$void@TrainHelperInfo::SetProperties(Soup)", [40] = "$bool@TrainHelperInfo::DoesMatch(Train)" },
["TrainUtil"] = new() { [0] = "$string@TrainUtil::StrSubst(string,string,string)", [3] = "$bool@TrainUtil::AlreadyThereStr(string[],string)", [12] = "$bool@TrainUtil::IsTrainInTrigger(GameObject,Train,Trigger)", [13] = "$bool@TrainUtil::IsPartTrainInTrigger(GameObject,Train,Trigger)", [15] = "$void@TrainUtil::RunTurnTable(GameObject,Train,string)" },
["TrainzGameObject"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [12] = "$void@TrainzGameObject::Init(Asset)", [13] = "$Asset@TrainzGameObject::GetAsset()", [15] = "$SecurityToken@TrainzGameObject::IssueSecurityToken(SecurityToken,KUID,string[])" },
["TrainzScriptBase"] = new() { [0] = "$Library@TrainzScriptBase::GetLibrary(KUID)", [3] = "$Asset[]@TrainzScriptBase::GetAssetList(string,string)", [12] = "$int@TrainzScriptBase::GetSystemMinute()", [13] = "$int@TrainzScriptBase::GetSystemSecond()", [15] = "$bool@TrainzScriptBase::DoesInstallationProvideRight(int)" },
["Vehicle"] = new() { [0] = "$void@Vehicle::SetProperties(Soup)", [3] = "$string[]@Vehicle::GetPropertyElementList(string)", [12] = "$void@Vehicle::SetPropertyValue(string,int)", [13] = "$void@Vehicle::LinkPropertyValue(string)", [15] = "$void@PropertyObject::SetPropertyHandler(HTMLPropertyHandler)", [28] = "$string@GameObject::GetName()", [31] = "$Asset@TrainzGameObject::GetAsset()", [35] = "$bool@TrainzGameObject::Validate(SecurityToken,TrainzGameObject,string)", [40] = "$bool@MeshObject::HasMesh(string)", [88] = "$void@MapObject::SetPFXEmitterEmitParticles(int,int,float)" },
["VehicleTypesInfo"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [12] = "$string@HTMLPropertyHandler::GetPropertyValue(string)", [13] = "$void@SpecificVehiclesInfo::SetPropertyValue(string,PropertyValue)", [15] = "$void@HTMLPropertyHandler::SetPropertyAttribute(string,string,PropertyValue)", [28] = "$string@SpecificVehiclesInfo::GetPropertyName(string)", [31] = "$void@SpecificVehiclesInfo::SetPropertyValue(string,PropertyValue)", [35] = "$bool@VehicleTypesInfo::DoesMatch(Train)", [36] = "$bool@VehicleTypesInfo::DoesMatchAnd(Train)", [37] = "$bool@VehicleTypesInfo::DoesMatchAndExlcude(Train)", [40] = "$string[]@VehicleTypesInfo::GetPropertyElementList(string)", [41] = "$bool@VehicleTypesInfo::DoesMatch(Train)", [42] = "$bool@VehicleTypesInfo::DoesMatchAnd(Train)", [43] = "$bool@VehicleTypesInfo::DoesMatchAndExlcude(Train)" },
["World"] = new() { [0] = "$Library@TrainzScriptBase::GetLibrary(KUID)", [3] = "$Asset[]@TrainzScriptBase::GetAssetList(string,string)", [12] = "$int@TrainzScriptBase::GetSystemMinute()", [13] = "$int@TrainzScriptBase::GetSystemSecond()", [15] = "$bool@TrainzScriptBase::DoesInstallationProvideRight(int)", [28] = "$Train@World::CreateTrain(KUID[],string,bool)", [31] = "$void@World::DeleteTrain(Train)", [35] = "$void@World::SetCamera(Junction)", [40] = "$int@World::GetCameraMode()", [88] = "$DriverCommand@World::FindDriverCommand(Asset)" },
};
public static Frame Create(string signature, Obj self, params object?[] args) => new(signature, self, args);
public static void Run(Frame f, Host host) { switch(f.Signature) {
case "$bool@SpecificVehiclesInfo::DoesMatch(Train)": E13(f, host); return;
case "$bool@SpecificVehiclesInfo::DoesMatchAnd(Train)": E14(f, host); return;
case "$bool@SpecificVehiclesInfo::DoesMatchAndExlcude(Train)": E15(f, host); return;
case "$bool@VehicleTypesInfo::DoesMatch(Train)": E19(f, host); return;
case "$bool@VehicleTypesInfo::DoesMatchAnd(Train)": E20(f, host); return;
case "$bool@VehicleTypesInfo::DoesMatchAndExlcude(Train)": E21(f, host); return;
case "$bool@DriversInfo::DoesMatch(Train)": E24(f, host); return;
case "$bool@DriversInfo::DoesMatchAnd(Train)": E25(f, host); return;
case "$bool@DriversInfo::DoesMatchAndExlcude(Train)": E26(f, host); return;
case "$bool@TrainHelperInfo::DoesMatch(Train)": E37(f, host); return;
default: throw new InvalidOperationException("Untranslated method: " + f.Signature); } }
public static readonly HashSet<string> Signatures = new() { "$bool@SpecificVehiclesInfo::DoesMatch(Train)", "$bool@SpecificVehiclesInfo::DoesMatchAnd(Train)", "$bool@SpecificVehiclesInfo::DoesMatchAndExlcude(Train)", "$bool@VehicleTypesInfo::DoesMatch(Train)", "$bool@VehicleTypesInfo::DoesMatchAnd(Train)", "$bool@VehicleTypesInfo::DoesMatchAndExlcude(Train)", "$bool@DriversInfo::DoesMatch(Train)", "$bool@DriversInfo::DoesMatchAnd(Train)", "$bool@DriversInfo::DoesMatchAndExlcude(Train)", "$bool@TrainHelperInfo::DoesMatch(Train)" };
static void E13(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 4: goto L4;
case 5: goto L5;
case 6: goto L6;
case 7: goto L7;
case 12: goto L12;
case 13: goto L13;
case 14: goto L14;
case 17: goto L17;
case 18: goto L18;
case 23: goto L23;
case 26: goto L26;
case 31: goto L31;
case 34: goto L34;
case 35: goto L35;
case 38: goto L38;
case 39: goto L39;
case 42: goto L42;
case 43: goto L43;
case 46: goto L46;
case 49: goto L49;
case 52: goto L52;
case 53: goto L53;
case 54: goto L54;
case 55: goto L55;
case 60: goto L60;
case 63: goto L63;
case 66: goto L66;
case 69: goto L69;
case 72: goto L72;
case 73: goto L73;
case 78: goto L78;
case 83: goto L83;
case 88: goto L88;
case 89: goto L89;
case 92: goto L92;
case 97: goto L97;
case 98: goto L98;
case 101: goto L101;
case 104: goto L104;
case 105: goto L105;
case 106: goto L106;
case 109: goto L109;
case 110: goto L110;
case 115: goto L115;
case 118: goto L118;
case 119: goto L119;
case 124: goto L124;
case 125: goto L125;
case 126: goto L126;
case 131: goto L131;
case 134: goto L134;
case 139: goto L139;
case 140: goto L140;
case 141: goto L141;
case 142: goto L142;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(13, 0);
f.Push(f.Self.Field(8));
L3:
host.Hit(13, 3);
f.Push(Values.Array(f.Pop()).Count);
L4:
host.Hit(13, 4);
f.Push(0);
L5:
host.Hit(13, 5);
f.Subtract();
L6:
host.Hit(13, 6);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L7:
host.Hit(13, 7);
if (!Values.Truth(f.Pop())) goto L14;
L12:
host.Hit(13, 12);
f.Push(1);
L13:
host.Hit(13, 13);
f.Result = f.Pop(); f.Done = true; return;
L14:
host.Hit(13, 14);
f.Push(f.Local(1));
L17:
host.Hit(13, 17);
f.Push(Values.Truth(f.Pop()) ? 1 : 0);
L18:
host.Hit(13, 18);
if (!Values.Truth(f.Pop())) goto L141;
L23:
host.Hit(13, 23);
f.Push(f.Local(1));
L26:
host.Hit(13, 26);
f.Invoke(host, 0, 12);
L31:
host.Hit(13, 31);
f.SetLocal(2, f.Pop());
L34:
host.Hit(13, 34);
f.Push(0);
L35:
host.Hit(13, 35);
f.SetLocal(3, f.Pop());
L38:
host.Hit(13, 38);
f.Push(0);
L39:
host.Hit(13, 39);
f.SetLocal(4, f.Pop());
L42:
host.Hit(13, 42);
f.Push(0);
L43:
host.Hit(13, 43);
f.SetLocal(5, f.Pop());
L46:
host.Hit(13, 46);
f.Push(f.Local(5));
L49:
host.Hit(13, 49);
f.Push(f.Local(2));
L52:
host.Hit(13, 52);
f.Push(Values.Array(f.Pop()).Count);
L53:
host.Hit(13, 53);
f.Subtract();
L54:
host.Hit(13, 54);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L55:
host.Hit(13, 55);
if (!Values.Truth(f.Pop())) goto L115;
L60:
host.Hit(13, 60);
f.Push(new ClassValue("TrainUtil"));
L63:
host.Hit(13, 63);
f.Push(f.Self.Field(8));
L66:
host.Hit(13, 66);
f.Push(f.Local(2));
L69:
host.Hit(13, 69);
f.Push(f.Local(5));
L72:
host.Hit(13, 72);
f.LoadArray();
L73:
host.Hit(13, 73);
f.Invoke(host, 0, 28);
L78:
host.Hit(13, 78);
f.Invoke(host, 2, 3);
L83:
host.Hit(13, 83);
if (!Values.Truth(f.Pop())) goto L97;
L88:
host.Hit(13, 88);
f.Push(1);
L89:
host.Hit(13, 89);
f.SetLocal(3, f.Pop());
L92:
host.Hit(13, 92);
goto L101;
L97:
host.Hit(13, 97);
f.Push(1);
L98:
host.Hit(13, 98);
f.SetLocal(4, f.Pop());
L101:
host.Hit(13, 101);
f.Push(f.Local(5));
L104:
host.Hit(13, 104);
f.Push(f.Peek());
L105:
host.Hit(13, 105);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L106:
host.Hit(13, 106);
f.SetLocal(5, f.Pop());
L109:
host.Hit(13, 109);
f.Pop();
L110:
host.Hit(13, 110);
goto L46;
L115:
host.Hit(13, 115);
f.Push(f.Local(4));
L118:
host.Hit(13, 118);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L119:
host.Hit(13, 119);
if (!Values.Truth(f.Pop())) goto L131;
L124:
host.Hit(13, 124);
f.Push(1);
L125:
host.Hit(13, 125);
f.Result = f.Pop(); f.Done = true; return;
L126:
host.Hit(13, 126);
goto L141;
L131:
host.Hit(13, 131);
f.Push(f.Local(3));
L134:
host.Hit(13, 134);
if (!Values.Truth(f.Pop())) goto L141;
L139:
host.Hit(13, 139);
f.Push(1);
L140:
host.Hit(13, 140);
f.Result = f.Pop(); f.Done = true; return;
L141:
host.Hit(13, 141);
f.Push(0);
L142:
host.Hit(13, 142);
f.Result = f.Pop(); f.Done = true; return;
}
static void E14(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 8: goto L8;
case 11: goto L11;
case 12: goto L12;
case 13: goto L13;
case 16: goto L16;
case 17: goto L17;
case 20: goto L20;
case 23: goto L23;
case 26: goto L26;
case 27: goto L27;
case 28: goto L28;
case 29: goto L29;
case 34: goto L34;
case 37: goto L37;
case 40: goto L40;
case 43: goto L43;
case 46: goto L46;
case 47: goto L47;
case 52: goto L52;
case 53: goto L53;
case 54: goto L54;
case 57: goto L57;
case 58: goto L58;
case 59: goto L59;
case 62: goto L62;
case 63: goto L63;
case 68: goto L68;
case 69: goto L69;
case 72: goto L72;
case 75: goto L75;
case 78: goto L78;
case 79: goto L79;
case 80: goto L80;
case 81: goto L81;
case 86: goto L86;
case 89: goto L89;
case 92: goto L92;
case 95: goto L95;
case 98: goto L98;
case 99: goto L99;
case 104: goto L104;
case 105: goto L105;
case 110: goto L110;
case 111: goto L111;
case 112: goto L112;
case 115: goto L115;
case 116: goto L116;
case 117: goto L117;
case 120: goto L120;
case 121: goto L121;
case 126: goto L126;
case 129: goto L129;
case 132: goto L132;
case 137: goto L137;
case 138: goto L138;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(14, 0);
f.Push(f.Local(1));
L3:
host.Hit(14, 3);
f.Invoke(host, 0, 12);
L8:
host.Hit(14, 8);
f.SetLocal(2, f.Pop());
L11:
host.Hit(14, 11);
f.Push(0);
L12:
host.Hit(14, 12);
f.NewArray();
L13:
host.Hit(14, 13);
f.SetLocal(3, f.Pop());
L16:
host.Hit(14, 16);
f.Push(0);
L17:
host.Hit(14, 17);
f.SetLocal(4, f.Pop());
L20:
host.Hit(14, 20);
f.Push(f.Local(4));
L23:
host.Hit(14, 23);
f.Push(f.Local(2));
L26:
host.Hit(14, 26);
f.Push(Values.Array(f.Pop()).Count);
L27:
host.Hit(14, 27);
f.Subtract();
L28:
host.Hit(14, 28);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L29:
host.Hit(14, 29);
if (!Values.Truth(f.Pop())) goto L68;
L34:
host.Hit(14, 34);
f.Push(f.Local(3));
L37:
host.Hit(14, 37);
f.Push(f.Local(4));
L40:
host.Hit(14, 40);
f.Push(f.Local(2));
L43:
host.Hit(14, 43);
f.Push(f.Local(4));
L46:
host.Hit(14, 46);
f.LoadArray();
L47:
host.Hit(14, 47);
f.Invoke(host, 0, 28);
L52:
host.Hit(14, 52);
f.ReferenceCast();
L53:
host.Hit(14, 53);
f.StoreArray();
L54:
host.Hit(14, 54);
f.Push(f.Local(4));
L57:
host.Hit(14, 57);
f.Push(f.Peek());
L58:
host.Hit(14, 58);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L59:
host.Hit(14, 59);
f.SetLocal(4, f.Pop());
L62:
host.Hit(14, 62);
f.Pop();
L63:
host.Hit(14, 63);
goto L20;
L68:
host.Hit(14, 68);
f.Push(0);
L69:
host.Hit(14, 69);
f.SetLocal(4, f.Pop());
L72:
host.Hit(14, 72);
f.Push(f.Local(4));
L75:
host.Hit(14, 75);
f.Push(f.Self.Field(8));
L78:
host.Hit(14, 78);
f.Push(Values.Array(f.Pop()).Count);
L79:
host.Hit(14, 79);
f.Subtract();
L80:
host.Hit(14, 80);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L81:
host.Hit(14, 81);
if (!Values.Truth(f.Pop())) goto L126;
L86:
host.Hit(14, 86);
f.Push(new ClassValue("TrainUtil"));
L89:
host.Hit(14, 89);
f.Push(f.Local(3));
L92:
host.Hit(14, 92);
f.Push(f.Self.Field(8));
L95:
host.Hit(14, 95);
f.Push(f.Local(4));
L98:
host.Hit(14, 98);
f.LoadArray();
L99:
host.Hit(14, 99);
f.Invoke(host, 2, 3);
L104:
host.Hit(14, 104);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L105:
host.Hit(14, 105);
if (!Values.Truth(f.Pop())) goto L112;
L110:
host.Hit(14, 110);
f.Push(0);
L111:
host.Hit(14, 111);
f.Result = f.Pop(); f.Done = true; return;
L112:
host.Hit(14, 112);
f.Push(f.Local(4));
L115:
host.Hit(14, 115);
f.Push(f.Peek());
L116:
host.Hit(14, 116);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L117:
host.Hit(14, 117);
f.SetLocal(4, f.Pop());
L120:
host.Hit(14, 120);
f.Pop();
L121:
host.Hit(14, 121);
goto L72;
L126:
host.Hit(14, 126);
f.Push(new ClassValue("Interface"));
L129:
host.Hit(14, 129);
f.Push("##--> SpecificVehiclesInfo.DoesMatchAnd> Consist match found!");
L132:
host.Hit(14, 132);
f.Invoke(host, 1, 0);
L137:
host.Hit(14, 137);
f.Push(1);
L138:
host.Hit(14, 138);
f.Result = f.Pop(); f.Done = true; return;
}
static void E15(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 8: goto L8;
case 11: goto L11;
case 14: goto L14;
case 15: goto L15;
case 18: goto L18;
case 19: goto L19;
case 20: goto L20;
case 21: goto L21;
case 26: goto L26;
case 27: goto L27;
case 28: goto L28;
case 29: goto L29;
case 30: goto L30;
case 33: goto L33;
case 34: goto L34;
case 37: goto L37;
case 40: goto L40;
case 43: goto L43;
case 44: goto L44;
case 45: goto L45;
case 46: goto L46;
case 51: goto L51;
case 54: goto L54;
case 57: goto L57;
case 60: goto L60;
case 63: goto L63;
case 64: goto L64;
case 69: goto L69;
case 70: goto L70;
case 71: goto L71;
case 74: goto L74;
case 75: goto L75;
case 76: goto L76;
case 79: goto L79;
case 80: goto L80;
case 85: goto L85;
case 86: goto L86;
case 89: goto L89;
case 92: goto L92;
case 95: goto L95;
case 96: goto L96;
case 97: goto L97;
case 98: goto L98;
case 103: goto L103;
case 106: goto L106;
case 109: goto L109;
case 112: goto L112;
case 115: goto L115;
case 116: goto L116;
case 121: goto L121;
case 122: goto L122;
case 127: goto L127;
case 128: goto L128;
case 129: goto L129;
case 132: goto L132;
case 133: goto L133;
case 134: goto L134;
case 137: goto L137;
case 138: goto L138;
case 143: goto L143;
case 144: goto L144;
case 147: goto L147;
case 150: goto L150;
case 153: goto L153;
case 154: goto L154;
case 155: goto L155;
case 156: goto L156;
case 161: goto L161;
case 164: goto L164;
case 167: goto L167;
case 170: goto L170;
case 173: goto L173;
case 174: goto L174;
case 179: goto L179;
case 180: goto L180;
case 185: goto L185;
case 186: goto L186;
case 187: goto L187;
case 190: goto L190;
case 191: goto L191;
case 192: goto L192;
case 195: goto L195;
case 196: goto L196;
case 201: goto L201;
case 204: goto L204;
case 207: goto L207;
case 212: goto L212;
case 213: goto L213;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(15, 0);
f.Push(f.Local(1));
L3:
host.Hit(15, 3);
f.Invoke(host, 0, 12);
L8:
host.Hit(15, 8);
f.SetLocal(2, f.Pop());
L11:
host.Hit(15, 11);
f.Push(f.Local(2));
L14:
host.Hit(15, 14);
f.Push(Values.Array(f.Pop()).Count);
L15:
host.Hit(15, 15);
f.Push(f.Self.Field(8));
L18:
host.Hit(15, 18);
f.Push(Values.Array(f.Pop()).Count);
L19:
host.Hit(15, 19);
f.Subtract();
L20:
host.Hit(15, 20);
f.Push(Values.Truth(f.Pop()) ? 1 : 0);
L21:
host.Hit(15, 21);
if (!Values.Truth(f.Pop())) goto L28;
L26:
host.Hit(15, 26);
f.Push(0);
L27:
host.Hit(15, 27);
f.Result = f.Pop(); f.Done = true; return;
L28:
host.Hit(15, 28);
f.Push(0);
L29:
host.Hit(15, 29);
f.NewArray();
L30:
host.Hit(15, 30);
f.SetLocal(3, f.Pop());
L33:
host.Hit(15, 33);
f.Push(0);
L34:
host.Hit(15, 34);
f.SetLocal(4, f.Pop());
L37:
host.Hit(15, 37);
f.Push(f.Local(4));
L40:
host.Hit(15, 40);
f.Push(f.Local(2));
L43:
host.Hit(15, 43);
f.Push(Values.Array(f.Pop()).Count);
L44:
host.Hit(15, 44);
f.Subtract();
L45:
host.Hit(15, 45);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L46:
host.Hit(15, 46);
if (!Values.Truth(f.Pop())) goto L85;
L51:
host.Hit(15, 51);
f.Push(f.Local(3));
L54:
host.Hit(15, 54);
f.Push(f.Local(4));
L57:
host.Hit(15, 57);
f.Push(f.Local(2));
L60:
host.Hit(15, 60);
f.Push(f.Local(4));
L63:
host.Hit(15, 63);
f.LoadArray();
L64:
host.Hit(15, 64);
f.Invoke(host, 0, 28);
L69:
host.Hit(15, 69);
f.ReferenceCast();
L70:
host.Hit(15, 70);
f.StoreArray();
L71:
host.Hit(15, 71);
f.Push(f.Local(4));
L74:
host.Hit(15, 74);
f.Push(f.Peek());
L75:
host.Hit(15, 75);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L76:
host.Hit(15, 76);
f.SetLocal(4, f.Pop());
L79:
host.Hit(15, 79);
f.Pop();
L80:
host.Hit(15, 80);
goto L37;
L85:
host.Hit(15, 85);
f.Push(0);
L86:
host.Hit(15, 86);
f.SetLocal(4, f.Pop());
L89:
host.Hit(15, 89);
f.Push(f.Local(4));
L92:
host.Hit(15, 92);
f.Push(f.Self.Field(8));
L95:
host.Hit(15, 95);
f.Push(Values.Array(f.Pop()).Count);
L96:
host.Hit(15, 96);
f.Subtract();
L97:
host.Hit(15, 97);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L98:
host.Hit(15, 98);
if (!Values.Truth(f.Pop())) goto L143;
L103:
host.Hit(15, 103);
f.Push(new ClassValue("TrainUtil"));
L106:
host.Hit(15, 106);
f.Push(f.Local(3));
L109:
host.Hit(15, 109);
f.Push(f.Self.Field(8));
L112:
host.Hit(15, 112);
f.Push(f.Local(4));
L115:
host.Hit(15, 115);
f.LoadArray();
L116:
host.Hit(15, 116);
f.Invoke(host, 2, 3);
L121:
host.Hit(15, 121);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L122:
host.Hit(15, 122);
if (!Values.Truth(f.Pop())) goto L129;
L127:
host.Hit(15, 127);
f.Push(0);
L128:
host.Hit(15, 128);
f.Result = f.Pop(); f.Done = true; return;
L129:
host.Hit(15, 129);
f.Push(f.Local(4));
L132:
host.Hit(15, 132);
f.Push(f.Peek());
L133:
host.Hit(15, 133);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L134:
host.Hit(15, 134);
f.SetLocal(4, f.Pop());
L137:
host.Hit(15, 137);
f.Pop();
L138:
host.Hit(15, 138);
goto L89;
L143:
host.Hit(15, 143);
f.Push(0);
L144:
host.Hit(15, 144);
f.SetLocal(4, f.Pop());
L147:
host.Hit(15, 147);
f.Push(f.Local(4));
L150:
host.Hit(15, 150);
f.Push(f.Local(3));
L153:
host.Hit(15, 153);
f.Push(Values.Array(f.Pop()).Count);
L154:
host.Hit(15, 154);
f.Subtract();
L155:
host.Hit(15, 155);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L156:
host.Hit(15, 156);
if (!Values.Truth(f.Pop())) goto L201;
L161:
host.Hit(15, 161);
f.Push(new ClassValue("TrainUtil"));
L164:
host.Hit(15, 164);
f.Push(f.Self.Field(8));
L167:
host.Hit(15, 167);
f.Push(f.Local(3));
L170:
host.Hit(15, 170);
f.Push(f.Local(4));
L173:
host.Hit(15, 173);
f.LoadArray();
L174:
host.Hit(15, 174);
f.Invoke(host, 2, 3);
L179:
host.Hit(15, 179);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L180:
host.Hit(15, 180);
if (!Values.Truth(f.Pop())) goto L187;
L185:
host.Hit(15, 185);
f.Push(0);
L186:
host.Hit(15, 186);
f.Result = f.Pop(); f.Done = true; return;
L187:
host.Hit(15, 187);
f.Push(f.Local(4));
L190:
host.Hit(15, 190);
f.Push(f.Peek());
L191:
host.Hit(15, 191);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L192:
host.Hit(15, 192);
f.SetLocal(4, f.Pop());
L195:
host.Hit(15, 195);
f.Pop();
L196:
host.Hit(15, 196);
goto L147;
L201:
host.Hit(15, 201);
f.Push(new ClassValue("Interface"));
L204:
host.Hit(15, 204);
f.Push("##--> SpecificVehiclesInfo.DoesMatchAndExlcude> SUCCESS: matching consist found!");
L207:
host.Hit(15, 207);
f.Invoke(host, 1, 0);
L212:
host.Hit(15, 212);
f.Push(1);
L213:
host.Hit(15, 213);
f.Result = f.Pop(); f.Done = true; return;
}
static void E19(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 4: goto L4;
case 5: goto L5;
case 6: goto L6;
case 7: goto L7;
case 12: goto L12;
case 13: goto L13;
case 14: goto L14;
case 17: goto L17;
case 18: goto L18;
case 23: goto L23;
case 26: goto L26;
case 31: goto L31;
case 34: goto L34;
case 35: goto L35;
case 38: goto L38;
case 39: goto L39;
case 42: goto L42;
case 43: goto L43;
case 46: goto L46;
case 49: goto L49;
case 52: goto L52;
case 53: goto L53;
case 54: goto L54;
case 55: goto L55;
case 60: goto L60;
case 63: goto L63;
case 66: goto L66;
case 69: goto L69;
case 72: goto L72;
case 73: goto L73;
case 78: goto L78;
case 83: goto L83;
case 88: goto L88;
case 93: goto L93;
case 94: goto L94;
case 97: goto L97;
case 102: goto L102;
case 103: goto L103;
case 106: goto L106;
case 109: goto L109;
case 110: goto L110;
case 111: goto L111;
case 114: goto L114;
case 115: goto L115;
case 120: goto L120;
case 123: goto L123;
case 124: goto L124;
case 129: goto L129;
case 130: goto L130;
case 131: goto L131;
case 136: goto L136;
case 139: goto L139;
case 144: goto L144;
case 145: goto L145;
case 146: goto L146;
case 147: goto L147;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(19, 0);
f.Push(f.Self.Field(8));
L3:
host.Hit(19, 3);
f.Push(Values.Array(f.Pop()).Count);
L4:
host.Hit(19, 4);
f.Push(0);
L5:
host.Hit(19, 5);
f.Subtract();
L6:
host.Hit(19, 6);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L7:
host.Hit(19, 7);
if (!Values.Truth(f.Pop())) goto L14;
L12:
host.Hit(19, 12);
f.Push(1);
L13:
host.Hit(19, 13);
f.Result = f.Pop(); f.Done = true; return;
L14:
host.Hit(19, 14);
f.Push(f.Local(1));
L17:
host.Hit(19, 17);
f.Push(Values.Truth(f.Pop()) ? 1 : 0);
L18:
host.Hit(19, 18);
if (!Values.Truth(f.Pop())) goto L146;
L23:
host.Hit(19, 23);
f.Push(f.Local(1));
L26:
host.Hit(19, 26);
f.Invoke(host, 0, 12);
L31:
host.Hit(19, 31);
f.SetLocal(2, f.Pop());
L34:
host.Hit(19, 34);
f.Push(0);
L35:
host.Hit(19, 35);
f.SetLocal(3, f.Pop());
L38:
host.Hit(19, 38);
f.Push(0);
L39:
host.Hit(19, 39);
f.SetLocal(4, f.Pop());
L42:
host.Hit(19, 42);
f.Push(0);
L43:
host.Hit(19, 43);
f.SetLocal(5, f.Pop());
L46:
host.Hit(19, 46);
f.Push(f.Local(5));
L49:
host.Hit(19, 49);
f.Push(f.Local(2));
L52:
host.Hit(19, 52);
f.Push(Values.Array(f.Pop()).Count);
L53:
host.Hit(19, 53);
f.Subtract();
L54:
host.Hit(19, 54);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L55:
host.Hit(19, 55);
if (!Values.Truth(f.Pop())) goto L120;
L60:
host.Hit(19, 60);
f.Push(new ClassValue("TrainUtil"));
L63:
host.Hit(19, 63);
f.Push(f.Self.Field(8));
L66:
host.Hit(19, 66);
f.Push(f.Local(2));
L69:
host.Hit(19, 69);
f.Push(f.Local(5));
L72:
host.Hit(19, 72);
f.LoadArray();
L73:
host.Hit(19, 73);
f.Invoke(host, 0, 31);
L78:
host.Hit(19, 78);
f.Invoke(host, 0, 15);
L83:
host.Hit(19, 83);
f.Invoke(host, 2, 3);
L88:
host.Hit(19, 88);
if (!Values.Truth(f.Pop())) goto L102;
L93:
host.Hit(19, 93);
f.Push(1);
L94:
host.Hit(19, 94);
f.SetLocal(3, f.Pop());
L97:
host.Hit(19, 97);
goto L106;
L102:
host.Hit(19, 102);
f.Push(1);
L103:
host.Hit(19, 103);
f.SetLocal(4, f.Pop());
L106:
host.Hit(19, 106);
f.Push(f.Local(5));
L109:
host.Hit(19, 109);
f.Push(f.Peek());
L110:
host.Hit(19, 110);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L111:
host.Hit(19, 111);
f.SetLocal(5, f.Pop());
L114:
host.Hit(19, 114);
f.Pop();
L115:
host.Hit(19, 115);
goto L46;
L120:
host.Hit(19, 120);
f.Push(f.Local(4));
L123:
host.Hit(19, 123);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L124:
host.Hit(19, 124);
if (!Values.Truth(f.Pop())) goto L136;
L129:
host.Hit(19, 129);
f.Push(1);
L130:
host.Hit(19, 130);
f.Result = f.Pop(); f.Done = true; return;
L131:
host.Hit(19, 131);
goto L146;
L136:
host.Hit(19, 136);
f.Push(f.Local(3));
L139:
host.Hit(19, 139);
if (!Values.Truth(f.Pop())) goto L146;
L144:
host.Hit(19, 144);
f.Push(1);
L145:
host.Hit(19, 145);
f.Result = f.Pop(); f.Done = true; return;
L146:
host.Hit(19, 146);
f.Push(0);
L147:
host.Hit(19, 147);
f.Result = f.Pop(); f.Done = true; return;
}
static void E20(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 8: goto L8;
case 11: goto L11;
case 12: goto L12;
case 13: goto L13;
case 16: goto L16;
case 17: goto L17;
case 20: goto L20;
case 23: goto L23;
case 26: goto L26;
case 27: goto L27;
case 28: goto L28;
case 29: goto L29;
case 34: goto L34;
case 37: goto L37;
case 40: goto L40;
case 43: goto L43;
case 46: goto L46;
case 47: goto L47;
case 52: goto L52;
case 57: goto L57;
case 58: goto L58;
case 59: goto L59;
case 62: goto L62;
case 63: goto L63;
case 64: goto L64;
case 67: goto L67;
case 68: goto L68;
case 73: goto L73;
case 74: goto L74;
case 77: goto L77;
case 80: goto L80;
case 83: goto L83;
case 84: goto L84;
case 85: goto L85;
case 86: goto L86;
case 91: goto L91;
case 94: goto L94;
case 97: goto L97;
case 100: goto L100;
case 103: goto L103;
case 104: goto L104;
case 109: goto L109;
case 110: goto L110;
case 115: goto L115;
case 116: goto L116;
case 117: goto L117;
case 120: goto L120;
case 121: goto L121;
case 122: goto L122;
case 125: goto L125;
case 126: goto L126;
case 131: goto L131;
case 132: goto L132;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(20, 0);
f.Push(f.Local(1));
L3:
host.Hit(20, 3);
f.Invoke(host, 0, 12);
L8:
host.Hit(20, 8);
f.SetLocal(2, f.Pop());
L11:
host.Hit(20, 11);
f.Push(0);
L12:
host.Hit(20, 12);
f.NewArray();
L13:
host.Hit(20, 13);
f.SetLocal(3, f.Pop());
L16:
host.Hit(20, 16);
f.Push(0);
L17:
host.Hit(20, 17);
f.SetLocal(4, f.Pop());
L20:
host.Hit(20, 20);
f.Push(f.Local(4));
L23:
host.Hit(20, 23);
f.Push(f.Local(2));
L26:
host.Hit(20, 26);
f.Push(Values.Array(f.Pop()).Count);
L27:
host.Hit(20, 27);
f.Subtract();
L28:
host.Hit(20, 28);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L29:
host.Hit(20, 29);
if (!Values.Truth(f.Pop())) goto L73;
L34:
host.Hit(20, 34);
f.Push(f.Local(3));
L37:
host.Hit(20, 37);
f.Push(f.Local(4));
L40:
host.Hit(20, 40);
f.Push(f.Local(2));
L43:
host.Hit(20, 43);
f.Push(f.Local(4));
L46:
host.Hit(20, 46);
f.LoadArray();
L47:
host.Hit(20, 47);
f.Invoke(host, 0, 31);
L52:
host.Hit(20, 52);
f.Invoke(host, 0, 15);
L57:
host.Hit(20, 57);
f.ReferenceCast();
L58:
host.Hit(20, 58);
f.StoreArray();
L59:
host.Hit(20, 59);
f.Push(f.Local(4));
L62:
host.Hit(20, 62);
f.Push(f.Peek());
L63:
host.Hit(20, 63);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L64:
host.Hit(20, 64);
f.SetLocal(4, f.Pop());
L67:
host.Hit(20, 67);
f.Pop();
L68:
host.Hit(20, 68);
goto L20;
L73:
host.Hit(20, 73);
f.Push(0);
L74:
host.Hit(20, 74);
f.SetLocal(4, f.Pop());
L77:
host.Hit(20, 77);
f.Push(f.Local(4));
L80:
host.Hit(20, 80);
f.Push(f.Self.Field(8));
L83:
host.Hit(20, 83);
f.Push(Values.Array(f.Pop()).Count);
L84:
host.Hit(20, 84);
f.Subtract();
L85:
host.Hit(20, 85);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L86:
host.Hit(20, 86);
if (!Values.Truth(f.Pop())) goto L131;
L91:
host.Hit(20, 91);
f.Push(new ClassValue("TrainUtil"));
L94:
host.Hit(20, 94);
f.Push(f.Local(3));
L97:
host.Hit(20, 97);
f.Push(f.Self.Field(8));
L100:
host.Hit(20, 100);
f.Push(f.Local(4));
L103:
host.Hit(20, 103);
f.LoadArray();
L104:
host.Hit(20, 104);
f.Invoke(host, 2, 3);
L109:
host.Hit(20, 109);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L110:
host.Hit(20, 110);
if (!Values.Truth(f.Pop())) goto L117;
L115:
host.Hit(20, 115);
f.Push(0);
L116:
host.Hit(20, 116);
f.Result = f.Pop(); f.Done = true; return;
L117:
host.Hit(20, 117);
f.Push(f.Local(4));
L120:
host.Hit(20, 120);
f.Push(f.Peek());
L121:
host.Hit(20, 121);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L122:
host.Hit(20, 122);
f.SetLocal(4, f.Pop());
L125:
host.Hit(20, 125);
f.Pop();
L126:
host.Hit(20, 126);
goto L77;
L131:
host.Hit(20, 131);
f.Push(1);
L132:
host.Hit(20, 132);
f.Result = f.Pop(); f.Done = true; return;
}
static void E21(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 8: goto L8;
case 11: goto L11;
case 12: goto L12;
case 13: goto L13;
case 16: goto L16;
case 19: goto L19;
case 20: goto L20;
case 21: goto L21;
case 22: goto L22;
case 23: goto L23;
case 28: goto L28;
case 29: goto L29;
case 30: goto L30;
case 31: goto L31;
case 34: goto L34;
case 37: goto L37;
case 40: goto L40;
case 41: goto L41;
case 42: goto L42;
case 43: goto L43;
case 48: goto L48;
case 51: goto L51;
case 54: goto L54;
case 57: goto L57;
case 60: goto L60;
case 61: goto L61;
case 66: goto L66;
case 71: goto L71;
case 72: goto L72;
case 73: goto L73;
case 76: goto L76;
case 77: goto L77;
case 78: goto L78;
case 81: goto L81;
case 82: goto L82;
case 87: goto L87;
case 88: goto L88;
case 91: goto L91;
case 94: goto L94;
case 97: goto L97;
case 98: goto L98;
case 99: goto L99;
case 100: goto L100;
case 105: goto L105;
case 108: goto L108;
case 111: goto L111;
case 114: goto L114;
case 117: goto L117;
case 118: goto L118;
case 123: goto L123;
case 124: goto L124;
case 129: goto L129;
case 130: goto L130;
case 131: goto L131;
case 134: goto L134;
case 135: goto L135;
case 136: goto L136;
case 139: goto L139;
case 140: goto L140;
case 145: goto L145;
case 146: goto L146;
case 149: goto L149;
case 152: goto L152;
case 155: goto L155;
case 156: goto L156;
case 157: goto L157;
case 158: goto L158;
case 163: goto L163;
case 166: goto L166;
case 169: goto L169;
case 172: goto L172;
case 175: goto L175;
case 176: goto L176;
case 181: goto L181;
case 182: goto L182;
case 187: goto L187;
case 188: goto L188;
case 189: goto L189;
case 192: goto L192;
case 193: goto L193;
case 194: goto L194;
case 197: goto L197;
case 198: goto L198;
case 203: goto L203;
case 204: goto L204;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(21, 0);
f.Push(f.Local(1));
L3:
host.Hit(21, 3);
f.Invoke(host, 0, 12);
L8:
host.Hit(21, 8);
f.SetLocal(2, f.Pop());
L11:
host.Hit(21, 11);
f.Push(0);
L12:
host.Hit(21, 12);
f.NewArray();
L13:
host.Hit(21, 13);
f.SetLocal(3, f.Pop());
L16:
host.Hit(21, 16);
f.Push(f.Self.Field(8));
L19:
host.Hit(21, 19);
f.Push(Values.Array(f.Pop()).Count);
L20:
host.Hit(21, 20);
f.Push(0);
L21:
host.Hit(21, 21);
f.Subtract();
L22:
host.Hit(21, 22);
f.Push(Values.Int(f.Pop()) <= 0 ? 1 : 0);
L23:
host.Hit(21, 23);
if (!Values.Truth(f.Pop())) goto L30;
L28:
host.Hit(21, 28);
f.Push(1);
L29:
host.Hit(21, 29);
f.Result = f.Pop(); f.Done = true; return;
L30:
host.Hit(21, 30);
f.Push(0);
L31:
host.Hit(21, 31);
f.SetLocal(4, f.Pop());
L34:
host.Hit(21, 34);
f.Push(f.Local(4));
L37:
host.Hit(21, 37);
f.Push(f.Local(2));
L40:
host.Hit(21, 40);
f.Push(Values.Array(f.Pop()).Count);
L41:
host.Hit(21, 41);
f.Subtract();
L42:
host.Hit(21, 42);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L43:
host.Hit(21, 43);
if (!Values.Truth(f.Pop())) goto L87;
L48:
host.Hit(21, 48);
f.Push(f.Local(3));
L51:
host.Hit(21, 51);
f.Push(f.Local(4));
L54:
host.Hit(21, 54);
f.Push(f.Local(2));
L57:
host.Hit(21, 57);
f.Push(f.Local(4));
L60:
host.Hit(21, 60);
f.LoadArray();
L61:
host.Hit(21, 61);
f.Invoke(host, 0, 31);
L66:
host.Hit(21, 66);
f.Invoke(host, 0, 15);
L71:
host.Hit(21, 71);
f.ReferenceCast();
L72:
host.Hit(21, 72);
f.StoreArray();
L73:
host.Hit(21, 73);
f.Push(f.Local(4));
L76:
host.Hit(21, 76);
f.Push(f.Peek());
L77:
host.Hit(21, 77);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L78:
host.Hit(21, 78);
f.SetLocal(4, f.Pop());
L81:
host.Hit(21, 81);
f.Pop();
L82:
host.Hit(21, 82);
goto L34;
L87:
host.Hit(21, 87);
f.Push(0);
L88:
host.Hit(21, 88);
f.SetLocal(4, f.Pop());
L91:
host.Hit(21, 91);
f.Push(f.Local(4));
L94:
host.Hit(21, 94);
f.Push(f.Self.Field(8));
L97:
host.Hit(21, 97);
f.Push(Values.Array(f.Pop()).Count);
L98:
host.Hit(21, 98);
f.Subtract();
L99:
host.Hit(21, 99);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L100:
host.Hit(21, 100);
if (!Values.Truth(f.Pop())) goto L145;
L105:
host.Hit(21, 105);
f.Push(new ClassValue("TrainUtil"));
L108:
host.Hit(21, 108);
f.Push(f.Local(3));
L111:
host.Hit(21, 111);
f.Push(f.Self.Field(8));
L114:
host.Hit(21, 114);
f.Push(f.Local(4));
L117:
host.Hit(21, 117);
f.LoadArray();
L118:
host.Hit(21, 118);
f.Invoke(host, 2, 3);
L123:
host.Hit(21, 123);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L124:
host.Hit(21, 124);
if (!Values.Truth(f.Pop())) goto L131;
L129:
host.Hit(21, 129);
f.Push(0);
L130:
host.Hit(21, 130);
f.Result = f.Pop(); f.Done = true; return;
L131:
host.Hit(21, 131);
f.Push(f.Local(4));
L134:
host.Hit(21, 134);
f.Push(f.Peek());
L135:
host.Hit(21, 135);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L136:
host.Hit(21, 136);
f.SetLocal(4, f.Pop());
L139:
host.Hit(21, 139);
f.Pop();
L140:
host.Hit(21, 140);
goto L91;
L145:
host.Hit(21, 145);
f.Push(0);
L146:
host.Hit(21, 146);
f.SetLocal(4, f.Pop());
L149:
host.Hit(21, 149);
f.Push(f.Local(4));
L152:
host.Hit(21, 152);
f.Push(f.Local(2));
L155:
host.Hit(21, 155);
f.Push(Values.Array(f.Pop()).Count);
L156:
host.Hit(21, 156);
f.Subtract();
L157:
host.Hit(21, 157);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L158:
host.Hit(21, 158);
if (!Values.Truth(f.Pop())) goto L203;
L163:
host.Hit(21, 163);
f.Push(new ClassValue("TrainUtil"));
L166:
host.Hit(21, 166);
f.Push(f.Self.Field(8));
L169:
host.Hit(21, 169);
f.Push(f.Local(3));
L172:
host.Hit(21, 172);
f.Push(f.Local(4));
L175:
host.Hit(21, 175);
f.LoadArray();
L176:
host.Hit(21, 176);
f.Invoke(host, 2, 3);
L181:
host.Hit(21, 181);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L182:
host.Hit(21, 182);
if (!Values.Truth(f.Pop())) goto L189;
L187:
host.Hit(21, 187);
f.Push(0);
L188:
host.Hit(21, 188);
f.Result = f.Pop(); f.Done = true; return;
L189:
host.Hit(21, 189);
f.Push(f.Local(4));
L192:
host.Hit(21, 192);
f.Push(f.Peek());
L193:
host.Hit(21, 193);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L194:
host.Hit(21, 194);
f.SetLocal(4, f.Pop());
L197:
host.Hit(21, 197);
f.Pop();
L198:
host.Hit(21, 198);
goto L149;
L203:
host.Hit(21, 203);
f.Push(1);
L204:
host.Hit(21, 204);
f.Result = f.Pop(); f.Done = true; return;
}
static void E24(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 4: goto L4;
case 5: goto L5;
case 6: goto L6;
case 7: goto L7;
case 12: goto L12;
case 13: goto L13;
case 14: goto L14;
case 17: goto L17;
case 18: goto L18;
case 23: goto L23;
case 26: goto L26;
case 31: goto L31;
case 34: goto L34;
case 37: goto L37;
case 38: goto L38;
case 43: goto L43;
case 46: goto L46;
case 49: goto L49;
case 52: goto L52;
case 57: goto L57;
case 62: goto L62;
case 67: goto L67;
case 72: goto L72;
case 75: goto L75;
case 78: goto L78;
case 81: goto L81;
case 86: goto L86;
case 91: goto L91;
case 92: goto L92;
case 95: goto L95;
case 96: goto L96;
case 99: goto L99;
case 100: goto L100;
case 103: goto L103;
case 104: goto L104;
case 109: goto L109;
case 110: goto L110;
case 111: goto L111;
case 112: goto L112;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(24, 0);
f.Push(f.Self.Field(8));
L3:
host.Hit(24, 3);
f.Push(Values.Array(f.Pop()).Count);
L4:
host.Hit(24, 4);
f.Push(0);
L5:
host.Hit(24, 5);
f.Subtract();
L6:
host.Hit(24, 6);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L7:
host.Hit(24, 7);
if (!Values.Truth(f.Pop())) goto L14;
L12:
host.Hit(24, 12);
f.Push(1);
L13:
host.Hit(24, 13);
f.Result = f.Pop(); f.Done = true; return;
L14:
host.Hit(24, 14);
f.Push(f.Local(1));
L17:
host.Hit(24, 17);
f.Push(Values.Truth(f.Pop()) ? 1 : 0);
L18:
host.Hit(24, 18);
if (!Values.Truth(f.Pop())) goto L111;
L23:
host.Hit(24, 23);
f.Push(f.Local(1));
L26:
host.Hit(24, 26);
f.Invoke(host, 0, 88);
L31:
host.Hit(24, 31);
f.SetLocal(2, f.Pop());
L34:
host.Hit(24, 34);
f.Push(f.Local(2));
L37:
host.Hit(24, 37);
f.Push(Values.Truth(f.Pop()) ? 1 : 0);
L38:
host.Hit(24, 38);
if (!Values.Truth(f.Pop())) goto L111;
L43:
host.Hit(24, 43);
f.Push(new ClassValue("TrainUtil"));
L46:
host.Hit(24, 46);
f.Push(f.Self.Field(8));
L49:
host.Hit(24, 49);
f.Push(f.Local(2));
L52:
host.Hit(24, 52);
f.Invoke(host, 0, 13);
L57:
host.Hit(24, 57);
f.Invoke(host, 0, 15);
L62:
host.Hit(24, 62);
f.Invoke(host, 2, 3);
L67:
host.Hit(24, 67);
if (!Values.Truth(f.Pop())) goto L111;
L72:
host.Hit(24, 72);
f.Push(new ClassValue("Interface"));
L75:
host.Hit(24, 75);
f.Push("##--> DriversInfo.DoesMatch> Driver '");
L78:
host.Hit(24, 78);
f.Push(f.Local(2));
L81:
host.Hit(24, 81);
f.Invoke(host, 0, 13);
L86:
host.Hit(24, 86);
f.Invoke(host, 0, 15);
L91:
host.Hit(24, 91);
f.Concat();
L92:
host.Hit(24, 92);
f.Push("' is in items list, '");
L95:
host.Hit(24, 95);
f.Concat();
L96:
host.Hit(24, 96);
f.Push(f.Self.Field(9));
L99:
host.Hit(24, 99);
f.Concat();
L100:
host.Hit(24, 100);
f.Push("' filter passed");
L103:
host.Hit(24, 103);
f.Concat();
L104:
host.Hit(24, 104);
f.Invoke(host, 1, 0);
L109:
host.Hit(24, 109);
f.Push(1);
L110:
host.Hit(24, 110);
f.Result = f.Pop(); f.Done = true; return;
L111:
host.Hit(24, 111);
f.Push(0);
L112:
host.Hit(24, 112);
f.Result = f.Pop(); f.Done = true; return;
}
static void E25(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 6: goto L6;
case 11: goto L11;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(25, 0);
f.Push(f.Local(0));
L3:
host.Hit(25, 3);
f.Push(f.Local(1));
L6:
host.Hit(25, 6);
f.Invoke(host, 1, 40);
L11:
host.Hit(25, 11);
f.Result = f.Pop(); f.Done = true; return;
}
static void E26(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 1: goto L1;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(26, 0);
f.Push(1);
L1:
host.Hit(26, 1);
f.Result = f.Pop(); f.Done = true; return;
}
static void E37(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 4: goto L4;
case 9: goto L9;
case 12: goto L12;
case 15: goto L15;
case 20: goto L20;
case 21: goto L21;
case 22: goto L22;
case 25: goto L25;
case 26: goto L26;
case 31: goto L31;
case 32: goto L32;
case 33: goto L33;
case 34: goto L34;
case 37: goto L37;
case 40: goto L40;
case 43: goto L43;
case 44: goto L44;
case 45: goto L45;
case 46: goto L46;
case 51: goto L51;
case 54: goto L54;
case 57: goto L57;
case 58: goto L58;
case 61: goto L61;
case 64: goto L64;
case 67: goto L67;
case 68: goto L68;
case 73: goto L73;
case 74: goto L74;
case 77: goto L77;
case 80: goto L80;
case 85: goto L85;
case 86: goto L86;
case 91: goto L91;
case 92: goto L92;
case 93: goto L93;
case 96: goto L96;
case 97: goto L97;
case 98: goto L98;
case 101: goto L101;
case 102: goto L102;
case 107: goto L107;
case 110: goto L110;
case 113: goto L113;
case 118: goto L118;
case 119: goto L119;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(37, 0);
f.Push(f.Local(1));
L3:
host.Hit(37, 3);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L4:
host.Hit(37, 4);
if (!Values.Truth(f.Pop())) goto L22;
L9:
host.Hit(37, 9);
f.Push(new ClassValue("Interface"));
L12:
host.Hit(37, 12);
f.Push("# TrainHelperInfo.DoesMatch> invalid train, filter match failed");
L15:
host.Hit(37, 15);
f.Invoke(host, 1, 0);
L20:
host.Hit(37, 20);
f.Push(0);
L21:
host.Hit(37, 21);
f.Result = f.Pop(); f.Done = true; return;
L22:
host.Hit(37, 22);
f.Push(f.Self.Field(14));
L25:
host.Hit(37, 25);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L26:
host.Hit(37, 26);
if (!Values.Truth(f.Pop())) goto L33;
L31:
host.Hit(37, 31);
f.Push(1);
L32:
host.Hit(37, 32);
f.Result = f.Pop(); f.Done = true; return;
L33:
host.Hit(37, 33);
f.Push(0);
L34:
host.Hit(37, 34);
f.SetLocal(2, f.Pop());
L37:
host.Hit(37, 37);
f.Push(f.Local(2));
L40:
host.Hit(37, 40);
f.Push(f.Self.Field(11));
L43:
host.Hit(37, 43);
f.Push(Values.Array(f.Pop()).Count);
L44:
host.Hit(37, 44);
f.Subtract();
L45:
host.Hit(37, 45);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L46:
host.Hit(37, 46);
if (!Values.Truth(f.Pop())) goto L107;
L51:
host.Hit(37, 51);
f.Push(f.Self.Field(11));
L54:
host.Hit(37, 54);
f.Push(f.Local(2));
L57:
host.Hit(37, 57);
f.LoadArray();
L58:
host.Hit(37, 58);
f.Cast(host, "SpecificVehiclesInfo");
L61:
host.Hit(37, 61);
f.SetLocal(3, f.Pop());
L64:
host.Hit(37, 64);
f.Push(f.Local(3));
L67:
host.Hit(37, 67);
f.Push(Values.Truth(f.Pop()) ? 1 : 0);
L68:
host.Hit(37, 68);
if (!Values.Truth(f.Peek())) goto L86;
L73:
host.Hit(37, 73);
f.Pop();
L74:
host.Hit(37, 74);
f.Push(f.Local(3));
L77:
host.Hit(37, 77);
f.Push(f.Local(1));
L80:
host.Hit(37, 80);
f.Invoke(host, 1, 35);
L85:
host.Hit(37, 85);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L86:
host.Hit(37, 86);
if (!Values.Truth(f.Pop())) goto L93;
L91:
host.Hit(37, 91);
f.Push(0);
L92:
host.Hit(37, 92);
f.Result = f.Pop(); f.Done = true; return;
L93:
host.Hit(37, 93);
f.Push(f.Local(2));
L96:
host.Hit(37, 96);
f.Push(f.Peek());
L97:
host.Hit(37, 97);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L98:
host.Hit(37, 98);
f.SetLocal(2, f.Pop());
L101:
host.Hit(37, 101);
f.Pop();
L102:
host.Hit(37, 102);
goto L37;
L107:
host.Hit(37, 107);
f.Push(new ClassValue("Interface"));
L110:
host.Hit(37, 110);
f.Push("# TrainHelperInfo.DoesMatch> Filter check successful!");
L113:
host.Hit(37, 113);
f.Invoke(host, 1, 0);
L118:
host.Hit(37, 118);
f.Push(1);
L119:
host.Hit(37, 119);
f.Result = f.Pop(); f.Done = true; return;
}
}

#endif
