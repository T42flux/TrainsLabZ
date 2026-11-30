using System.Text.Json;
using System.Text.Json.Nodes;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;
#endif

namespace TrainzLab.Engine;

internal static class MultiplayerRule98
{
    internal const string Asset = "447264:1045:0", Class = "MultiplayerRule";
    internal const string MaxPlayers = "multiplayer.suggestedmaxplayers", Drivers = "multiplayer.driversperplayer";
    internal const string Claims = "multiplayer.playerscanclaimdrivers", Orders = "multiplayer.replicatedriverorders";

    internal static JsonElement Fresh() => JsonSerializer.SerializeToElement(new JsonObject
    {
        ["scenariobehavior.stateflags"] = new JsonArray(1), [MaxPlayers] = new JsonArray(4),
        [Drivers] = new JsonArray(1), [Claims] = new JsonArray(1), [Orders] = new JsonArray(1)
    });
}

public sealed partial class GslHost
{
    private static CompiledSessionEffectResult83 ApplyMobileMultiplayerRule98()
    {
        // Both supported reference mobile builds deny PRODUCTRIGHT_MULTIPLAYER.
        Console.WriteLine("Multiplayer Rule: the mobile product has no multiplayer entitlement.");
        return new(true,RemainsActive:true);
    }
}

public sealed partial class TrainzLabWindow
{
#if TRAINZLAB_SURVEYOR_90S1
    private void EditMultiplayerRule98(SurveyorAuthoring93 draft,SurveyorRule93 rule,string title,SvDialog96 profile,Action restore)
    {
        var data = SurveyorSetHtmlPages98.Parse(rule.Instance);
        var page = HudOptionsPage98(title,profile,restore);
        page.Ok = () =>
        {
            try
            {
                if (!JsonNode.DeepEquals(data,SurveyorSetHtmlPages98.Parse(rule.Instance)))
                    draft.SetTypedRuleInstance98(rule.SourceKey,MultiplayerRule98.Asset,JsonSerializer.SerializeToElement(data));
            }
            finally { restore(); }
        };
        Describe();

        void Describe()
        {
            page.Commands.Clear();
            page.RuleParagraphs98 =
            [
                [new("Max session players"), Number("suggested-max-players","Max session players",MultiplayerRule98.MaxPlayers)],
                [new("Max drivers per player"), Number("max-drivers-per-player","Max drivers per player",MultiplayerRule98.Drivers)],
                [new("Players can claim drivers"), Toggle("players-can-claim-drivers","Players can claim drivers",MultiplayerRule98.Claims)],
                [new("Share driver orders"), Toggle("replicate-driver-orders","Share driver orders",MultiplayerRule98.Orders)]
            ];
            ShowSurveyorDialog96(page);
        }

        RuleText98 Number(string id,string caption,string key)
        {
            string value = data[key]![0]!.ToString();
            page.Commands[id] = () =>
            {
                var entry = NewSurveyorDialog96("PropEditValue",caption);
                entry.RuleBehind98 = page;
                SetText96(entry,"NAME",caption);
                SetText96(entry,"EDIT",value);
                void Step(long delta) => SetText96(entry,"EDIT",Math.Clamp((long)RuleIntegerText98(Text96(entry,"EDIT")) + delta,1,999).ToString());
                entry.Commands["DECV"] = () => Step(-1);
                entry.Commands["INCV"] = () => Step(1);
                entry.Cancel = Describe;
                entry.Ok = () => { data[key] = new JsonArray(Math.Max(1,RuleIntegerText98(Text96(entry,"EDIT")))); Describe(); };
                ShowSurveyorDialog96(entry);
            };
            return new(value,new(id,caption,0));
        }

        RuleText98 Toggle(string id,string caption,string key)
        {
            bool enabled = data[key]![0]!.GetValue<int>() != 0;
            page.Commands[id] = () => { data[key] = new JsonArray(enabled ? 0 : 1); Describe(); };
            return new("",new(id,caption,0),Checked:enabled,SourceCheckbox:true);
        }
    }
#endif
}
