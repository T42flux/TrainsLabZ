namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;

    /// <summary>NEW compiled script-presentation layer at the accepted native
    /// clock. True HUD gates mean pass-through, not a recovered native menu or
    /// forced panel visibility. Ordinary SnapshotUi remains authoritative.</summary>
    public static class LegacyInactivePresentation83
    {
        public const string OriginalSha256="841ba01c129a76fe9162ef2182849e8eacbdf811a6258c345bb04fb2f58f6f08";
        public sealed record Prepared83(JsonElement State,string Provenance);
        public static Prepared83 Prepare(string exactOriginalSnapshotJson,NativeScriptRouter.State actualAdmittedRouter)
        {
            if(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(exactOriginalSnapshotJson))).ToLowerInvariant()!=OriginalSha256)
                throw new InvalidDataException("Unknown source presentation cannot be replaced with an inactive layer.");
            using var original=JsonDocument.Parse(exactOriginalSnapshotJson);
            using var vm=JsonDocument.Parse(original.RootElement.GetProperty("vmStatics").GetString()!);var nodes=vm.RootElement.GetProperty("nodes");
            foreach(var node in nodes.EnumerateArray())if(node.GetProperty("type").GetString()=="GSObject")
            {
                string? clazz=node.GetProperty("fields").GetProperty("class_name").GetString();
                if(clazz is "FadeOut" or "EndScenario" or "FlashHUDPanelRule" or "FlashHUDIcon" or "ControlSelectionRule")
                    throw new InvalidDataException("Original presentation has a timed/terminal/selection owner; it must not be reset.");
            }
            using var validated=NativeScriptRouter.Restore(actualAdmittedRouter);
            uint clock=actualAdmittedRouter.ClockWord&NativePostedMessages.TimeMask;
            var flash=new SourceTutorialFlash111.State(1,clock,unchecked(clock+SourceTutorialFlash111.TickMilliseconds)&NativePostedMessages.TimeMask,true,null,true,false,0,0,0,0);
            _=SourceTutorialFlash111.Prepare(flash);
            // Current ctor: no source script override. The inactive target fade
            // words are NEW port storage, not historical native ctor evidence.
            var state=JsonSerializer.SerializeToElement(new{
                HudPanels=new Dictionary<string,bool>(),Completions=new Dictionary<string,string>(),CustomHud=true,CabHud=true,
                ControlModeLocked=false,DerailModeLocked=false,EndAt=(double?)null,FadeWords=new uint[9],
                ControlSelection=(string?)null,RestartPromptAt=(double?)null,RestartBrowser=(int?)null,RestartRequested=false,TutorialFlash=flash});
            return new(state,"NEW compiled script-presentation pass-through layer; exact seed has no timed fade/end/flash/selection instance. Original native/UI camera/paused/control data is not reset. NEW flash clock begins at actual admitted router clock; no accepted operation, history, completion or input is invented.");
        }
    }
}
