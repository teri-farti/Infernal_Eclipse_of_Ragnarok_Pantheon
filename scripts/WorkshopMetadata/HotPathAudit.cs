using System.Text.Json;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Direct IL sites are a review list, not allocation counts or an execution trace.
internal static class HotPathAudit
{
    internal static void Run(string root, JsonElement inventory)
    {
        using var report = File.CreateText(Path.Combine(root, "hot-paths.tsv"));
        using var summary = File.CreateText(Path.Combine(root, "hot-summary.tsv"));
        using var pacing = File.CreateText(Path.Combine(root, "frame-pacing.tsv"));
        pacing.WriteLine("Mod\tMethod\tIL\tOperand");
        report.WriteLine("Mod\tMethod\tIL\tKind\tOperand");
        summary.WriteLine("Mod\tMethods\tSites");
        int mods = 0, methods = 0, sites = 0;
        foreach (var entry in inventory.EnumerateObject()) {
            var name = entry.Name;
            bool workshop = entry.Value.TryGetProperty("workshop", out _);
            string path = workshop ? Path.Combine(root, "assemblies", name + ".dll") :
                Path.Combine(root, "../../Mods", name, "bin/Release/net8.0", name + ".dll");
            using var module = ModuleDefinition.ReadModule(path);
            int inspected = 0, found = 0;
            foreach (var type in module.GetTypes())
                foreach (var method in type.Methods) {
                    if (!method.HasBody) continue;
                    bool hot = Hot(method.Name);
                    if (hot) inspected++;
                    foreach (var op in method.Body.Instructions) {
                        if (ChangesFramePacing(op))
                            pacing.WriteLine($"{name}\t{method.FullName}\t{op.Offset:X4}\t{op.Operand}");
                        if (!hot) continue;
                        var kind = Classify(op);
                        if (kind == null) continue;
                        found++;
                        report.WriteLine($"{name}\t{method.FullName}\t{op.Offset:X4}\t{kind}\t{op.Operand}");
                    }
                }
            summary.WriteLine($"{name}\t{inspected}\t{found}");
            if (!workshop) Console.WriteLine($"{name}: {inspected} methods, {found} potential sites");
            mods++;
            methods += inspected;
            sites += found;
        }
        Console.WriteLine($"{mods} mods, {methods} methods, {sites} potential sites");
        if (mods != 88) throw new InvalidDataException("Expected 88 mods");
    }

    // Include configuration and load paths, where a one-off write may cap the entire session.
    private static bool ChangesFramePacing(Instruction op) => op.Operand switch {
        FieldReference { Name: "FrameSkipMode", DeclaringType.FullName: "Terraria.Main" }
            => op.OpCode == OpCodes.Stsfld,
        MethodReference { DeclaringType.FullName: "Microsoft.Xna.Framework.Game",
            Name: "set_IsFixedTimeStep" or "set_TargetElapsedTime" or "SuppressDraw" } => true,
        MethodReference { Name: "set_SynchronizeWithVerticalRetrace" or "set_PresentationInterval" } => true,
        _ => false
    };

    private static bool Hot(string name) => name.Contains("Update") || name.Contains("Draw") ||
        name is "AI" or "PreAI" or "PostAI" or "HoldItem" or "ModifyTooltips" or "ModifyWeaponDamage" or
            "ResetEffects" or "FrameEffects" or "ModifyInterfaceLayers" or "FinishFrame" or "Observe" or
            "Simulate" or "Tick" or "Damage" or "Colorize" or "Eligible" or "Cull" or "Rank" or
            "AllowVisual" or "LightingEffect" or "DustEffect" or "GoreEffect" or "EndDraw" or "EndUpdate";

    private static string? Classify(Instruction op)
    {
        if (op.OpCode == OpCodes.Box || op.OpCode == OpCodes.Newarr) return op.OpCode.Name;
        if (op.Operand is not MethodReference m) return null;
        string owner = m.DeclaringType.FullName;
        if (op.OpCode == OpCodes.Newobj && !m.DeclaringType.IsValueType) return "reference";
        if (owner == "System.Linq.Enumerable") return "LINQ";
        if (owner.StartsWith("System.Reflection.") || owner == "System.Type" && m.Name.StartsWith("Get")) return "reflection";
        if (m.Name == "GetEnumerator" && !m.ReturnType.IsValueType) return "enumeration";
        if (m.Name is "TryGetMod" or "HasMod" || owner == "Terraria.ModLoader.Mod" && m.Name == "Call") return "mod";
        if (owner == "System.String" && m.Name is "Format" or "Concat" or "Join" ||
            m.Name is "ToString" or "ToStringAndClear") return "format";
        return null;
    }
}
