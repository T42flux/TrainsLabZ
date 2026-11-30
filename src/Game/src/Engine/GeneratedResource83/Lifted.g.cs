#if !TRAINZLAB_PLAYER
// GENERATED from original GSL bytes. Do not hand edit.
#nullable enable
using TrainzLab.Engine.GeneratedScript83;
namespace TrainzLab.Engine.GeneratedResource83;
static partial class Lifted
{
public const string SourceSha256 = "b6cb6a208cab53cdfce0d4139a0e32af9a9b858a2b3c044ee77a3be18d0c6bd9";
public static readonly Dictionary<string,string?> Parents = new() { ["Asset"] = "GSObject", ["ConditionalScenarioBehavior"] = "ScenarioBehavior", ["Constructors"] = "ConstructorsBase", ["ConstructorsBase"] = null, ["GSObject"] = null, ["GameObject"] = "GSObject", ["HTMLPropertyGroup"] = "HTMLPropertyHandler", ["HTMLPropertyHandler"] = "GSObject", ["HTMLWindow"] = null, ["Interface"] = null, ["KUID"] = "GSObject", ["LoadHelperInfo"] = "HTMLPropertyHandler", ["MapObject"] = "MeshObject", ["MeshObject"] = "PropertyObject", ["Message"] = null, ["ProductFilter"] = "GSObject", ["ProductQueue"] = "GSObject", ["PropertyObject"] = null, ["PropertyValue"] = null, ["ResourceCheckInfo"] = "LoadHelperInfo", ["ResourceCheckRule"] = "ConditionalScenarioBehavior", ["Router"] = null, ["ScenarioBehavior"] = "TrainzGameObject", ["Soup"] = "GSObject", ["Str"] = null, ["StringTable"] = "GSObject", ["Trackside"] = "MapObject", ["TrainzGameObject"] = "GameObject", ["TrainzScriptBase"] = "TrainzGameObject", ["Vehicle"] = "Trackside", ["World"] = "TrainzScriptBase" };
public static readonly Dictionary<string, Dictionary<int,string>> Tables = new() {
["Asset"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$KUID@Asset::GetKUID()", [2] = "$string@Asset::GetLocalisedName()", [3] = "$string@Asset::GetCreatorName()", [5] = "$bool@Asset::IsCreatedByLocalUser()", [6] = "$bool@Asset::IsLocal()", [8] = "$bool@Asset::IsPayware()", [14] = "$Asset@Asset::FindAsset(string)", [15] = "$string@Asset::GetName()" },
["ConditionalScenarioBehavior"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$void@GameObject::SendMessage(GameObject,string,string)", [2] = "$void@GameObject::SendMessage(GameObject,string,string,GSObject)", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [5] = "$void@GameObject::ClearMessages(string,string)", [6] = "$void@GameObject::AddHandler(GameObject,string,string,string)", [8] = "$void@GameObject::Sleep(float)", [14] = "$SecurityToken@TrainzGameObject::IssueSecurityToken(KUID,string[])", [15] = "$SecurityToken@TrainzGameObject::IssueSecurityToken(SecurityToken,KUID,string[])", [65] = "$void@ConditionalScenarioBehavior::Pause(bool)" },
["Constructors"] = new() { [0] = "$Soup@ConstructorsBase::NewSoup()", [1] = "$KUIDList@ConstructorsBase::NewKUIDList()", [2] = "$Image@ConstructorsBase::NewImage()", [3] = "$ProductFilter@Constructors::NewProductFilter()", [5] = "$Menu@Constructors::NewMenu()", [6] = "$DriverCommands@Constructors::NewDriverCommands()", [8] = "$Asset@Constructors::GetTrainzAsset()" },
["ConstructorsBase"] = new() { [0] = "$Soup@ConstructorsBase::NewSoup()", [1] = "$KUIDList@ConstructorsBase::NewKUIDList()", [2] = "$Image@ConstructorsBase::NewImage()" },
["GSObject"] = new() { [0] = "$string@GSObject::GetGSClassName()" },
["GameObject"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$void@GameObject::SendMessage(GameObject,string,string)", [2] = "$void@GameObject::SendMessage(GameObject,string,string,GSObject)", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [5] = "$void@GameObject::ClearMessages(string,string)", [6] = "$void@GameObject::AddHandler(GameObject,string,string,string)", [8] = "$void@GameObject::Sleep(float)" },
["HTMLPropertyGroup"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$void@HTMLPropertyGroup::SetPrefix(string)", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [5] = "$string@HTMLPropertyHandler::HREF(string)", [6] = "$bool@HTMLPropertyHandler::PropMatchesPrefix(string,string)", [8] = "$string@HTMLPropertyGroup::GetDescriptionHTML()", [14] = "$string[]@HTMLPropertyGroup::GetPropertyElementList(string)", [15] = "$void@HTMLPropertyGroup::SetPropertyAttribute(string,string,PropertyValue)" },
["HTMLPropertyHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$void@HTMLPropertyHandler::SetPrefix(string)", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [5] = "$string@HTMLPropertyHandler::HREF(string)", [6] = "$bool@HTMLPropertyHandler::PropMatchesPrefix(string,string)", [8] = "$string@HTMLPropertyHandler::GetDescriptionHTML()", [14] = "$string[]@HTMLPropertyHandler::GetPropertyElementList(string)", [15] = "$void@HTMLPropertyHandler::SetPropertyAttribute(string,string,PropertyValue)" },
["HTMLWindow"] = new() { [0] = "$string@HTMLWindow::StartTable(string)", [1] = "$string@HTMLWindow::StartTable()", [2] = "$string@HTMLWindow::EndTable()", [3] = "$string@HTMLWindow::StartLink(string,string,string)", [5] = "$string@HTMLWindow::StartLink(string)", [6] = "$string@HTMLWindow::EndLink()", [8] = "$string@HTMLWindow::MakeLink(string,string,string)", [14] = "$string@HTMLWindow::MakeImage(string,bool)", [15] = "$string@HTMLWindow::MakeImage(string,bool,int)", [65] = "$string@HTMLWindow::GetPercentHTMLCode(BaseIndustry,ProductQueue,Asset)" },
["Interface"] = new() { [0] = "$void@Interface::Log(string)", [1] = "$void@Interface::Print(string)", [2] = "$void@Interface::ShowDriverButtonMenu(bool)", [3] = "$void@Interface::HighlightButtonBarElement(int,bool)", [5] = "$void@Interface::AdjustScore(int)", [6] = "$bool@Interface::GetOnScreenHelp()", [8] = "$void@Interface::ShowVehicleProductFilters(bool)", [14] = "$int@Interface::GetDisplayWidth()", [15] = "$int@Interface::GetDisplayHeight()" },
["KUID"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$string@KUID::GetName()", [2] = "$string@KUID::GetHTMLString()", [3] = "$string@KUID::GetLogString()", [5] = "$KUID@KUID::GetBaseKUID()" },
["LoadHelperInfo"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$void@HTMLPropertyHandler::SetPrefix(string)", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [5] = "$string@HTMLPropertyHandler::HREF(string)", [6] = "$bool@HTMLPropertyHandler::PropMatchesPrefix(string,string)", [8] = "$string@LoadHelperInfo::GetDescriptionHTML()", [14] = "$string[]@LoadHelperInfo::GetPropertyElementList(string)", [15] = "$void@HTMLPropertyHandler::SetPropertyAttribute(string,string,PropertyValue)" },
["MapObject"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [1] = "$Soup@PropertyObject::GetProperties()", [2] = "$string@PropertyObject::GetDescriptionHTML()", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)", [5] = "$string@PropertyObject::GetPropertyName(string)", [6] = "$string@PropertyObject::GetPropertyDescription(string)", [8] = "$string@PropertyObject::GetPropertyValue(string)", [14] = "$void@PropertyObject::PropertyBrowserRefresh(Browser)", [15] = "$void@PropertyObject::SetPropertyHandler(HTMLPropertyHandler)", [65] = "$ProductQueue@MapObject::GetQueue(string)" },
["MeshObject"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [1] = "$Soup@PropertyObject::GetProperties()", [2] = "$string@PropertyObject::GetDescriptionHTML()", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)", [5] = "$string@PropertyObject::GetPropertyName(string)", [6] = "$string@PropertyObject::GetPropertyDescription(string)", [8] = "$string@PropertyObject::GetPropertyValue(string)", [14] = "$void@PropertyObject::PropertyBrowserRefresh(Browser)", [15] = "$void@PropertyObject::SetPropertyHandler(HTMLPropertyHandler)" },
["ProductFilter"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$void@ProductFilter::Clear()", [2] = "$void@ProductFilter::CopyFilter(ProductFilter)", [3] = "$void@ProductFilter::AppendFilter(ProductFilter)", [5] = "$void@ProductFilter::AddProduct(Asset)", [6] = "$void@ProductFilter::RemoveProduct(Asset)", [8] = "$void@ProductFilter::RemoveProductCategory(Asset)", [14] = "$void@ProductFilter::AddSoup(Soup)", [15] = "$Soup@ProductFilter::GetAsSoup()" },
["ProductQueue"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$int@ProductQueue::GetQueueSize()", [2] = "$void@ProductQueue::SetQueueSize(int)", [3] = "$int@ProductQueue::GetQueuePerHour()", [5] = "$int@ProductQueue::GetQueueSpace()", [6] = "$int@ProductQueue::GetQueueCount()", [8] = "$int@ProductQueue::CountProductMatching(ProductFilter)", [14] = "$Asset[]@ProductQueue::GetProductList()", [15] = "$Asset@ProductQueue::GetProductCategory()" },
["PropertyObject"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [1] = "$Soup@PropertyObject::GetProperties()", [2] = "$string@PropertyObject::GetDescriptionHTML()", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)", [5] = "$string@PropertyObject::GetPropertyName(string)", [6] = "$string@PropertyObject::GetPropertyDescription(string)", [8] = "$string@PropertyObject::GetPropertyValue(string)", [14] = "$void@PropertyObject::PropertyBrowserRefresh(Browser)", [15] = "$void@PropertyObject::SetPropertyHandler(HTMLPropertyHandler)" },
["PropertyValue"] = new() { [0] = "$int@PropertyValue::GetType()", [1] = "$int@PropertyValue::AsInt()", [2] = "$float@PropertyValue::AsFloat()", [3] = "$string@PropertyValue::AsString()", [5] = "$int@PropertyValue::GetIndex()", [6] = "$void@PropertyValue::Set()", [8] = "$void@PropertyValue::Set(float)" },
["ResourceCheckInfo"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$void@HTMLPropertyHandler::SetPrefix(string)", [2] = "$string@HTMLPropertyHandler::GetPrefix()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [5] = "$string@HTMLPropertyHandler::HREF(string)", [6] = "$bool@HTMLPropertyHandler::PropMatchesPrefix(string,string)", [8] = "$string@ResourceCheckInfo::GetDescriptionHTML()", [14] = "$string[]@ResourceCheckInfo::GetPropertyElementList(string)", [15] = "$void@HTMLPropertyHandler::SetPropertyAttribute(string,string,PropertyValue)", [32] = "$bool@ResourceCheckInfo::DoesMatch()" },
["ResourceCheckRule"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$void@GameObject::SendMessage(GameObject,string,string)", [2] = "$void@GameObject::SendMessage(GameObject,string,string,GSObject)", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [5] = "$void@GameObject::ClearMessages(string,string)", [6] = "$void@GameObject::AddHandler(GameObject,string,string,string)", [8] = "$void@GameObject::Sleep(float)", [14] = "$SecurityToken@TrainzGameObject::IssueSecurityToken(KUID,string[])", [15] = "$SecurityToken@TrainzGameObject::IssueSecurityToken(SecurityToken,KUID,string[])", [65] = "$void@ConditionalScenarioBehavior::Pause(bool)" },
["Router"] = new() { [0] = "$GameObject@Router::GetGameObject(int)", [1] = "$GameObject@Router::GetForeignGameObject(int)", [2] = "$GameObject@Router::GetGameObject(string)", [3] = "$void@Router::PostMessage(int,int,string,string,float)" },
["ScenarioBehavior"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$void@GameObject::SendMessage(GameObject,string,string)", [2] = "$void@GameObject::SendMessage(GameObject,string,string,GSObject)", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [5] = "$void@GameObject::ClearMessages(string,string)", [6] = "$void@GameObject::AddHandler(GameObject,string,string,string)", [8] = "$void@GameObject::Sleep(float)", [14] = "$SecurityToken@TrainzGameObject::IssueSecurityToken(KUID,string[])", [15] = "$SecurityToken@TrainzGameObject::IssueSecurityToken(SecurityToken,KUID,string[])" },
["Soup"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$int@Soup::CountTags()", [2] = "$string@Soup::GetNamedTag(string)", [3] = "$Soup@Soup::GetNamedSoup(string)", [5] = "$string@Soup::GetIndexedTagName(int)", [6] = "$int@Soup::GetIndexForNamedTag(string)", [8] = "$int@Soup::GetNamedTagAsInt(string)", [14] = "$void@Soup::SetNamedTag(string,float)", [15] = "$void@Soup::SetNamedTag(string,int)" },
["Str"] = new() { [0] = "$void@Str::TrimLeft(string,string)", [1] = "$void@Str::TrimRight(string,string)", [2] = "$void@Str::Left(string,int)", [3] = "$void@Str::Right(string,int)", [5] = "$int@Str::ToInt(string)", [6] = "$float@Str::ToFloat(string)", [8] = "$void@Str::ToLower(string)", [14] = "$int@Str::Find(string,string,int)" },
["StringTable"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$string@StringTable::GetLanguage()", [2] = "$void@StringTable::ClearParams()", [3] = "$void@StringTable::SetParam(int,string)", [5] = "$string@StringTable::GetString0(string)", [6] = "$string@StringTable::GetString1(string,string)", [8] = "$string@StringTable::GetString3(string,string,string,string)", [14] = "$string@StringTable::GetString9(string,string,string,string,string,string,string,string,string,string)", [15] = "$string@StringTable::GetString10(string,string,string,string,string,string,string,string,string,string,string)" },
["Trackside"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [1] = "$Soup@PropertyObject::GetProperties()", [2] = "$string@PropertyObject::GetDescriptionHTML()", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)", [5] = "$string@PropertyObject::GetPropertyName(string)", [6] = "$string@PropertyObject::GetPropertyDescription(string)", [8] = "$string@PropertyObject::GetPropertyValue(string)", [14] = "$void@PropertyObject::PropertyBrowserRefresh(Browser)", [15] = "$void@PropertyObject::SetPropertyHandler(HTMLPropertyHandler)", [65] = "$ProductQueue@MapObject::GetQueue(string)" },
["TrainzGameObject"] = new() { [0] = "$string@GSObject::GetGSClassName()", [1] = "$void@GameObject::SendMessage(GameObject,string,string)", [2] = "$void@GameObject::SendMessage(GameObject,string,string,GSObject)", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [5] = "$void@GameObject::ClearMessages(string,string)", [6] = "$void@GameObject::AddHandler(GameObject,string,string,string)", [8] = "$void@GameObject::Sleep(float)", [14] = "$SecurityToken@TrainzGameObject::IssueSecurityToken(KUID,string[])", [15] = "$SecurityToken@TrainzGameObject::IssueSecurityToken(SecurityToken,KUID,string[])" },
["TrainzScriptBase"] = new() { [0] = "$Library@TrainzScriptBase::GetLibrary(KUID)", [1] = "$Asset@TrainzScriptBase::FindAsset(KUID)", [2] = "$Asset[]@TrainzScriptBase::GetAssetList(string)", [3] = "$Asset[]@TrainzScriptBase::GetAssetList(string,string)", [5] = "$Asset[]@TrainzScriptBase::FindUpdatedAssets()", [6] = "$float@TrainzScriptBase::GetSeconds()", [8] = "$int@TrainzScriptBase::GetSystemYear()", [14] = "$bool@TrainzScriptBase::OpenURL(string)", [15] = "$bool@TrainzScriptBase::DoesInstallationProvideRight(int)" },
["Vehicle"] = new() { [0] = "$void@Vehicle::SetProperties(Soup)", [1] = "$Soup@Vehicle::GetProperties()", [2] = "$string@Vehicle::GetDescriptionHTML()", [3] = "$string[]@Vehicle::GetPropertyElementList(string)", [5] = "$string@Vehicle::GetPropertyName(string)", [6] = "$string@Vehicle::GetPropertyDescription(string)", [8] = "$string@Vehicle::GetPropertyValue(string)", [14] = "$void@PropertyObject::PropertyBrowserRefresh(Browser)", [15] = "$void@PropertyObject::SetPropertyHandler(HTMLPropertyHandler)", [65] = "$ProductQueue@MapObject::GetQueue(string)" },
["World"] = new() { [0] = "$Library@TrainzScriptBase::GetLibrary(KUID)", [1] = "$Asset@TrainzScriptBase::FindAsset(KUID)", [2] = "$Asset[]@TrainzScriptBase::GetAssetList(string)", [3] = "$Asset[]@TrainzScriptBase::GetAssetList(string,string)", [5] = "$Asset[]@TrainzScriptBase::FindUpdatedAssets()", [6] = "$float@TrainzScriptBase::GetSeconds()", [8] = "$int@TrainzScriptBase::GetSystemYear()", [14] = "$bool@TrainzScriptBase::OpenURL(string)", [15] = "$bool@TrainzScriptBase::DoesInstallationProvideRight(int)", [65] = "$void@World::SetWeather(int,int)" },
};
public static Frame Create(string signature, Obj self, params object?[] args) => new(signature, self, args);
public static void Run(Frame f, Host host) { switch(f.Signature) {
case "$bool@ResourceCheckInfo::DoesMatch()": E9(f, host); return;
default: throw new InvalidOperationException("Untranslated method: " + f.Signature); } }
public static readonly HashSet<string> Signatures = new() { "$bool@ResourceCheckInfo::DoesMatch()" };
static void E9(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 6: goto L6;
case 11: goto L11;
case 14: goto L14;
case 17: goto L17;
case 20: goto L20;
case 21: goto L21;
case 26: goto L26;
case 29: goto L29;
case 32: goto L32;
case 37: goto L37;
case 40: goto L40;
case 43: goto L43;
case 44: goto L44;
case 49: goto L49;
case 52: goto L52;
case 57: goto L57;
case 58: goto L58;
case 59: goto L59;
case 60: goto L60;
case 65: goto L65;
case 68: goto L68;
case 69: goto L69;
case 74: goto L74;
case 75: goto L75;
case 78: goto L78;
case 79: goto L79;
case 80: goto L80;
case 81: goto L81;
case 86: goto L86;
case 89: goto L89;
case 92: goto L92;
case 95: goto L95;
case 96: goto L96;
case 99: goto L99;
case 100: goto L100;
case 103: goto L103;
case 104: goto L104;
case 107: goto L107;
case 108: goto L108;
case 111: goto L111;
case 112: goto L112;
case 113: goto L113;
case 116: goto L116;
case 117: goto L117;
case 122: goto L122;
case 123: goto L123;
case 124: goto L124;
case 127: goto L127;
case 132: goto L132;
case 135: goto L135;
case 136: goto L136;
case 139: goto L139;
case 142: goto L142;
case 145: goto L145;
case 146: goto L146;
case 147: goto L147;
case 148: goto L148;
case 153: goto L153;
case 156: goto L156;
case 159: goto L159;
case 160: goto L160;
case 165: goto L165;
case 168: goto L168;
case 173: goto L173;
case 174: goto L174;
case 175: goto L175;
case 180: goto L180;
case 183: goto L183;
case 188: goto L188;
case 191: goto L191;
case 194: goto L194;
case 197: goto L197;
case 200: goto L200;
case 201: goto L201;
case 206: goto L206;
case 209: goto L209;
case 214: goto L214;
case 215: goto L215;
case 218: goto L218;
case 221: goto L221;
case 226: goto L226;
case 229: goto L229;
case 230: goto L230;
case 231: goto L231;
case 236: goto L236;
case 237: goto L237;
case 240: goto L240;
case 241: goto L241;
case 246: goto L246;
case 247: goto L247;
case 250: goto L250;
case 253: goto L253;
case 258: goto L258;
case 261: goto L261;
case 262: goto L262;
case 263: goto L263;
case 268: goto L268;
case 271: goto L271;
case 274: goto L274;
case 277: goto L277;
case 278: goto L278;
case 281: goto L281;
case 282: goto L282;
case 285: goto L285;
case 286: goto L286;
case 289: goto L289;
case 290: goto L290;
case 293: goto L293;
case 296: goto L296;
case 301: goto L301;
case 302: goto L302;
case 303: goto L303;
case 306: goto L306;
case 307: goto L307;
case 310: goto L310;
case 311: goto L311;
case 312: goto L312;
case 315: goto L315;
case 316: goto L316;
case 319: goto L319;
case 324: goto L324;
case 325: goto L325;
case 328: goto L328;
case 329: goto L329;
case 334: goto L334;
case 335: goto L335;
case 336: goto L336;
case 339: goto L339;
case 340: goto L340;
case 341: goto L341;
case 344: goto L344;
case 345: goto L345;
case 350: goto L350;
case 351: goto L351;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(9, 0);
f.Push(new ClassValue("Router"));
L3:
host.Hit(9, 3);
f.Push(f.Self.Field(15));
L6:
host.Hit(9, 6);
f.Invoke(host, 1, 2);
L11:
host.Hit(9, 11);
f.Cast(host, "MapObject");
L14:
host.Hit(9, 14);
f.SetLocal(1, f.Pop());
L17:
host.Hit(9, 17);
f.Push(f.Local(1));
L20:
host.Hit(9, 20);
f.Push(Values.Truth(f.Pop()) ? 1 : 0);
L21:
host.Hit(9, 21);
if (!Values.Truth(f.Pop())) goto L350;
L26:
host.Hit(9, 26);
f.Push(f.Local(1));
L29:
host.Hit(9, 29);
f.Push(f.Self.Field(8));
L32:
host.Hit(9, 32);
f.Invoke(host, 1, 65);
L37:
host.Hit(9, 37);
f.SetLocal(2, f.Pop());
L40:
host.Hit(9, 40);
f.Push(f.Local(2));
L43:
host.Hit(9, 43);
f.Push(Values.Truth(f.Pop()) ? 1 : 0);
L44:
host.Hit(9, 44);
if (!Values.Truth(f.Pop())) goto L350;
L49:
host.Hit(9, 49);
f.Push(f.Local(2));
L52:
host.Hit(9, 52);
f.Invoke(host, 0, 6);
L57:
host.Hit(9, 57);
f.Push(0);
L58:
host.Hit(9, 58);
f.Subtract();
L59:
host.Hit(9, 59);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L60:
host.Hit(9, 60);
if (!Values.Truth(f.Pop())) goto L124;
L65:
host.Hit(9, 65);
f.Push(f.Self.Field(14));
L68:
host.Hit(9, 68);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L69:
host.Hit(9, 69);
if (!Values.Truth(f.Peek())) goto L81;
L74:
host.Hit(9, 74);
f.Pop();
L75:
host.Hit(9, 75);
f.Push(f.Self.Field(10));
L78:
host.Hit(9, 78);
f.Push(0);
L79:
host.Hit(9, 79);
f.Subtract();
L80:
host.Hit(9, 80);
f.Push(Values.Int(f.Pop()) > 0 ? 1 : 0);
L81:
host.Hit(9, 81);
if (!Values.Truth(f.Pop())) goto L124;
L86:
host.Hit(9, 86);
f.Push(new ClassValue("Interface"));
L89:
host.Hit(9, 89);
f.Push("# ResourceCheckInfo.DoesMatch> INFO: Queue '");
L92:
host.Hit(9, 92);
f.Push(f.Self.Field(8));
L95:
host.Hit(9, 95);
f.Concat();
L96:
host.Hit(9, 96);
f.Push("' in object '");
L99:
host.Hit(9, 99);
f.Concat();
L100:
host.Hit(9, 100);
f.Push(f.Self.Field(15));
L103:
host.Hit(9, 103);
f.Concat();
L104:
host.Hit(9, 104);
f.Push("' is empty and required amount is less than ");
L107:
host.Hit(9, 107);
f.Concat();
L108:
host.Hit(9, 108);
f.Push(f.Self.Field(10));
L111:
host.Hit(9, 111);
f.Push(Values.Int(f.Pop()).ToString(System.Globalization.CultureInfo.InvariantCulture));
L112:
host.Hit(9, 112);
f.Concat();
L113:
host.Hit(9, 113);
f.Push(", rule satisfied!");
L116:
host.Hit(9, 116);
f.Concat();
L117:
host.Hit(9, 117);
f.Invoke(host, 1, 0);
L122:
host.Hit(9, 122);
f.Push(1);
L123:
host.Hit(9, 123);
f.Result = f.Pop(); f.Done = true; return;
L124:
host.Hit(9, 124);
f.Push(f.Local(2));
L127:
host.Hit(9, 127);
f.Invoke(host, 0, 14);
L132:
host.Hit(9, 132);
f.SetLocal(3, f.Pop());
L135:
host.Hit(9, 135);
f.Push(0);
L136:
host.Hit(9, 136);
f.SetLocal(4, f.Pop());
L139:
host.Hit(9, 139);
f.Push(f.Local(4));
L142:
host.Hit(9, 142);
f.Push(f.Local(3));
L145:
host.Hit(9, 145);
f.Push(Values.Array(f.Pop()).Count);
L146:
host.Hit(9, 146);
f.Subtract();
L147:
host.Hit(9, 147);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L148:
host.Hit(9, 148);
if (!Values.Truth(f.Pop())) goto L350;
L153:
host.Hit(9, 153);
f.Push(f.Local(3));
L156:
host.Hit(9, 156);
f.Push(f.Local(4));
L159:
host.Hit(9, 159);
f.LoadArray();
L160:
host.Hit(9, 160);
f.Invoke(host, 0, 15);
L165:
host.Hit(9, 165);
f.Push(f.Self.Field(9));
L168:
host.Hit(9, 168);
f.Invoke(host, 0, 1);
L173:
host.Hit(9, 173);
f.CompareStrings();
L174:
host.Hit(9, 174);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L175:
host.Hit(9, 175);
if (!Values.Truth(f.Pop())) goto L336;
L180:
host.Hit(9, 180);
f.Push(new ClassValue("Constructors"));
L183:
host.Hit(9, 183);
f.Invoke(host, 0, 3);
L188:
host.Hit(9, 188);
f.SetLocal(5, f.Pop());
L191:
host.Hit(9, 191);
f.Push(f.Local(5));
L194:
host.Hit(9, 194);
f.Push(f.Local(3));
L197:
host.Hit(9, 197);
f.Push(f.Local(4));
L200:
host.Hit(9, 200);
f.LoadArray();
L201:
host.Hit(9, 201);
f.Invoke(host, 1, 5);
L206:
host.Hit(9, 206);
f.Push(f.Self.Field(14));
L209:
host.Hit(9, 209);
if (!Values.Truth(f.Peek())) goto L231;
L214:
host.Hit(9, 214);
f.Pop();
L215:
host.Hit(9, 215);
f.Push(f.Local(2));
L218:
host.Hit(9, 218);
f.Push(f.Local(5));
L221:
host.Hit(9, 221);
f.Invoke(host, 1, 8);
L226:
host.Hit(9, 226);
f.Push(f.Self.Field(10));
L229:
host.Hit(9, 229);
f.Subtract();
L230:
host.Hit(9, 230);
f.Push(Values.Int(f.Pop()) >= 0 ? 1 : 0);
L231:
host.Hit(9, 231);
if (Values.Truth(f.Peek())) goto L263;
L236:
host.Hit(9, 236);
f.Pop();
L237:
host.Hit(9, 237);
f.Push(f.Self.Field(14));
L240:
host.Hit(9, 240);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L241:
host.Hit(9, 241);
if (!Values.Truth(f.Peek())) goto L263;
L246:
host.Hit(9, 246);
f.Pop();
L247:
host.Hit(9, 247);
f.Push(f.Local(2));
L250:
host.Hit(9, 250);
f.Push(f.Local(5));
L253:
host.Hit(9, 253);
f.Invoke(host, 1, 8);
L258:
host.Hit(9, 258);
f.Push(f.Self.Field(10));
L261:
host.Hit(9, 261);
f.Subtract();
L262:
host.Hit(9, 262);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L263:
host.Hit(9, 263);
if (!Values.Truth(f.Pop())) goto L336;
L268:
host.Hit(9, 268);
f.Push(new ClassValue("Interface"));
L271:
host.Hit(9, 271);
f.Push("# ResourceCheckInfo.DoesMatch> INFO: Queue '");
L274:
host.Hit(9, 274);
f.Push(f.Self.Field(8));
L277:
host.Hit(9, 277);
f.Concat();
L278:
host.Hit(9, 278);
f.Push("' in object '");
L281:
host.Hit(9, 281);
f.Concat();
L282:
host.Hit(9, 282);
f.Push(f.Self.Field(15));
L285:
host.Hit(9, 285);
f.Concat();
L286:
host.Hit(9, 286);
f.Push("' has ");
L289:
host.Hit(9, 289);
f.Concat();
L290:
host.Hit(9, 290);
f.Push(f.Local(2));
L293:
host.Hit(9, 293);
f.Push(f.Local(5));
L296:
host.Hit(9, 296);
f.Invoke(host, 1, 8);
L301:
host.Hit(9, 301);
f.Push(Values.Int(f.Pop()).ToString(System.Globalization.CultureInfo.InvariantCulture));
L302:
host.Hit(9, 302);
f.Concat();
L303:
host.Hit(9, 303);
f.Push(" (less than ");
L306:
host.Hit(9, 306);
f.Concat();
L307:
host.Hit(9, 307);
f.Push(f.Self.Field(10));
L310:
host.Hit(9, 310);
f.Push(Values.Int(f.Pop()).ToString(System.Globalization.CultureInfo.InvariantCulture));
L311:
host.Hit(9, 311);
f.Concat();
L312:
host.Hit(9, 312);
f.Push(") '");
L315:
host.Hit(9, 315);
f.Concat();
L316:
host.Hit(9, 316);
f.Push(f.Self.Field(9));
L319:
host.Hit(9, 319);
f.Invoke(host, 0, 1);
L324:
host.Hit(9, 324);
f.Concat();
L325:
host.Hit(9, 325);
f.Push("' products, rule condition satisfied");
L328:
host.Hit(9, 328);
f.Concat();
L329:
host.Hit(9, 329);
f.Invoke(host, 1, 0);
L334:
host.Hit(9, 334);
f.Push(1);
L335:
host.Hit(9, 335);
f.Result = f.Pop(); f.Done = true; return;
L336:
host.Hit(9, 336);
f.Push(f.Local(4));
L339:
host.Hit(9, 339);
f.Push(f.Peek());
L340:
host.Hit(9, 340);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L341:
host.Hit(9, 341);
f.SetLocal(4, f.Pop());
L344:
host.Hit(9, 344);
f.Pop();
L345:
host.Hit(9, 345);
goto L139;
L350:
host.Hit(9, 350);
f.Push(0);
L351:
host.Hit(9, 351);
f.Result = f.Pop(); f.Done = true; return;
}
}

#endif
