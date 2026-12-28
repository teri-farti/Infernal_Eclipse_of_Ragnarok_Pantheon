using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Text.Json;

// Inspect metadata only. Never resolve or execute code from the Workshop.
var root = Path.GetFullPath(args[0]);
var dir = Path.Combine(root, "assemblies");
using var inventory = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "inventory.json")));
var names = inventory.RootElement.EnumerateObject().Where(p => p.Value.TryGetProperty("workshop", out _))
    .Select(p => p.Name).ToHashSet();
using var types = File.CreateText(Path.Combine(root, "types.tsv"));
using var methods = File.CreateText(Path.Combine(root, "methods.tsv"));
using var fields = File.CreateText(Path.Combine(root, "fields.tsv"));
using var calls = File.CreateText(Path.Combine(root, "hooks.tsv"));
using var extra = File.CreateText(Path.Combine(root, "extraAI.tsv"));
using var detail = File.CreateText(Path.Combine(root, "extraAI.il"));
using var members = File.CreateText(Path.Combine(root, "members.tsv"));
using var refs = File.CreateText(Path.Combine(root, "references.tsv"));
foreach (var name in names.Order()) {
    var file = Path.Combine(dir, name + ".dll");
    using var module = ModuleDefinition.ReadModule(file);
    string owner = module.Assembly.Name.Name;
    if (owner != name) throw new InvalidDataException($"Assembly {owner} in {name}");
    foreach (var m in module.GetMemberReferences())
        if (m.DeclaringType?.Scope is { } scope && names.Contains(scope.Name))
            members.WriteLine($"{owner}\t{scope.Name}\t{m.FullName}");
    foreach (var t in module.GetTypeReferences())
        if (names.Contains(t.Scope.Name))
            refs.WriteLine($"{owner}\t{t.Scope.Name}\t{t.FullName}");
    foreach (var t in module.GetTypes()) {
        types.WriteLine($"{owner}\t{t.FullName}\t{t.BaseType?.FullName}");
        foreach (var field in t.Fields) fields.WriteLine($"{owner}\t{field.FullName}");
        foreach (var method in t.Methods) {
            methods.WriteLine($"{owner}\t{method.FullName}");
            if (!method.HasBody) continue;
            bool ai = method.Name is "SendExtraAI" or "ReceiveExtraAI";
            if (ai) {
                detail.WriteLine(method.FullName);
                foreach (var op in method.Body.Instructions) detail.WriteLine("  " + op);
            }
            var literals = new List<string>();
            var io = new List<string>();
            bool record = method.Name is "ModifyWorldGenTasks" or "Call";
            foreach (var op in method.Body.Instructions) {
                if (op.OpCode == OpCodes.Ldstr && op.Operand is string text && text.Length < 100)
                    literals.Add(text.ReplaceLineEndings(" "));
                if (op.Operand is not MethodReference m) continue;
                if (ai && (m.DeclaringType.Name is "BinaryWriter" or "BinaryReader" or "BitWriter" or "BitReader"))
                    io.Add(m.Name == "Write" ? m.Parameters[0].ParameterType.Name : m.Name);
                if (m.Name == "Call" && m.DeclaringType.Name == "Mod" ||
                    m.Name == ".ctor" && m.DeclaringType.Name is "PassLegacy" or "GenPass") record = true;
            }
            if (record) calls.WriteLine($"{owner}\t{method.FullName}\t{string.Join('|', literals)}");
            if (ai) extra.WriteLine($"{owner}\t{t.FullName}\t{method.Name}\t{string.Join(',',io)}");
        }
    }
}
