using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;

namespace IEoRu.Core;

public sealed class IEoRu : Mod
{
    public override void PostSetupContent()
    {
        if (!Main.dedServ) ClientSideRuBridge.Audit(this);
    }

    public override object Call(params object[] args) => args switch {
        ["Version"] => 1,
        ["TranslationMods"] => new Dictionary<string, bool>(ClientSideRuBridge.Local),
        ["RegisterTranslation", string key, string value] => TranslationOverrideSystem.Register(key, value),
        ["ExportMissing"] => UntranslatedKeyLogger.Flush(),
        _ => false
    };

    public override void Unload()
    {
        ClientSideRuBridge.Local.Clear();
        UntranslatedKeyLogger.Toggle(false);
        UntranslatedKeyLogger.Clear();
    }
}
