#if !TRAINZLAB_PLAYER
// GENERATED from original GSL bytes. Do not hand edit.
#nullable enable
using TrainzLab.Engine.GeneratedScript83;
namespace TrainzLab.Engine.GeneratedScript83;
static partial class Lifted
{
public const string SourceSha256 = "0f5a304966b7a35fbef1de04cddc3b9ca8440f70bf69d1e5a485027e9fde8b41";
public static readonly Dictionary<string,string?> Parents = new() { ["Asset"] = "GSObject", ["CheckBoxHandler"] = "GenericBoolHandler", ["ConditionalScenarioBehavior"] = "ScenarioBehavior", ["ConfigAssetGroupHandler"] = "HTMLPropertyGroup", ["ConfigAssetHandler"] = "HTMLPropertyHandler", ["EnumeratedPropertyHandler"] = "ConfigAssetHandler", ["GSObject"] = null, ["GameObject"] = "GSObject", ["GenericBoolHandler"] = "ConfigAssetHandler", ["GenericListHandler"] = "ConfigAssetGroupHandler", ["HTMLPropertyGroup"] = "HTMLPropertyHandler", ["HTMLPropertyHandler"] = "GSObject", ["Interface"] = null, ["Junction"] = "Trackside", ["JunctionBase"] = "SceneryWithTrack", ["MapObject"] = "MeshObject", ["MeshObject"] = "PropertyObject", ["Message"] = null, ["MultiJunctionAlignCheck"] = "ConditionalScenarioBehavior", ["PropertyObject"] = null, ["PropertyValue"] = null, ["Router"] = null, ["ScenarioBehavior"] = "TrainzGameObject", ["SceneryWithTrack"] = "MapObject", ["Soup"] = "GSObject", ["Trackside"] = "MapObject", ["TrainUtil"] = null, ["TrainzGameObject"] = "GameObject", ["TrainzScriptBase"] = "TrainzGameObject", ["World"] = "TrainzScriptBase", ["_GslScope83_a59366b8a940aac1_JunctionListHandler"] = "GenericListHandler", ["_GslScope83_a59366b8a940aac1_JunctionListItem"] = "ConfigAssetGroupHandler" };
public static readonly Dictionary<string, Dictionary<int,string>> Tables = new() {
["Asset"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$string@Asset::GetLocalisedName()", [3] = "$string@Asset::GetCreatorName()", [31] = "$Soup@Asset::GetSessionRuleData(string)" },
["CheckBoxHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [31] = "$bool@GenericBoolHandler::GetBoolValue()", [34] = "$void@CheckBoxHandler::Init(Asset,string)", [38] = "$void@GenericBoolHandler::SetPropertyValue(string,PropertyValue)", [41] = "$void@GenericBoolHandler::SetPropertyAttribute(string,string,PropertyValue)", [42] = "$PropertyValue@GenericBoolHandler::GetPropertyAttribute(string,string)", [43] = "$void@CheckBoxHandler::Init(Asset,string)" },
["ConditionalScenarioBehavior"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$void@GameObject::SendMessage(GameObject,string,string,GSObject)", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [31] = "$void@PropertyObject::SetPropertyValue(string,float)", [34] = "$void@PropertyObject::PropertyBrowserRefresh(Browser)", [38] = "$void@ConditionalScenarioBehavior::Pause(bool)", [41] = "$bool@ScenarioBehavior::IsComplete()", [42] = "$bool@ScenarioBehavior::WasComplete()", [43] = "$bool@ScenarioBehavior::IsPaused()", [50] = "$void@ScenarioBehavior::Reset()", [58] = "$void@ConditionalScenarioBehavior::ResetChildren()", [66] = "$void@ConditionalScenarioBehavior::UnpauseChildren()", [67] = "$void@ConditionalScenarioBehavior::SetProperties(Soup)" },
["ConfigAssetGroupHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [31] = "$string[]@HTMLPropertyGroup::GetPropertyElementList(string)", [34] = "$void@HTMLPropertyGroup::RefreshBrowser(Browser)", [38] = "$HTMLPropertyHandler@HTMLPropertyGroup::FindHandler(string)", [41] = "$void@ConfigAssetGroupHandler::InitBasics(Asset,string)", [42] = "$string@ConfigAssetGroupHandler::GetConfigPrefix()", [43] = "$Asset@ConfigAssetGroupHandler::GetHostAsset()" },
["ConfigAssetHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)" },
["EnumeratedPropertyHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [31] = "$void@EnumeratedPropertyHandler::Init(Asset,string)", [34] = "$int@EnumeratedPropertyHandler::GetItemIndex()", [38] = "$bool@EnumeratedPropertyHandler::IsEnumSet()", [41] = "$string@EnumeratedPropertyHandler::GetDescriptionHTML()", [42] = "$string@EnumeratedPropertyHandler::GetPropertyType(string)", [43] = "$void@EnumeratedPropertyHandler::SetPropertyValue(string,PropertyValue)" },
["GSObject"] = new() { [0] = "$string@GSObject::GetGSClassName()" },
["GameObject"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$void@GameObject::SendMessage(GameObject,string,string,GSObject)", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)" },
["GenericBoolHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [31] = "$bool@GenericBoolHandler::GetBoolValue()", [34] = "$void@GenericBoolHandler::Init(Asset,string)", [38] = "$void@GenericBoolHandler::SetPropertyValue(string,PropertyValue)", [41] = "$void@GenericBoolHandler::SetPropertyAttribute(string,string,PropertyValue)", [42] = "$PropertyValue@GenericBoolHandler::GetPropertyAttribute(string,string)" },
["GenericListHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [31] = "$string[]@GenericListHandler::GetPropertyElementList(string)", [34] = "$void@HTMLPropertyGroup::RefreshBrowser(Browser)", [38] = "$HTMLPropertyHandler@HTMLPropertyGroup::FindHandler(string)", [41] = "$void@ConfigAssetGroupHandler::InitBasics(Asset,string)", [42] = "$string@ConfigAssetGroupHandler::GetConfigPrefix()", [43] = "$Asset@ConfigAssetGroupHandler::GetHostAsset()", [50] = "$void@GenericListHandler::Init(Asset,string)", [58] = "$string@GenericListHandler::GetDescriptionHTML()" },
["HTMLPropertyGroup"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [31] = "$string[]@HTMLPropertyGroup::GetPropertyElementList(string)", [34] = "$void@HTMLPropertyGroup::RefreshBrowser(Browser)", [38] = "$HTMLPropertyHandler@HTMLPropertyGroup::FindHandler(string)" },
["HTMLPropertyHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)" },
["Interface"] = new() { [0] = "$void@Interface::Log(string)", [2] = "$void@Interface::ShowDriverButtonMenu(bool)", [3] = "$void@Interface::HighlightButtonBarElement(int,bool)", [31] = "$bool@Interface::GetDecoupleMode()", [34] = "$void@Interface::SetMessageWindowVisible(bool)", [38] = "$bool@Interface::GetDriverOrderBarVisible()", [41] = "$string@Interface::GetElementProperty(string,string)", [42] = "$string@Interface::GetTimeStamp()", [43] = "$GSTrackSearch@Interface::GetClickTrackSearch()" },
["Junction"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [2] = "$string@PropertyObject::GetDescriptionHTML()", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)", [31] = "$Asset@TrainzGameObject::GetAsset()", [34] = "$SecurityToken@TrainzGameObject::MergeSecurityTokens(SecurityToken[])", [38] = "$void@MeshObject::Init(Asset)", [41] = "$void@MeshObject::SetMeshAnimationState(string,bool)", [42] = "$void@MeshObject::SetMeshAnimationFrame(string,float)", [43] = "$void@MeshObject::SetMeshAnimationFrame(string,float,float)", [50] = "$MeshObject@MeshObject::GetFXAttachment(string)", [58] = "$void@MeshObject::SetMesh(string,float)", [66] = "$ProductQueue[]@MapObject::GetQueues()", [67] = "$string@MapObject::GetLocalisedName()", [68] = "$void@MapObject::PlaySoundScriptEvent(string)", [111] = "$int@JunctionBase::GetDirection()" },
["JunctionBase"] = new() { [0] = "$bool@JunctionBase::SetDirection(int)", [2] = "$int@JunctionBase::GetDirection()", [3] = "$void@JunctionBase::AllowManualControl(bool)" },
["MapObject"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [2] = "$string@PropertyObject::GetDescriptionHTML()", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)", [31] = "$Asset@TrainzGameObject::GetAsset()", [34] = "$SecurityToken@TrainzGameObject::MergeSecurityTokens(SecurityToken[])", [38] = "$void@MeshObject::Init(Asset)", [41] = "$void@MeshObject::SetMeshAnimationState(string,bool)", [42] = "$void@MeshObject::SetMeshAnimationFrame(string,float)", [43] = "$void@MeshObject::SetMeshAnimationFrame(string,float,float)", [50] = "$MeshObject@MeshObject::GetFXAttachment(string)", [58] = "$void@MeshObject::SetMesh(string,float)", [66] = "$ProductQueue[]@MapObject::GetQueues()", [67] = "$string@MapObject::GetLocalisedName()", [68] = "$void@MapObject::PlaySoundScriptEvent(string)" },
["MeshObject"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [2] = "$string@PropertyObject::GetDescriptionHTML()", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)", [31] = "$Asset@TrainzGameObject::GetAsset()", [34] = "$SecurityToken@TrainzGameObject::MergeSecurityTokens(SecurityToken[])", [38] = "$void@MeshObject::Init(Asset)", [41] = "$void@MeshObject::SetMeshAnimationState(string,bool)", [42] = "$void@MeshObject::SetMeshAnimationFrame(string,float)", [43] = "$void@MeshObject::SetMeshAnimationFrame(string,float,float)", [50] = "$MeshObject@MeshObject::GetFXAttachment(string)", [58] = "$void@MeshObject::SetMesh(string,float)" },
["MultiJunctionAlignCheck"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$void@GameObject::SendMessage(GameObject,string,string,GSObject)", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [31] = "$void@PropertyObject::SetPropertyValue(string,float)", [34] = "$void@PropertyObject::PropertyBrowserRefresh(Browser)", [38] = "$void@ConditionalScenarioBehavior::Pause(bool)", [41] = "$bool@ScenarioBehavior::IsComplete()", [42] = "$bool@ScenarioBehavior::WasComplete()", [43] = "$bool@ScenarioBehavior::IsPaused()", [50] = "$void@ScenarioBehavior::Reset()", [58] = "$void@ConditionalScenarioBehavior::ResetChildren()", [62] = "$void@MultiJunctionAlignCheck::ThreadPollCondition()", [66] = "$void@ConditionalScenarioBehavior::UnpauseChildren()", [67] = "$void@ConditionalScenarioBehavior::SetProperties(Soup)", [68] = "$void@MultiJunctionAlignCheck::Init(Asset)", [69] = "$void@MultiJunctionAlignCheck::ThreadPollCondition()" },
["PropertyObject"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [2] = "$string@PropertyObject::GetDescriptionHTML()", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)" },
["PropertyValue"] = new() { [0] = "$int@PropertyValue::GetType()", [2] = "$float@PropertyValue::AsFloat()", [3] = "$string@PropertyValue::AsString()" },
["Router"] = new() { [0] = "$GameObject@Router::GetGameObject(int)", [2] = "$GameObject@Router::GetGameObject(string)", [3] = "$void@Router::PostMessage(int,int,string,string,float)" },
["ScenarioBehavior"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$void@GameObject::SendMessage(GameObject,string,string,GSObject)", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [31] = "$void@PropertyObject::SetPropertyValue(string,float)", [34] = "$void@PropertyObject::PropertyBrowserRefresh(Browser)", [38] = "$void@ScenarioBehavior::Pause(bool)", [41] = "$bool@ScenarioBehavior::IsComplete()", [42] = "$bool@ScenarioBehavior::WasComplete()", [43] = "$bool@ScenarioBehavior::IsPaused()", [50] = "$void@ScenarioBehavior::Reset()" },
["Soup"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$string@Soup::GetNamedTag(string)", [3] = "$Soup@Soup::GetNamedSoup(string)" },
["Trackside"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [2] = "$string@PropertyObject::GetDescriptionHTML()", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)", [31] = "$Asset@TrainzGameObject::GetAsset()", [34] = "$SecurityToken@TrainzGameObject::MergeSecurityTokens(SecurityToken[])", [38] = "$void@MeshObject::Init(Asset)", [41] = "$void@MeshObject::SetMeshAnimationState(string,bool)", [42] = "$void@MeshObject::SetMeshAnimationFrame(string,float)", [43] = "$void@MeshObject::SetMeshAnimationFrame(string,float,float)", [50] = "$MeshObject@MeshObject::GetFXAttachment(string)", [58] = "$void@MeshObject::SetMesh(string,float)", [66] = "$ProductQueue[]@MapObject::GetQueues()", [67] = "$string@MapObject::GetLocalisedName()", [68] = "$void@MapObject::PlaySoundScriptEvent(string)" },
["TrainUtil"] = new() { [0] = "$string@TrainUtil::StrSubst(string,string,string)", [2] = "$string@TrainUtil::GetAfter(string,string)", [3] = "$bool@TrainUtil::AlreadyThereStr(string[],string)" },
["TrainzGameObject"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$void@GameObject::SendMessage(GameObject,string,string,GSObject)", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)" },
["TrainzScriptBase"] = new() { [0] = "$Library@TrainzScriptBase::GetLibrary(KUID)", [2] = "$Asset[]@TrainzScriptBase::GetAssetList(string)", [3] = "$Asset[]@TrainzScriptBase::GetAssetList(string,string)" },
["World"] = new() { [0] = "$Library@TrainzScriptBase::GetLibrary(KUID)", [2] = "$Asset[]@TrainzScriptBase::GetAssetList(string)", [3] = "$Asset[]@TrainzScriptBase::GetAssetList(string,string)", [31] = "$void@World::DeleteTrain(Train)", [34] = "$void@World::SetCamera(Vehicle,int)", [38] = "$int@World::GetCameraFlags()", [41] = "$void@World::UserSetCameraMode(int)", [42] = "$bool@World::UserSetCamera(GameObject)", [43] = "$void@World::SetCameraAngle(float,float,float)", [50] = "$int@World::GetGameYear()", [58] = "$float@World::GetBadWeatherFog()", [66] = "$float@World::PlaySound(string,float,float,float,GameObject,string)", [67] = "$float@World::PlaySound(Asset,string,float,float,float,GameObject,string,bool)", [68] = "$float@World::PlaySound(Asset,string,float,float,float,GameObject,string)" },
["_GslScope83_a59366b8a940aac1_JunctionListHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [31] = "$string[]@_GslScope83_a59366b8a940aac1_JunctionListHandler::GetPropertyElementList(string)", [34] = "$void@HTMLPropertyGroup::RefreshBrowser(Browser)", [38] = "$HTMLPropertyHandler@HTMLPropertyGroup::FindHandler(string)", [41] = "$void@ConfigAssetGroupHandler::InitBasics(Asset,string)", [42] = "$string@ConfigAssetGroupHandler::GetConfigPrefix()", [43] = "$Asset@ConfigAssetGroupHandler::GetHostAsset()", [50] = "$void@_GslScope83_a59366b8a940aac1_JunctionListHandler::Init(Asset,string)", [58] = "$string@GenericListHandler::GetDescriptionHTML()", [66] = "$bool@_GslScope83_a59366b8a940aac1_JunctionListHandler::VerifyJunction(string)", [67] = "$bool@_GslScope83_a59366b8a940aac1_JunctionListHandler::VerifyAll(string)", [68] = "$bool@_GslScope83_a59366b8a940aac1_JunctionListHandler::VerifyOne(string)" },
["_GslScope83_a59366b8a940aac1_JunctionListItem"] = new() { [0] = "$string@GSObject::GetGSClassName()", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [31] = "$string[]@HTMLPropertyGroup::GetPropertyElementList(string)", [34] = "$void@HTMLPropertyGroup::RefreshBrowser(Browser)", [38] = "$HTMLPropertyHandler@HTMLPropertyGroup::FindHandler(string)", [41] = "$void@ConfigAssetGroupHandler::InitBasics(Asset,string)", [42] = "$string@ConfigAssetGroupHandler::GetConfigPrefix()", [43] = "$Asset@ConfigAssetGroupHandler::GetHostAsset()", [50] = "$bool@_GslScope83_a59366b8a940aac1_JunctionListItem::VerifyMe(string)" },
};
public static Frame Create(string signature, Obj self, params object?[] args) => new(signature, self, args);
public static void Run(Frame f, Host host) { switch(f.Signature) {
case "$bool@_GslScope83_a59366b8a940aac1_JunctionListItem::VerifyMe(string)": E1(f, host); return;
case "$bool@_GslScope83_a59366b8a940aac1_JunctionListHandler::VerifyJunction(string)": E12(f, host); return;
case "$bool@_GslScope83_a59366b8a940aac1_JunctionListHandler::VerifyAll(string)": E13(f, host); return;
case "$bool@_GslScope83_a59366b8a940aac1_JunctionListHandler::VerifyOne(string)": E14(f, host); return;
case "$void@MultiJunctionAlignCheck::ThreadPollCondition()": E16(f, host); return;
default: throw new InvalidOperationException("Untranslated method: " + f.Signature); } }
public static readonly HashSet<string> Signatures = new() { "$bool@_GslScope83_a59366b8a940aac1_JunctionListItem::VerifyMe(string)", "$bool@_GslScope83_a59366b8a940aac1_JunctionListHandler::VerifyJunction(string)", "$bool@_GslScope83_a59366b8a940aac1_JunctionListHandler::VerifyAll(string)", "$bool@_GslScope83_a59366b8a940aac1_JunctionListHandler::VerifyOne(string)", "$void@MultiJunctionAlignCheck::ThreadPollCondition()" };
static void E1(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 8: goto L8;
case 9: goto L9;
case 14: goto L14;
case 17: goto L17;
case 20: goto L20;
case 23: goto L23;
case 24: goto L24;
case 27: goto L27;
case 28: goto L28;
case 33: goto L33;
case 34: goto L34;
case 35: goto L35;
case 38: goto L38;
case 41: goto L41;
case 46: goto L46;
case 49: goto L49;
case 52: goto L52;
case 55: goto L55;
case 56: goto L56;
case 61: goto L61;
case 64: goto L64;
case 67: goto L67;
case 70: goto L70;
case 71: goto L71;
case 74: goto L74;
case 75: goto L75;
case 80: goto L80;
case 81: goto L81;
case 82: goto L82;
case 85: goto L85;
case 90: goto L90;
case 95: goto L95;
case 96: goto L96;
case 97: goto L97;
case 102: goto L102;
case 103: goto L103;
case 106: goto L106;
case 109: goto L109;
case 110: goto L110;
case 111: goto L111;
case 116: goto L116;
case 117: goto L117;
case 118: goto L118;
case 121: goto L121;
case 126: goto L126;
case 129: goto L129;
case 134: goto L134;
case 135: goto L135;
case 136: goto L136;
case 141: goto L141;
case 142: goto L142;
case 143: goto L143;
case 144: goto L144;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(1, 0);
f.Push(f.Self.Field(22));
L3:
host.Hit(1, 3);
f.Invoke(host, 0, 38);
L8:
host.Hit(1, 8);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L9:
host.Hit(1, 9);
if (!Values.Truth(f.Pop())) goto L35;
L14:
host.Hit(1, 14);
f.Push(new ClassValue("Interface"));
L17:
host.Hit(1, 17);
f.Push("# JunctionListItem.VerifyMe> ERROR: junction '");
L20:
host.Hit(1, 20);
f.Push(f.Self.Field(21));
L23:
host.Hit(1, 23);
f.Concat();
L24:
host.Hit(1, 24);
f.Push("' doesn't have a desired state set!");
L27:
host.Hit(1, 27);
f.Concat();
L28:
host.Hit(1, 28);
f.Invoke(host, 1, 0);
L33:
host.Hit(1, 33);
f.Push(0);
L34:
host.Hit(1, 34);
f.Result = f.Pop(); f.Done = true; return;
L35:
host.Hit(1, 35);
f.Push(new ClassValue("Router"));
L38:
host.Hit(1, 38);
f.Push(f.Self.Field(21));
L41:
host.Hit(1, 41);
f.Invoke(host, 1, 2);
L46:
host.Hit(1, 46);
f.Cast(host, "Junction");
L49:
host.Hit(1, 49);
f.SetLocal(2, f.Pop());
L52:
host.Hit(1, 52);
f.Push(f.Local(2));
L55:
host.Hit(1, 55);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L56:
host.Hit(1, 56);
if (!Values.Truth(f.Pop())) goto L82;
L61:
host.Hit(1, 61);
f.Push(new ClassValue("Interface"));
L64:
host.Hit(1, 64);
f.Push("# JunctionListItem.VerifyMe> Error, junction '");
L67:
host.Hit(1, 67);
f.Push(f.Self.Field(21));
L70:
host.Hit(1, 70);
f.Concat();
L71:
host.Hit(1, 71);
f.Push("' is invalid!");
L74:
host.Hit(1, 74);
f.Concat();
L75:
host.Hit(1, 75);
f.Invoke(host, 1, 0);
L80:
host.Hit(1, 80);
f.Push(0);
L81:
host.Hit(1, 81);
f.Result = f.Pop(); f.Done = true; return;
L82:
host.Hit(1, 82);
f.Push(f.Self.Field(22));
L85:
host.Hit(1, 85);
f.Invoke(host, 0, 34);
L90:
host.Hit(1, 90);
f.Push(unchecked((int)3L));
L95:
host.Hit(1, 95);
f.Subtract();
L96:
host.Hit(1, 96);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L97:
host.Hit(1, 97);
if (!Values.Truth(f.Peek())) goto L111;
L102:
host.Hit(1, 102);
f.Pop();
L103:
host.Hit(1, 103);
f.Push(f.Local(1));
L106:
host.Hit(1, 106);
f.Push(f.Self.Field(21));
L109:
host.Hit(1, 109);
f.CompareStrings();
L110:
host.Hit(1, 110);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L111:
host.Hit(1, 111);
if (!Values.Truth(f.Pop())) goto L118;
L116:
host.Hit(1, 116);
f.Push(1);
L117:
host.Hit(1, 117);
f.Result = f.Pop(); f.Done = true; return;
L118:
host.Hit(1, 118);
f.Push(f.Local(2));
L121:
host.Hit(1, 121);
f.Invoke(host, 0, 111);
L126:
host.Hit(1, 126);
f.Push(f.Self.Field(22));
L129:
host.Hit(1, 129);
f.Invoke(host, 0, 34);
L134:
host.Hit(1, 134);
f.Subtract();
L135:
host.Hit(1, 135);
f.Push(Values.Truth(f.Pop()) ? 1 : 0);
L136:
host.Hit(1, 136);
if (!Values.Truth(f.Pop())) goto L143;
L141:
host.Hit(1, 141);
f.Push(0);
L142:
host.Hit(1, 142);
f.Result = f.Pop(); f.Done = true; return;
L143:
host.Hit(1, 143);
f.Push(1);
L144:
host.Hit(1, 144);
f.Result = f.Pop(); f.Done = true; return;
}
static void E12(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 6: goto L6;
case 9: goto L9;
case 12: goto L12;
case 17: goto L17;
case 20: goto L20;
case 23: goto L23;
case 26: goto L26;
case 31: goto L31;
case 34: goto L34;
case 37: goto L37;
case 40: goto L40;
case 41: goto L41;
case 46: goto L46;
case 49: goto L49;
case 52: goto L52;
case 57: goto L57;
case 62: goto L62;
case 63: goto L63;
case 64: goto L64;
case 65: goto L65;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(12, 0);
f.Push(new ClassValue("TrainUtil"));
L3:
host.Hit(12, 3);
f.Push(f.Local(1));
L6:
host.Hit(12, 6);
f.Push(" ");
L9:
host.Hit(12, 9);
f.Push("-");
L12:
host.Hit(12, 12);
f.Invoke(host, 3, 0);
L17:
host.Hit(12, 17);
f.SetLocal(2, f.Pop());
L20:
host.Hit(12, 20);
f.Push(f.Local(0));
L23:
host.Hit(12, 23);
f.Push(f.Local(2));
L26:
host.Hit(12, 26);
f.Invoke(host, 1, 38);
L31:
host.Hit(12, 31);
f.Cast(host, "_GslScope83_a59366b8a940aac1_JunctionListItem");
L34:
host.Hit(12, 34);
f.SetLocal(3, f.Pop());
L37:
host.Hit(12, 37);
f.Push(f.Local(3));
L40:
host.Hit(12, 40);
f.Push(Values.Truth(f.Pop()) ? 1 : 0);
L41:
host.Hit(12, 41);
if (!Values.Truth(f.Pop())) goto L64;
L46:
host.Hit(12, 46);
f.Push(f.Local(3));
L49:
host.Hit(12, 49);
f.Push(f.Local(1));
L52:
host.Hit(12, 52);
f.Invoke(host, 1, 50);
L57:
host.Hit(12, 57);
if (!Values.Truth(f.Pop())) goto L64;
L62:
host.Hit(12, 62);
f.Push(1);
L63:
host.Hit(12, 63);
f.Result = f.Pop(); f.Done = true; return;
L64:
host.Hit(12, 64);
f.Push(0);
L65:
host.Hit(12, 65);
f.Result = f.Pop(); f.Done = true; return;
}
static void E13(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 1: goto L1;
case 4: goto L4;
case 7: goto L7;
case 10: goto L10;
case 11: goto L11;
case 12: goto L12;
case 13: goto L13;
case 18: goto L18;
case 21: goto L21;
case 24: goto L24;
case 25: goto L25;
case 28: goto L28;
case 31: goto L31;
case 34: goto L34;
case 35: goto L35;
case 40: goto L40;
case 41: goto L41;
case 42: goto L42;
case 45: goto L45;
case 48: goto L48;
case 53: goto L53;
case 54: goto L54;
case 59: goto L59;
case 60: goto L60;
case 61: goto L61;
case 64: goto L64;
case 65: goto L65;
case 66: goto L66;
case 69: goto L69;
case 70: goto L70;
case 75: goto L75;
case 76: goto L76;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(13, 0);
f.Push(0);
L1:
host.Hit(13, 1);
f.SetLocal(2, f.Pop());
L4:
host.Hit(13, 4);
f.Push(f.Local(2));
L7:
host.Hit(13, 7);
f.Push(f.Self.Field(11));
L10:
host.Hit(13, 10);
f.Push(Values.Array(f.Pop()).Count);
L11:
host.Hit(13, 11);
f.Subtract();
L12:
host.Hit(13, 12);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L13:
host.Hit(13, 13);
if (!Values.Truth(f.Pop())) goto L75;
L18:
host.Hit(13, 18);
f.Push(f.Self.Field(11));
L21:
host.Hit(13, 21);
f.Push(f.Local(2));
L24:
host.Hit(13, 24);
f.LoadArray();
L25:
host.Hit(13, 25);
f.Cast(host, "_GslScope83_a59366b8a940aac1_JunctionListItem");
L28:
host.Hit(13, 28);
f.SetLocal(3, f.Pop());
L31:
host.Hit(13, 31);
f.Push(f.Local(3));
L34:
host.Hit(13, 34);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L35:
host.Hit(13, 35);
if (!Values.Truth(f.Pop())) goto L42;
L40:
host.Hit(13, 40);
f.Push(0);
L41:
host.Hit(13, 41);
f.Result = f.Pop(); f.Done = true; return;
L42:
host.Hit(13, 42);
f.Push(f.Local(3));
L45:
host.Hit(13, 45);
f.Push(f.Local(1));
L48:
host.Hit(13, 48);
f.Invoke(host, 1, 50);
L53:
host.Hit(13, 53);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L54:
host.Hit(13, 54);
if (!Values.Truth(f.Pop())) goto L61;
L59:
host.Hit(13, 59);
f.Push(0);
L60:
host.Hit(13, 60);
f.Result = f.Pop(); f.Done = true; return;
L61:
host.Hit(13, 61);
f.Push(f.Local(2));
L64:
host.Hit(13, 64);
f.Push(f.Peek());
L65:
host.Hit(13, 65);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L66:
host.Hit(13, 66);
f.SetLocal(2, f.Pop());
L69:
host.Hit(13, 69);
f.Pop();
L70:
host.Hit(13, 70);
goto L4;
L75:
host.Hit(13, 75);
f.Push(1);
L76:
host.Hit(13, 76);
f.Result = f.Pop(); f.Done = true; return;
}
static void E14(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 1: goto L1;
case 4: goto L4;
case 7: goto L7;
case 10: goto L10;
case 11: goto L11;
case 12: goto L12;
case 13: goto L13;
case 18: goto L18;
case 21: goto L21;
case 24: goto L24;
case 25: goto L25;
case 28: goto L28;
case 31: goto L31;
case 34: goto L34;
case 35: goto L35;
case 40: goto L40;
case 41: goto L41;
case 42: goto L42;
case 45: goto L45;
case 48: goto L48;
case 53: goto L53;
case 58: goto L58;
case 59: goto L59;
case 60: goto L60;
case 63: goto L63;
case 64: goto L64;
case 65: goto L65;
case 68: goto L68;
case 69: goto L69;
case 74: goto L74;
case 75: goto L75;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(14, 0);
f.Push(0);
L1:
host.Hit(14, 1);
f.SetLocal(2, f.Pop());
L4:
host.Hit(14, 4);
f.Push(f.Local(2));
L7:
host.Hit(14, 7);
f.Push(f.Self.Field(11));
L10:
host.Hit(14, 10);
f.Push(Values.Array(f.Pop()).Count);
L11:
host.Hit(14, 11);
f.Subtract();
L12:
host.Hit(14, 12);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L13:
host.Hit(14, 13);
if (!Values.Truth(f.Pop())) goto L74;
L18:
host.Hit(14, 18);
f.Push(f.Self.Field(11));
L21:
host.Hit(14, 21);
f.Push(f.Local(2));
L24:
host.Hit(14, 24);
f.LoadArray();
L25:
host.Hit(14, 25);
f.Cast(host, "_GslScope83_a59366b8a940aac1_JunctionListItem");
L28:
host.Hit(14, 28);
f.SetLocal(3, f.Pop());
L31:
host.Hit(14, 31);
f.Push(f.Local(3));
L34:
host.Hit(14, 34);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L35:
host.Hit(14, 35);
if (!Values.Truth(f.Pop())) goto L42;
L40:
host.Hit(14, 40);
f.Push(0);
L41:
host.Hit(14, 41);
f.Result = f.Pop(); f.Done = true; return;
L42:
host.Hit(14, 42);
f.Push(f.Local(3));
L45:
host.Hit(14, 45);
f.Push(f.Local(1));
L48:
host.Hit(14, 48);
f.Invoke(host, 1, 50);
L53:
host.Hit(14, 53);
if (!Values.Truth(f.Pop())) goto L60;
L58:
host.Hit(14, 58);
f.Push(1);
L59:
host.Hit(14, 59);
f.Result = f.Pop(); f.Done = true; return;
L60:
host.Hit(14, 60);
f.Push(f.Local(2));
L63:
host.Hit(14, 63);
f.Push(f.Peek());
L64:
host.Hit(14, 64);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L65:
host.Hit(14, 65);
f.SetLocal(2, f.Pop());
L68:
host.Hit(14, 68);
f.Pop();
L69:
host.Hit(14, 69);
goto L4;
L74:
host.Hit(14, 74);
f.Push(0);
L75:
host.Hit(14, 75);
f.Result = f.Pop(); f.Done = true; return;
}
static void E16(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 1: goto L1;
case 4: goto L4;
case 5: goto L5;
case 8: goto L8;
case 11: goto L11;
case 14: goto L14;
case 17: goto L17;
case 20: goto L20;
case 23: goto L23;
case 28: goto L28;
case 33: goto L33;
case 52: goto L52;
case 55: goto L55;
case 58: goto L58;
case 61: goto L61;
case 66: goto L66;
case 71: goto L71;
case 76: goto L76;
case 79: goto L79;
case 82: goto L82;
case 85: goto L85;
case 88: goto L88;
case 91: goto L91;
case 92: goto L92;
case 97: goto L97;
case 100: goto L100;
case 103: goto L103;
case 108: goto L108;
case 111: goto L111;
case 114: goto L114;
case 117: goto L117;
case 120: goto L120;
case 123: goto L123;
case 128: goto L128;
case 133: goto L133;
case 138: goto L138;
case 141: goto L141;
case 146: goto L146;
case 151: goto L151;
case 152: goto L152;
case 155: goto L155;
case 158: goto L158;
case 163: goto L163;
case 168: goto L168;
case 173: goto L173;
case 174: goto L174;
case 177: goto L177;
case 182: goto L182;
case 183: goto L183;
case 188: goto L188;
case 189: goto L189;
case 192: goto L192;
case 195: goto L195;
case 200: goto L200;
case 205: goto L205;
case 210: goto L210;
case 211: goto L211;
case 214: goto L214;
case 217: goto L217;
case 222: goto L222;
case 225: goto L225;
case 228: goto L228;
case 233: goto L233;
case 236: goto L236;
case 239: goto L239;
case 242: goto L242;
case 245: goto L245;
case 248: goto L248;
case 253: goto L253;
case 258: goto L258;
case 263: goto L263;
case 268: goto L268;
case 269: goto L269;
case 272: goto L272;
case 277: goto L277;
case 282: goto L282;
case 287: goto L287;
case 290: goto L290;
case 295: goto L295;
case 300: goto L300;
case 303: goto L303;
case 306: goto L306;
case 311: goto L311;
case 316: goto L316;
case 319: goto L319;
case 324: goto L324;
case 329: goto L329;
case 332: goto L332;
case 337: goto L337;
case 340: goto L340;
case 345: goto L345;
case 346: goto L346;
case 349: goto L349;
case 352: goto L352;
case 355: goto L355;
case 358: goto L358;
case 361: goto L361;
case 364: goto L364;
case 369: goto L369;
case 374: goto L374;
case 379: goto L379;
case 382: goto L382;
case 387: goto L387;
case 390: goto L390;
case 391: goto L391;
case 396: goto L396;
case 397: goto L397;
case 400: goto L400;
case 403: goto L403;
case 408: goto L408;
case 411: goto L411;
case 416: goto L416;
case 417: goto L417;
case 420: goto L420;
case 423: goto L423;
case 426: goto L426;
case 429: goto L429;
case 432: goto L432;
case 435: goto L435;
case 440: goto L440;
case 445: goto L445;
case 450: goto L450;
case 451: goto L451;
case 454: goto L454;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(16, 0);
f.Push(1);
L1:
host.Hit(16, 1);
f.Self.Fields[17] = f.Pop();
L4:
host.Hit(16, 4);
f.Push(0);
L5:
host.Hit(16, 5);
f.SetLocal(1, f.Pop());
L8:
host.Hit(16, 8);
f.Push(f.Local(0));
L11:
host.Hit(16, 11);
f.Push(f.Local(0));
L14:
host.Hit(16, 14);
f.Cast(host, "GameObject");
L17:
host.Hit(16, 17);
f.Push("Timer");
L20:
host.Hit(16, 20);
f.Push("Tick");
L23:
host.Hit(16, 23);
f.Push(unchecked((int)0L));
L28:
host.Hit(16, 28);
f.Invoke(host, 4, 3);
L33:
host.Hit(16, 33);
f.Pc = 52; f.Waiting = new() { new WaitCase("Junction", "Toggled", 52), new WaitCase("Timer", "Tick", 268) }; return;
L52:
host.Hit(16, 52);
f.Cast(host, "Message");
L55:
host.Hit(16, 55);
f.SetLocal(2, f.Pop());
L58:
host.Hit(16, 58);
f.Push(f.Local(0));
L61:
host.Hit(16, 61);
f.Invoke(host, 0, 43);
L66:
host.Hit(16, 66);
if (!Values.Truth(f.Pop())) goto L76;
L71:
host.Hit(16, 71);
goto L450;
L76:
host.Hit(16, 76);
f.Push(f.Local(2));
L79:
host.Hit(16, 79);
f.Push(Values.Member(f.Pop(), 4));
L82:
host.Hit(16, 82);
f.Cast(host, "Junction");
L85:
host.Hit(16, 85);
f.SetLocal(3, f.Pop());
L88:
host.Hit(16, 88);
f.Push(f.Local(3));
L91:
host.Hit(16, 91);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L92:
host.Hit(16, 92);
if (!Values.Truth(f.Pop())) goto L138;
L97:
host.Hit(16, 97);
f.Push(new ClassValue("Interface"));
L100:
host.Hit(16, 100);
f.Push("# MultiJunctionAlignCheck.ThreadPollCondition> ERROR: Junction object reference failure.");
L103:
host.Hit(16, 103);
f.Invoke(host, 1, 0);
L108:
host.Hit(16, 108);
f.Push(f.Local(0));
L111:
host.Hit(16, 111);
f.Push(f.Local(0));
L114:
host.Hit(16, 114);
f.Cast(host, "GameObject");
L117:
host.Hit(16, 117);
f.Push("Timer");
L120:
host.Hit(16, 120);
f.Push("Tick");
L123:
host.Hit(16, 123);
f.Push(unchecked((int)0L));
L128:
host.Hit(16, 128);
f.Invoke(host, 4, 3);
L133:
host.Hit(16, 133);
goto L33;
L138:
host.Hit(16, 138);
f.Push(f.Self.Field(22));
L141:
host.Hit(16, 141);
f.Invoke(host, 0, 31);
L146:
host.Hit(16, 146);
if (!Values.Truth(f.Peek())) goto L168;
L151:
host.Hit(16, 151);
f.Pop();
L152:
host.Hit(16, 152);
f.Push(f.Self.Field(23));
L155:
host.Hit(16, 155);
f.Push(f.Local(3));
L158:
host.Hit(16, 158);
f.Invoke(host, 0, 67);
L163:
host.Hit(16, 163);
f.Invoke(host, 1, 67);
L168:
host.Hit(16, 168);
if (Values.Truth(f.Peek())) goto L205;
L173:
host.Hit(16, 173);
f.Pop();
L174:
host.Hit(16, 174);
f.Push(f.Self.Field(22));
L177:
host.Hit(16, 177);
f.Invoke(host, 0, 31);
L182:
host.Hit(16, 182);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L183:
host.Hit(16, 183);
if (!Values.Truth(f.Peek())) goto L205;
L188:
host.Hit(16, 188);
f.Pop();
L189:
host.Hit(16, 189);
f.Push(f.Self.Field(23));
L192:
host.Hit(16, 192);
f.Push(f.Local(3));
L195:
host.Hit(16, 195);
f.Invoke(host, 0, 67);
L200:
host.Hit(16, 200);
f.Invoke(host, 1, 68);
L205:
host.Hit(16, 205);
if (!Values.Truth(f.Pop())) goto L233;
L210:
host.Hit(16, 210);
f.Push(1);
L211:
host.Hit(16, 211);
f.SetLocal(1, f.Pop());
L214:
host.Hit(16, 214);
f.Push(f.Local(1));
L217:
host.Hit(16, 217);
if (!Values.Truth(f.Pop())) goto L233;
L222:
host.Hit(16, 222);
f.Push(new ClassValue("Interface"));
L225:
host.Hit(16, 225);
f.Push("# MultiJunctionAlignCheck.ThreadPollCondition> INFO: Junctions all set to required state, rule conditions satisfied!");
L228:
host.Hit(16, 228);
f.Invoke(host, 1, 0);
L233:
host.Hit(16, 233);
f.Push(f.Local(0));
L236:
host.Hit(16, 236);
f.Push(f.Local(0));
L239:
host.Hit(16, 239);
f.Cast(host, "GameObject");
L242:
host.Hit(16, 242);
f.Push("Timer");
L245:
host.Hit(16, 245);
f.Push("Tick");
L248:
host.Hit(16, 248);
f.Push(unchecked((int)0L));
L253:
host.Hit(16, 253);
f.Invoke(host, 4, 3);
L258:
host.Hit(16, 258);
goto L33;
L263:
host.Hit(16, 263);
goto L450;
L268:
host.Hit(16, 268);
f.Pop();
L269:
host.Hit(16, 269);
f.Push(f.Local(0));
L272:
host.Hit(16, 272);
f.Invoke(host, 0, 43);
L277:
host.Hit(16, 277);
if (!Values.Truth(f.Pop())) goto L287;
L282:
host.Hit(16, 282);
goto L450;
L287:
host.Hit(16, 287);
f.Push(f.Local(0));
L290:
host.Hit(16, 290);
f.Invoke(host, 0, 42);
L295:
host.Hit(16, 295);
if (!Values.Truth(f.Pop())) goto L316;
L300:
host.Hit(16, 300);
f.Push(new ClassValue("Interface"));
L303:
host.Hit(16, 303);
f.Push("# MultiJunctionAlignCheck.ThreadPollCondition> I have already been completed and is a run-once only rule!");
L306:
host.Hit(16, 306);
f.Invoke(host, 1, 0);
L311:
host.Hit(16, 311);
goto L450;
L316:
host.Hit(16, 316);
f.Push(f.Local(0));
L319:
host.Hit(16, 319);
f.Invoke(host, 0, 41);
L324:
host.Hit(16, 324);
if (!Values.Truth(f.Pop())) goto L379;
L329:
host.Hit(16, 329);
f.Push(f.Local(0));
L332:
host.Hit(16, 332);
f.Invoke(host, 0, 50);
L337:
host.Hit(16, 337);
f.Push(f.Local(0));
L340:
host.Hit(16, 340);
f.Invoke(host, 0, 58);
L345:
host.Hit(16, 345);
f.Push(0);
L346:
host.Hit(16, 346);
f.Self.Fields[25] = f.Pop();
L349:
host.Hit(16, 349);
f.Push(f.Local(0));
L352:
host.Hit(16, 352);
f.Push(f.Local(0));
L355:
host.Hit(16, 355);
f.Cast(host, "GameObject");
L358:
host.Hit(16, 358);
f.Push("Timer");
L361:
host.Hit(16, 361);
f.Push("Tick");
L364:
host.Hit(16, 364);
f.Push(unchecked((int)1065353216L));
L369:
host.Hit(16, 369);
f.Invoke(host, 4, 3);
L374:
host.Hit(16, 374);
goto L33;
L379:
host.Hit(16, 379);
f.Push(f.Local(1));
L382:
host.Hit(16, 382);
if (!Values.Truth(f.Pop())) goto L420;
L387:
host.Hit(16, 387);
f.Push(f.Self.Field(25));
L390:
host.Hit(16, 390);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L391:
host.Hit(16, 391);
if (!Values.Truth(f.Pop())) goto L416;
L396:
host.Hit(16, 396);
f.Push(1);
L397:
host.Hit(16, 397);
f.Self.Fields[25] = f.Pop();
L400:
host.Hit(16, 400);
f.Push(f.Local(0));
L403:
host.Hit(16, 403);
f.Invoke(host, 0, 58);
L408:
host.Hit(16, 408);
f.Push(f.Local(0));
L411:
host.Hit(16, 411);
f.Invoke(host, 0, 66);
L416:
host.Hit(16, 416);
f.Push(0);
L417:
host.Hit(16, 417);
f.SetLocal(1, f.Pop());
L420:
host.Hit(16, 420);
f.Push(f.Local(0));
L423:
host.Hit(16, 423);
f.Push(f.Local(0));
L426:
host.Hit(16, 426);
f.Cast(host, "GameObject");
L429:
host.Hit(16, 429);
f.Push("Timer");
L432:
host.Hit(16, 432);
f.Push("Tick");
L435:
host.Hit(16, 435);
f.Push(unchecked((int)1065353216L));
L440:
host.Hit(16, 440);
f.Invoke(host, 4, 3);
L445:
host.Hit(16, 445);
goto L33;
L450:
host.Hit(16, 450);
f.Push(0);
L451:
host.Hit(16, 451);
f.Self.Fields[17] = f.Pop();
L454:
host.Hit(16, 454);
f.Result = null; f.Done = true; return;
}
}

#endif
