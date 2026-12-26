using System.Reflection;

namespace IEoOC.Compatibility.CrashFixes;

internal static class CutsceneRecovery
{
    internal static void Release()
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        if (ModLoader.TryGetMod("Luminance", out var light)) {
            var scene = light.Code.GetType("Luminance.Core.Cutscenes.CutsceneManager")?
                .GetProperty("ActiveCutscene", flags)?.GetValue(null);
            light.Code.GetType("Luminance.Core.Cutscenes.Cutscene")?.GetProperty("EndAbruptly",
                BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)?.SetValueIfPresent(scene);
        }
        if (ModLoader.TryGetMod("InfernumMode", out var infernum)) {
            var effects = infernum.Code.GetType("InfernumMode.Common.Graphics.ScreenEffects.ScreenEffectSystem");
            foreach (var name in new[] { "BlurActive", "FlashActive", "ScreenBarActive" })
                if (effects?.GetField(name, flags) is { IsInitOnly: false } field && field.FieldType == typeof(bool))
                    field.SetValue(null, false);
        }
    }

    private static void SetValueIfPresent(this PropertyInfo property, object? target)
    {
        if (target != null && property.CanWrite) property.SetValue(target, true);
    }
}
