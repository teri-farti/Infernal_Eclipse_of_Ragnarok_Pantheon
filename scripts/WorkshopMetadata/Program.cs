using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Text.Json;

// Only read metadata. Do not load Workshop code into the CLR.
var root = Path.GetFullPath(args[0]);
var dir = Path.Combine(root, "assemblies");
using var inventory = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "inventory.json")));
if (args is [_, "--hot-paths"]) {
    HotPathAudit.Run(root, inventory.RootElement);
    return;
}
var names = inventory.RootElement.EnumerateObject().Where(p => p.Value.TryGetProperty("workshop", out _))
    .Select(p => p.Name).ToHashSet();
using var types = File.CreateText(Path.Combine(root, "types.tsv"));
using var methods = File.CreateText(Path.Combine(root, "methods.tsv"));
using var fields = File.CreateText(Path.Combine(root, "fields.tsv"));
using var calls = File.CreateText(Path.Combine(root, "hooks.tsv"));
using var extra = File.CreateText(Path.Combine(root, "extraAI.tsv"));
using var detail = File.CreateText(Path.Combine(root, "extraAI.il"));
using var members = File.CreateText(Path.Combine(root, "members.tsv"));
using var unresolved = File.CreateText(Path.Combine(root, "unresolved.tsv"));
using var refs = File.CreateText(Path.Combine(root, "references.tsv"));
using var resolver = new WorkshopResolver(dir, names);
foreach (var name in names.Order()) {
    var file = Path.Combine(dir, name + ".dll");
    using var module = ModuleDefinition.ReadModule(file, new ReaderParameters { AssemblyResolver = resolver });
    string owner = module.Assembly.Name.Name;
    if (owner != name) throw new InvalidDataException($"Assembly {owner} in {name}");
    foreach (var m in module.GetMemberReferences()) {
        if (m.DeclaringType?.Scope is not { } scope || !names.Contains(scope.Name)) continue;
        members.WriteLine($"{owner}\t{scope.Name}\t{m.FullName}");
        try {
            if (m.Resolve() == null) unresolved.WriteLine($"{owner}\t{scope.Name}\t{m.FullName}\tmissing");
        }
        catch (AssemblyResolutionException ex) {
            // A lookup for an obsolete member can reach a base type in tML or
            // the BCL. Record the boundary rather than searching other installs.
            unresolved.WriteLine($"{owner}\t{scope.Name}\t{m.FullName}\tbase:{ex.AssemblyReference.Name}");
        }
    }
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
                // This main-thread callback can execute during a different mod's load.
                if (owner == "Redemption" && method.Name.StartsWith("<Load>b__", StringComparison.Ordinal) &&
                    m.Name == "PremultiplyTexture") record = true;
            }
            if (record) calls.WriteLine($"{owner}\t{method.FullName}\t{string.Join('|', literals)}");
            if (ai) extra.WriteLine($"{owner}\t{t.FullName}\t{method.Name}\t{string.Join(',',io)}");
        }
    }
}

// Cecil compares actual method and field signatures and follows generic
// instances. Only the exact set extracted from the current inventory is visible.
sealed class WorkshopResolver(string directory, HashSet<string> allowed) : IAssemblyResolver
{
    private readonly Dictionary<string, AssemblyDefinition> metadata = new();

    public AssemblyDefinition Resolve(AssemblyNameReference name) => Resolve(name, new ReaderParameters());

    public AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
    {
        if (!allowed.Contains(name.Name)) throw new AssemblyResolutionException(name);
        if (metadata.TryGetValue(name.Name, out var assembly)) return assembly;
        var path = Path.Combine(directory, name.Name + ".dll");
        assembly = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { AssemblyResolver = this });
        if (assembly.Name.Name != name.Name) throw new InvalidDataException($"Assembly mismatch for {name}");
        metadata.Add(name.Name, assembly);
        return assembly;
    }

    public void Dispose()
    {
        foreach (var assembly in metadata.Values) assembly.Dispose();
    }
}
