using System.Collections;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.Serialization;
using Newtonsoft.Json;

namespace IEoOC.Compatibility.CrashFixes;

internal static class JsonMetadataCleanup
{
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    internal static void Install()
    {
        var owners = new HashSet<Assembly>();
        foreach (var (name, version) in new[] {
            ("EbonianMod", new Version(2, 0, 3)), ("CalamityHunt", new Version(1, 2, 3)),
            ("StructureHelper", new Version(3, 1, 1))
        })
            if (ModLoader.TryGetMod(name, out var mod) && mod.Version == version) owners.Add(mod.Code);
        if (owners.Count == 0) return;
        if (Environment.Version.Major == 8)
            SafeDetourManager.Add("TypeDescriptorModMetadata", () => DescriptorCleanup(owners));
        SafeDetourManager.Add("JsonModMetadata", () => {
            var json = typeof(JsonConvert).Assembly;
            var getter = json.GetType("Newtonsoft.Json.Serialization.CachedAttributeGetter`1", true)!;
            var stores = new List<IDictionary>();
            void Include(Type type, string name)
            {
                var store = type.GetField(name, Static)?.GetValue(null);
                if (store?.GetType().GetField("_concurrentStore", BindingFlags.NonPublic | BindingFlags.Instance)
                    ?.GetValue(store) is not IDictionary cache) throw new MissingFieldException(type.FullName, name);
                stores.Add(cache);
            }
            foreach (var attribute in new[] { typeof(JsonArrayAttribute), typeof(JsonContainerAttribute),
                typeof(JsonConverterAttribute), typeof(JsonObjectAttribute), typeof(DataContractAttribute),
                typeof(DataMemberAttribute) })
                Include(getter.MakeGenericType(attribute), "TypeAttributeCache");
            Include(json.GetType("Newtonsoft.Json.Serialization.JsonTypeReflector", true)!, "AssociatedMetadataTypesCache");
            return () => DiagnosticsLogger.Write($"PatchId=JsonModMetadata removed {Prune(stores, owners)} cached entries");
        });
    }

    // On .NET 8, TypeDescriptor.Refresh invalidates the descriptor but retains the Type key.
    // Respect the framework's own lock for its non-concurrent attribute table.
    private static Action DescriptorCleanup(HashSet<Assembly> owners)
    {
        const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var descriptor = typeof(TypeDescriptor);
        var node = TypeDescriptor.GetProvider(typeof(object));
        var provider = node.GetType().GetField("Provider", instance)?.GetValue(node);
        if (provider?.GetType().FullName != "System.ComponentModel.ReflectTypeDescriptionProvider" ||
            descriptor.GetField("s_commonSyncObject", Static)?.GetValue(null) is not object sync ||
            descriptor.GetField("s_defaultProviderInitialized", Static)?.GetValue(null) is not IDictionary defaults ||
            provider.GetType().GetField("_typeData", instance)?.GetValue(provider) is not IDictionary types ||
            provider.GetType().GetField("s_attributeCache", Static) is not FieldInfo attributes)
            throw new MissingFieldException("Unsupported TypeDescriptor layout");
        return () => {
            int removed;
            lock (sync) {
                var stores = new List<IDictionary> { defaults, types };
                if (attributes.GetValue(null) is IDictionary cache) stores.Add(cache);
                removed = Prune(stores, owners);
            }
            DiagnosticsLogger.Write($"PatchId=TypeDescriptorModMetadata removed {removed} cached entries");
        };
    }

    private static int Prune(List<IDictionary> stores, HashSet<Assembly> owners)
    {
        // Never clear a shared cache. Remove only keys owned by this generation.
        int count = 0;
        foreach (var cache in stores) {
            foreach (var key in cache.Keys.OfType<MemberInfo>().Where(k => owners.Contains(k.Module.Assembly)).ToArray()) {
                cache.Remove(key);
                count++;
            }
        }
        return count;
    }
}
