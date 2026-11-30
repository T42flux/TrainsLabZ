#if !TRAINZLAB_PLAYER
// GENERATED from original GSL bytes. Do not hand edit.
#nullable enable
namespace TrainzLab.Engine.GeneratedStopStart89;
static partial class Lifted
{
public const string SourceSha256 = "0c2e0b54a03015f047786b2816a91a8f2e084052d18b86d333dfd8da0411c31c";
public static readonly Dictionary<string,string?> Parents = new() { ["Asset"] = "GSObject", ["CheckBoxHandler"] = "GenericBoolHandler", ["ConditionalScenarioBehavior"] = "ScenarioBehavior", ["ConfigAssetHandler"] = "HTMLPropertyHandler", ["GSObject"] = null, ["GameObject"] = "GSObject", ["GenericBoolHandler"] = "ConfigAssetHandler", ["HTMLPropertyGroup"] = "HTMLPropertyHandler", ["HTMLPropertyHandler"] = "GSObject", ["Interface"] = null, ["Message"] = null, ["PropertyObject"] = null, ["ScenarioBehavior"] = "TrainzGameObject", ["Train"] = "GameObject", ["TrainHelperInfo"] = "HTMLPropertyGroup", ["TrainzGameObject"] = "GameObject", ["TrainzScriptBase"] = "TrainzGameObject", ["WaitTrainStopStart"] = "ConditionalScenarioBehavior", ["World"] = "TrainzScriptBase" };
public static readonly Dictionary<string, Dictionary<int,string>> Tables = new() {
["Asset"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@Asset::GetCreatorName()", [5] = "$bool@Asset::IsCreatedByLocalUser()", [7] = "$bool@Asset::IsBuiltIn()", [31] = "$Soup@Asset::GetSessionRuleData(string)" },
["CheckBoxHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [5] = "$string@HTMLPropertyHandler::HREF(string)", [7] = "$string@HTMLPropertyHandler::PropStripPrefix(string,string)", [31] = "$bool@GenericBoolHandler::GetBoolValue()", [40] = "$void@GenericBoolHandler::SetProperties(Soup)", [41] = "$void@GenericBoolHandler::SetPropertyAttribute(string,string,PropertyValue)", [42] = "$PropertyValue@GenericBoolHandler::GetPropertyAttribute(string,string)", [43] = "$void@CheckBoxHandler::Init(Asset,string)" },
["ConditionalScenarioBehavior"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [5] = "$void@GameObject::ClearMessages(string,string)", [7] = "$void@GameObject::Sniff(GameObject,string,string,bool)", [31] = "$void@PropertyObject::SetPropertyValue(string,float)", [40] = "$void@ScenarioBehavior::SetComplete(bool)", [41] = "$bool@ScenarioBehavior::IsComplete()", [42] = "$bool@ScenarioBehavior::WasComplete()", [43] = "$bool@ScenarioBehavior::IsPaused()", [50] = "$void@ScenarioBehavior::Reset()", [58] = "$void@ConditionalScenarioBehavior::ResetChildren()", [66] = "$void@ConditionalScenarioBehavior::UnpauseChildren()" },
["ConfigAssetHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [5] = "$string@HTMLPropertyHandler::HREF(string)", [7] = "$string@HTMLPropertyHandler::PropStripPrefix(string,string)" },
["GSObject"] = new() { [0] = "$string@GSObject::GetGSClassName()" },
["GameObject"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [5] = "$void@GameObject::ClearMessages(string,string)", [7] = "$void@GameObject::Sniff(GameObject,string,string,bool)" },
["GenericBoolHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [5] = "$string@HTMLPropertyHandler::HREF(string)", [7] = "$string@HTMLPropertyHandler::PropStripPrefix(string,string)", [31] = "$bool@GenericBoolHandler::GetBoolValue()", [40] = "$void@GenericBoolHandler::SetProperties(Soup)", [41] = "$void@GenericBoolHandler::SetPropertyAttribute(string,string,PropertyValue)", [42] = "$PropertyValue@GenericBoolHandler::GetPropertyAttribute(string,string)" },
["HTMLPropertyGroup"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [5] = "$string@HTMLPropertyHandler::HREF(string)", [7] = "$string@HTMLPropertyHandler::PropStripPrefix(string,string)", [31] = "$string[]@HTMLPropertyGroup::GetPropertyElementList(string)" },
["HTMLPropertyHandler"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [5] = "$string@HTMLPropertyHandler::HREF(string)", [7] = "$string@HTMLPropertyHandler::PropStripPrefix(string,string)" },
["Interface"] = new() { [0] = "$void@Interface::Log(string)", [3] = "$void@Interface::HighlightButtonBarElement(int,bool)", [5] = "$void@Interface::AdjustScore(int)", [7] = "$void@Interface::ShowOnScreenHelp(bool)", [31] = "$bool@Interface::GetDecoupleMode()", [40] = "$void@Interface::SetElementProperty(string,string,string)", [41] = "$string@Interface::GetElementProperty(string,string)", [42] = "$string@Interface::GetTimeStamp()", [43] = "$GSTrackSearch@Interface::GetClickTrackSearch()" },
["PropertyObject"] = new() { [0] = "$void@PropertyObject::SetProperties(Soup)", [3] = "$string[]@PropertyObject::GetPropertyElementList(string)", [5] = "$string@PropertyObject::GetPropertyName(string)", [7] = "$string@PropertyObject::GetPropertyType(string)" },
["ScenarioBehavior"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [5] = "$void@GameObject::ClearMessages(string,string)", [7] = "$void@GameObject::Sniff(GameObject,string,string,bool)", [31] = "$void@PropertyObject::SetPropertyValue(string,float)", [40] = "$void@ScenarioBehavior::SetComplete(bool)", [41] = "$bool@ScenarioBehavior::IsComplete()", [42] = "$bool@ScenarioBehavior::WasComplete()", [43] = "$bool@ScenarioBehavior::IsPaused()", [50] = "$void@ScenarioBehavior::Reset()" },
["Train"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [5] = "$void@GameObject::ClearMessages(string,string)", [7] = "$void@GameObject::Sniff(GameObject,string,string,bool)", [31] = "$void@Train::AddVelocity(float)", [40] = "$void@Train::SetTrainBrakes(float)", [41] = "$float@Train::GetTrainBrakes()", [42] = "$void@Train::SetDynamicBrakeMode(int)", [43] = "$bool@Train::GetHeadlightState()", [50] = "$int@Train::GetPantographState()", [58] = "$MapObject[]@Train::TrackSearch(bool,float)", [66] = "$void@Train::MarkAdvisoryLimit()", [68] = "$float@Train::GetAdvisoryLimit2()", [69] = "$void@Train::SetTrainLimitMonitorLinear(GameObject,string,float,float,float,float)", [76] = "$void@Train::SetAutopilotTarget(Trackside)" },
["TrainHelperInfo"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$string@HTMLPropertyHandler::Prop(string)", [5] = "$string@HTMLPropertyHandler::HREF(string)", [7] = "$string@HTMLPropertyHandler::PropStripPrefix(string,string)", [31] = "$string[]@HTMLPropertyGroup::GetPropertyElementList(string)", [40] = "$bool@TrainHelperInfo::DoesMatch(Train)", [41] = "$bool@TrainHelperInfo::DoesFilterTrains()", [42] = "$void@TrainHelperInfo::Init()", [43] = "$string@TrainHelperInfo::GetDescriptionHTML()", [50] = "$bool@TrainHelperInfo::DoesMatchVehicles(Train)" },
["TrainzGameObject"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [5] = "$void@GameObject::ClearMessages(string,string)", [7] = "$void@GameObject::Sniff(GameObject,string,string,bool)" },
["TrainzScriptBase"] = new() { [0] = "$Library@TrainzScriptBase::GetLibrary(KUID)", [3] = "$Asset[]@TrainzScriptBase::GetAssetList(string,string)", [5] = "$Asset[]@TrainzScriptBase::FindUpdatedAssets()", [7] = "$float@TrainzScriptBase::GetNormalizedSystemTime()" },
["WaitTrainStopStart"] = new() { [0] = "$string@GSObject::GetGSClassName()", [3] = "$void@GameObject::PostMessage(GameObject,string,string,float)", [5] = "$void@GameObject::ClearMessages(string,string)", [7] = "$void@GameObject::Sniff(GameObject,string,string,bool)", [31] = "$void@PropertyObject::SetPropertyValue(string,float)", [40] = "$void@ScenarioBehavior::SetComplete(bool)", [41] = "$bool@ScenarioBehavior::IsComplete()", [42] = "$bool@ScenarioBehavior::WasComplete()", [43] = "$bool@ScenarioBehavior::IsPaused()", [50] = "$void@ScenarioBehavior::Reset()", [58] = "$void@ConditionalScenarioBehavior::ResetChildren()", [62] = "$void@WaitTrainStopStart::ThreadPollCondition()", [66] = "$void@ConditionalScenarioBehavior::UnpauseChildren()", [68] = "$void@WaitTrainStopStart::SniffTrains(bool)", [69] = "$bool@WaitTrainStopStart::ValidateTrain(Message)", [71] = "$void@WaitTrainStopStart::ThreadPollCondition()" },
["World"] = new() { [0] = "$Library@TrainzScriptBase::GetLibrary(KUID)", [3] = "$Asset[]@TrainzScriptBase::GetAssetList(string,string)", [5] = "$Asset[]@TrainzScriptBase::FindUpdatedAssets()", [7] = "$float@TrainzScriptBase::GetNormalizedSystemTime()", [31] = "$void@World::DeleteTrain(Train)", [40] = "$int@World::GetCameraMode()", [41] = "$void@World::UserSetCameraMode(int)", [42] = "$bool@World::UserSetCamera(GameObject)", [43] = "$void@World::SetCameraAngle(float,float,float)", [50] = "$int@World::GetGameYear()", [58] = "$float@World::GetBadWeatherFog()", [66] = "$float@World::PlaySound(string,float,float,float,GameObject,string)", [68] = "$float@World::PlaySound(Asset,string,float,float,float,GameObject,string)", [69] = "$float@World::Play2DSound(string)", [76] = "$Train[]@World::GetTrainList()" },
};
public static Frame Create(string signature, Obj self, params object?[] args) => new(signature, self, args);
public static void Run(Frame f, Host host) { switch(f.Signature) {
case "$void@WaitTrainStopStart::ThreadPollCondition()": E1(f, host); return;
case "$bool@WaitTrainStopStart::ValidateTrain(Message)": E2(f, host); return;
case "$void@WaitTrainStopStart::SniffTrains(bool)": E3(f, host); return;
default: throw new InvalidOperationException("Untranslated method: " + f.Signature); } }
public static readonly HashSet<string> Signatures = new() { "$void@WaitTrainStopStart::ThreadPollCondition()", "$bool@WaitTrainStopStart::ValidateTrain(Message)", "$void@WaitTrainStopStart::SniffTrains(bool)" };
static void E1(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 4: goto L4;
case 9: goto L9;
case 10: goto L10;
case 13: goto L13;
case 16: goto L16;
case 17: goto L17;
case 22: goto L22;
case 25: goto L25;
case 28: goto L28;
case 31: goto L31;
case 34: goto L34;
case 37: goto L37;
case 42: goto L42;
case 47: goto L47;
case 66: goto L66;
case 69: goto L69;
case 72: goto L72;
case 75: goto L75;
case 80: goto L80;
case 85: goto L85;
case 90: goto L90;
case 93: goto L93;
case 96: goto L96;
case 101: goto L101;
case 106: goto L106;
case 107: goto L107;
case 110: goto L110;
case 115: goto L115;
case 116: goto L116;
case 119: goto L119;
case 122: goto L122;
case 125: goto L125;
case 128: goto L128;
case 133: goto L133;
case 136: goto L136;
case 139: goto L139;
case 142: goto L142;
case 145: goto L145;
case 148: goto L148;
case 153: goto L153;
case 158: goto L158;
case 163: goto L163;
case 168: goto L168;
case 169: goto L169;
case 172: goto L172;
case 177: goto L177;
case 182: goto L182;
case 187: goto L187;
case 190: goto L190;
case 195: goto L195;
case 200: goto L200;
case 201: goto L201;
case 204: goto L204;
case 209: goto L209;
case 214: goto L214;
case 217: goto L217;
case 220: goto L220;
case 225: goto L225;
case 230: goto L230;
case 233: goto L233;
case 238: goto L238;
case 243: goto L243;
case 246: goto L246;
case 251: goto L251;
case 254: goto L254;
case 259: goto L259;
case 260: goto L260;
case 263: goto L263;
case 266: goto L266;
case 269: goto L269;
case 272: goto L272;
case 277: goto L277;
case 280: goto L280;
case 283: goto L283;
case 286: goto L286;
case 289: goto L289;
case 292: goto L292;
case 297: goto L297;
case 302: goto L302;
case 307: goto L307;
case 310: goto L310;
case 315: goto L315;
case 318: goto L318;
case 319: goto L319;
case 324: goto L324;
case 325: goto L325;
case 328: goto L328;
case 331: goto L331;
case 336: goto L336;
case 339: goto L339;
case 344: goto L344;
case 345: goto L345;
case 348: goto L348;
case 351: goto L351;
case 354: goto L354;
case 357: goto L357;
case 362: goto L362;
case 365: goto L365;
case 368: goto L368;
case 371: goto L371;
case 374: goto L374;
case 377: goto L377;
case 382: goto L382;
case 387: goto L387;
case 392: goto L392;
case 395: goto L395;
case 398: goto L398;
case 401: goto L401;
case 406: goto L406;
case 409: goto L409;
case 410: goto L410;
case 415: goto L415;
case 416: goto L416;
case 419: goto L419;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(1, 0);
f.Push(f.Local(0));
L3:
host.Hit(1, 3);
f.Push(0);
L4:
host.Hit(1, 4);
f.Invoke(host, 1, 40);
L9:
host.Hit(1, 9);
f.Push(0);
L10:
host.Hit(1, 10);
f.SetLocal(1, f.Pop());
L13:
host.Hit(1, 13);
f.Push(f.Local(0));
L16:
host.Hit(1, 16);
f.Push(1);
L17:
host.Hit(1, 17);
f.Invoke(host, 1, 68);
L22:
host.Hit(1, 22);
f.Push(f.Local(0));
L25:
host.Hit(1, 25);
f.Push(f.Local(0));
L28:
host.Hit(1, 28);
f.Cast(host, "GameObject");
L31:
host.Hit(1, 31);
f.Push("Timer");
L34:
host.Hit(1, 34);
f.Push("Tick");
L37:
host.Hit(1, 37);
f.Push(unchecked((int)0L));
L42:
host.Hit(1, 42);
f.Invoke(host, 4, 3);
L47:
host.Hit(1, 47);
f.Pc = 66; f.Waiting = new() { new WaitCase("Train", "", 66), new WaitCase("Timer", "Tick", 168) }; return;
L66:
host.Hit(1, 66);
f.Cast(host, "Message");
L69:
host.Hit(1, 69);
f.SetLocal(2, f.Pop());
L72:
host.Hit(1, 72);
f.Push(f.Local(0));
L75:
host.Hit(1, 75);
f.Invoke(host, 0, 43);
L80:
host.Hit(1, 80);
if (!Values.Truth(f.Pop())) goto L90;
L85:
host.Hit(1, 85);
goto L392;
L90:
host.Hit(1, 90);
f.Push(f.Local(0));
L93:
host.Hit(1, 93);
f.Push(f.Local(2));
L96:
host.Hit(1, 96);
f.Invoke(host, 1, 69);
L101:
host.Hit(1, 101);
if (!Values.Truth(f.Pop())) goto L115;
L106:
host.Hit(1, 106);
f.Push(1);
L107:
host.Hit(1, 107);
f.SetLocal(1, f.Pop());
L110:
host.Hit(1, 110);
goto L119;
L115:
host.Hit(1, 115);
f.Push(0);
L116:
host.Hit(1, 116);
f.SetLocal(1, f.Pop());
L119:
host.Hit(1, 119);
f.Push(f.Local(0));
L122:
host.Hit(1, 122);
f.Push("Timer");
L125:
host.Hit(1, 125);
f.Push("Tick");
L128:
host.Hit(1, 128);
f.Invoke(host, 2, 5);
L133:
host.Hit(1, 133);
f.Push(f.Local(0));
L136:
host.Hit(1, 136);
f.Push(f.Local(0));
L139:
host.Hit(1, 139);
f.Cast(host, "GameObject");
L142:
host.Hit(1, 142);
f.Push("Timer");
L145:
host.Hit(1, 145);
f.Push("Tick");
L148:
host.Hit(1, 148);
f.Push(unchecked((int)0L));
L153:
host.Hit(1, 153);
f.Invoke(host, 4, 3);
L158:
host.Hit(1, 158);
goto L47;
L163:
host.Hit(1, 163);
goto L392;
L168:
host.Hit(1, 168);
f.Pop();
L169:
host.Hit(1, 169);
f.Push(f.Local(0));
L172:
host.Hit(1, 172);
f.Invoke(host, 0, 43);
L177:
host.Hit(1, 177);
if (!Values.Truth(f.Pop())) goto L187;
L182:
host.Hit(1, 182);
goto L392;
L187:
host.Hit(1, 187);
f.Push(f.Local(0));
L190:
host.Hit(1, 190);
f.Invoke(host, 0, 42);
L195:
host.Hit(1, 195);
if (!Values.Truth(f.Peek())) goto L209;
L200:
host.Hit(1, 200);
f.Pop();
L201:
host.Hit(1, 201);
f.Push(f.Self.Field(21));
L204:
host.Hit(1, 204);
f.Invoke(host, 0, 31);
L209:
host.Hit(1, 209);
if (!Values.Truth(f.Pop())) goto L230;
L214:
host.Hit(1, 214);
f.Push(new ClassValue("Interface"));
L217:
host.Hit(1, 217);
f.Push("# WaitTrainStopStart.ThreadPollCondition> Rule has already completed and is a run once-only rule!");
L220:
host.Hit(1, 220);
f.Invoke(host, 1, 0);
L225:
host.Hit(1, 225);
goto L392;
L230:
host.Hit(1, 230);
f.Push(f.Local(0));
L233:
host.Hit(1, 233);
f.Invoke(host, 0, 41);
L238:
host.Hit(1, 238);
if (!Values.Truth(f.Pop())) goto L307;
L243:
host.Hit(1, 243);
f.Push(f.Local(0));
L246:
host.Hit(1, 246);
f.Invoke(host, 0, 50);
L251:
host.Hit(1, 251);
f.Push(f.Local(0));
L254:
host.Hit(1, 254);
f.Invoke(host, 0, 58);
L259:
host.Hit(1, 259);
f.Push(0);
L260:
host.Hit(1, 260);
f.Self.Fields[25] = f.Pop();
L263:
host.Hit(1, 263);
f.Push(f.Local(0));
L266:
host.Hit(1, 266);
f.Push("Timer");
L269:
host.Hit(1, 269);
f.Push("Tick");
L272:
host.Hit(1, 272);
f.Invoke(host, 2, 5);
L277:
host.Hit(1, 277);
f.Push(f.Local(0));
L280:
host.Hit(1, 280);
f.Push(f.Local(0));
L283:
host.Hit(1, 283);
f.Cast(host, "GameObject");
L286:
host.Hit(1, 286);
f.Push("Timer");
L289:
host.Hit(1, 289);
f.Push("Tick");
L292:
host.Hit(1, 292);
f.Push(unchecked((int)1065353216L));
L297:
host.Hit(1, 297);
f.Invoke(host, 4, 3);
L302:
host.Hit(1, 302);
goto L47;
L307:
host.Hit(1, 307);
f.Push(f.Local(1));
L310:
host.Hit(1, 310);
if (!Values.Truth(f.Pop())) goto L348;
L315:
host.Hit(1, 315);
f.Push(f.Self.Field(25));
L318:
host.Hit(1, 318);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L319:
host.Hit(1, 319);
if (!Values.Truth(f.Pop())) goto L344;
L324:
host.Hit(1, 324);
f.Push(1);
L325:
host.Hit(1, 325);
f.Self.Fields[25] = f.Pop();
L328:
host.Hit(1, 328);
f.Push(f.Local(0));
L331:
host.Hit(1, 331);
f.Invoke(host, 0, 58);
L336:
host.Hit(1, 336);
f.Push(f.Local(0));
L339:
host.Hit(1, 339);
f.Invoke(host, 0, 66);
L344:
host.Hit(1, 344);
f.Push(0);
L345:
host.Hit(1, 345);
f.SetLocal(1, f.Pop());
L348:
host.Hit(1, 348);
f.Push(f.Local(0));
L351:
host.Hit(1, 351);
f.Push("Timer");
L354:
host.Hit(1, 354);
f.Push("Tick");
L357:
host.Hit(1, 357);
f.Invoke(host, 2, 5);
L362:
host.Hit(1, 362);
f.Push(f.Local(0));
L365:
host.Hit(1, 365);
f.Push(f.Local(0));
L368:
host.Hit(1, 368);
f.Cast(host, "GameObject");
L371:
host.Hit(1, 371);
f.Push("Timer");
L374:
host.Hit(1, 374);
f.Push("Tick");
L377:
host.Hit(1, 377);
f.Push(unchecked((int)1065353216L));
L382:
host.Hit(1, 382);
f.Invoke(host, 4, 3);
L387:
host.Hit(1, 387);
goto L47;
L392:
host.Hit(1, 392);
f.Push(f.Local(0));
L395:
host.Hit(1, 395);
f.Push("Timer");
L398:
host.Hit(1, 398);
f.Push("Tick");
L401:
host.Hit(1, 401);
f.Invoke(host, 2, 5);
L406:
host.Hit(1, 406);
f.Push(f.Local(0));
L409:
host.Hit(1, 409);
f.Push(0);
L410:
host.Hit(1, 410);
f.Invoke(host, 1, 68);
L415:
host.Hit(1, 415);
f.Push(0);
L416:
host.Hit(1, 416);
f.Self.Fields[17] = f.Pop();
L419:
host.Hit(1, 419);
f.Result = null; f.Done = true; return;
}
static void E2(Frame f, Host host)
{
switch(f.Pc) {
case 0: goto L0;
case 3: goto L3;
case 6: goto L6;
case 9: goto L9;
case 12: goto L12;
case 15: goto L15;
case 16: goto L16;
case 21: goto L21;
case 22: goto L22;
case 23: goto L23;
case 26: goto L26;
case 29: goto L29;
case 34: goto L34;
case 35: goto L35;
case 40: goto L40;
case 41: goto L41;
case 42: goto L42;
case 45: goto L45;
case 50: goto L50;
case 55: goto L55;
case 56: goto L56;
case 59: goto L59;
case 62: goto L62;
case 65: goto L65;
case 66: goto L66;
case 67: goto L67;
case 72: goto L72;
case 75: goto L75;
case 78: goto L78;
case 83: goto L83;
case 84: goto L84;
case 85: goto L85;
case 88: goto L88;
case 93: goto L93;
case 94: goto L94;
case 99: goto L99;
case 100: goto L100;
case 103: goto L103;
case 106: goto L106;
case 109: goto L109;
case 110: goto L110;
case 111: goto L111;
case 116: goto L116;
case 119: goto L119;
case 122: goto L122;
case 127: goto L127;
case 128: goto L128;
case 129: goto L129;
case 130: goto L130;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(2, 0);
f.Push(f.Local(1));
L3:
host.Hit(2, 3);
f.Push(Values.Member(f.Pop(), 4));
L6:
host.Hit(2, 6);
f.Cast(host, "Train");
L9:
host.Hit(2, 9);
f.SetLocal(2, f.Pop());
L12:
host.Hit(2, 12);
f.Push(f.Local(2));
L15:
host.Hit(2, 15);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L16:
host.Hit(2, 16);
if (!Values.Truth(f.Pop())) goto L23;
L21:
host.Hit(2, 21);
f.Push(0);
L22:
host.Hit(2, 22);
f.Result = f.Pop(); f.Done = true; return;
L23:
host.Hit(2, 23);
f.Push(f.Self.Field(23));
L26:
host.Hit(2, 26);
f.Push(f.Local(2));
L29:
host.Hit(2, 29);
f.Invoke(host, 1, 40);
L34:
host.Hit(2, 34);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L35:
host.Hit(2, 35);
if (!Values.Truth(f.Pop())) goto L42;
L40:
host.Hit(2, 40);
f.Push(0);
L41:
host.Hit(2, 41);
f.Result = f.Pop(); f.Done = true; return;
L42:
host.Hit(2, 42);
f.Push(f.Self.Field(22));
L45:
host.Hit(2, 45);
f.Invoke(host, 0, 31);
L50:
host.Hit(2, 50);
if (!Values.Truth(f.Peek())) goto L67;
L55:
host.Hit(2, 55);
f.Pop();
L56:
host.Hit(2, 56);
f.Push(f.Local(1));
L59:
host.Hit(2, 59);
f.Push(Values.Member(f.Pop(), 3));
L62:
host.Hit(2, 62);
f.Push("StoppedMoving");
L65:
host.Hit(2, 65);
f.CompareStrings();
L66:
host.Hit(2, 66);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L67:
host.Hit(2, 67);
if (!Values.Truth(f.Pop())) goto L85;
L72:
host.Hit(2, 72);
f.Push(new ClassValue("Interface"));
L75:
host.Hit(2, 75);
f.Push("# WaitTrainStopStart> matching train stop detected, rule condition satisfied!");
L78:
host.Hit(2, 78);
f.Invoke(host, 1, 0);
L83:
host.Hit(2, 83);
f.Push(1);
L84:
host.Hit(2, 84);
f.Result = f.Pop(); f.Done = true; return;
L85:
host.Hit(2, 85);
f.Push(f.Self.Field(22));
L88:
host.Hit(2, 88);
f.Invoke(host, 0, 31);
L93:
host.Hit(2, 93);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L94:
host.Hit(2, 94);
if (!Values.Truth(f.Peek())) goto L111;
L99:
host.Hit(2, 99);
f.Pop();
L100:
host.Hit(2, 100);
f.Push(f.Local(1));
L103:
host.Hit(2, 103);
f.Push(Values.Member(f.Pop(), 3));
L106:
host.Hit(2, 106);
f.Push("StartedMoving");
L109:
host.Hit(2, 109);
f.CompareStrings();
L110:
host.Hit(2, 110);
f.Push(Values.Truth(f.Pop()) ? 0 : 1);
L111:
host.Hit(2, 111);
if (!Values.Truth(f.Pop())) goto L129;
L116:
host.Hit(2, 116);
f.Push(new ClassValue("Interface"));
L119:
host.Hit(2, 119);
f.Push("# WaitTrainStopStart> matching train starting detected, rule condition satisfied!");
L122:
host.Hit(2, 122);
f.Invoke(host, 1, 0);
L127:
host.Hit(2, 127);
f.Push(1);
L128:
host.Hit(2, 128);
f.Result = f.Pop(); f.Done = true; return;
L129:
host.Hit(2, 129);
f.Push(0);
L130:
host.Hit(2, 130);
f.Result = f.Pop(); f.Done = true; return;
}
static void E3(Frame f, Host host)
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
case 45: goto L45;
case 48: goto L48;
case 51: goto L51;
case 56: goto L56;
case 59: goto L59;
case 62: goto L62;
case 65: goto L65;
case 66: goto L66;
case 69: goto L69;
case 72: goto L72;
case 75: goto L75;
case 78: goto L78;
case 83: goto L83;
case 86: goto L86;
case 87: goto L87;
case 88: goto L88;
case 91: goto L91;
case 92: goto L92;
case 97: goto L97;
default: throw new InvalidOperationException("Invalid continuation PC"); }
L0:
host.Hit(3, 0);
f.Push(new ClassValue("World"));
L3:
host.Hit(3, 3);
f.Invoke(host, 0, 76);
L8:
host.Hit(3, 8);
f.SetLocal(2, f.Pop());
L11:
host.Hit(3, 11);
f.Push(0);
L12:
host.Hit(3, 12);
f.SetLocal(3, f.Pop());
L15:
host.Hit(3, 15);
f.Push(f.Local(3));
L18:
host.Hit(3, 18);
f.Push(f.Local(2));
L21:
host.Hit(3, 21);
f.Push(Values.Array(f.Pop()).Count);
L22:
host.Hit(3, 22);
f.Subtract();
L23:
host.Hit(3, 23);
f.Push(Values.Int(f.Pop()) < 0 ? 1 : 0);
L24:
host.Hit(3, 24);
if (!Values.Truth(f.Pop())) goto L97;
L29:
host.Hit(3, 29);
f.Push(f.Local(0));
L32:
host.Hit(3, 32);
f.Push(f.Local(2));
L35:
host.Hit(3, 35);
f.Push(f.Local(3));
L38:
host.Hit(3, 38);
f.LoadArray();
L39:
host.Hit(3, 39);
f.Cast(host, "GameObject");
L42:
host.Hit(3, 42);
f.Push("Train");
L45:
host.Hit(3, 45);
f.Push("StartedMoving");
L48:
host.Hit(3, 48);
f.Push(f.Local(1));
L51:
host.Hit(3, 51);
f.Invoke(host, 4, 7);
L56:
host.Hit(3, 56);
f.Push(f.Local(0));
L59:
host.Hit(3, 59);
f.Push(f.Local(2));
L62:
host.Hit(3, 62);
f.Push(f.Local(3));
L65:
host.Hit(3, 65);
f.LoadArray();
L66:
host.Hit(3, 66);
f.Cast(host, "GameObject");
L69:
host.Hit(3, 69);
f.Push("Train");
L72:
host.Hit(3, 72);
f.Push("StoppedMoving");
L75:
host.Hit(3, 75);
f.Push(f.Local(1));
L78:
host.Hit(3, 78);
f.Invoke(host, 4, 7);
L83:
host.Hit(3, 83);
f.Push(f.Local(3));
L86:
host.Hit(3, 86);
f.Push(f.Peek());
L87:
host.Hit(3, 87);
f.Push(unchecked(Values.Int(f.Pop()) + 1));
L88:
host.Hit(3, 88);
f.SetLocal(3, f.Pop());
L91:
host.Hit(3, 91);
f.Pop();
L92:
host.Hit(3, 92);
goto L15;
L97:
host.Hit(3, 97);
f.Result = null; f.Done = true; return;
}
}

#endif
