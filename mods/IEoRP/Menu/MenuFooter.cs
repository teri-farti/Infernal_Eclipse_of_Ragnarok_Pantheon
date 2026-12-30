using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;

namespace IEoRP.Menu;

internal static class MenuFooter
{
    internal const string PackVersion = "1.0.9";
    internal static string LastLabel = "";

    internal static void Edit(ILContext il)
    {
        // Check the whole layout first. A changed tML footer should keep its native layout.
        var c = new ILCursor(il);
        if (!c.TryGotoNext(i => i.MatchLdsfld<Main>(nameof(Main.versionNumber)))) return;
        var version = c.Next!;
        if (!c.TryGotoNext(i => i.MatchLdsfld<Main>(nameof(Main.menuMode)),
            i => i.OpCode.FlowControl == FlowControl.Cond_Branch,
            i => i.MatchLdstr("tModLoader.SwitchVersionInfoButton"))) return;
        var switchMode = c.Next!;
        if (!c.TryGotoNext(i => i.OpCode == OpCodes.Ldsfld && i.Operand is FieldReference
            { Name: "ModPackActive", DeclaringType.Name: "ModOrganizer" })) return;
        var pack = c.Next!;
        if (!c.TryGotoNext(i => i.MatchCall<Main>("HandleNews"))) return;
        // Consume the menu colour without drawing news or running its mouse handler.
        c.Next!.OpCode = OpCodes.Pop;
        c.Next.Operand = null;
        switchMode.OpCode = OpCodes.Ldc_I4_1;
        switchMode.Operand = null;
        // Read the active profile in the version line only, leaving the actual setting untouched.
        c.Goto(version, MoveType.After);
        c.Emit(OpCodes.Ldsfld, (FieldReference)pack.Operand);
        c.EmitDelegate<Func<string, string?, string>>(Format);
        pack.OpCode = OpCodes.Ldnull;
        pack.Operand = null;
    }

    private static string Format(string version, string? path)
    {
        string profile = string.IsNullOrEmpty(path) ? "Infernal Eclipse" : System.IO.Path.GetFileName(path);
        string suffix = profile.StartsWith("InfernalEclipse_", StringComparison.OrdinalIgnoreCase)
            || profile == "Infernal Eclipse" ? " " + PackVersion : "";
        return LastLabel = $"{version}, {profile}{suffix}";
    }
}
