using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;

// An independent layout check for the simulation result, including private
// fields and the checkpoint transport. Every new path must cross a null
// boundary enforced at run time by ReplayV29 on each original replay.
if (args.Length != 2) throw new ArgumentException("Pass Q2 and candidate Core DLLs.");
var prior = Load(args[0]);
var current = Load(args[1]);
var boundaries = new HashSet<string>(StringComparer.Ordinal)
{
    "BattleState.NormalThrow", "BattleState.RootThrow",
    "BattleStepResult.RootTraces", "FighterState.RootReversal",
    "Wire.NormalThrow", "Wire.RootThrow"
};

var before = Visit(prior);
var after = Visit(current);
var removed = before.Keys.Except(after.Keys).ToArray();
if (removed.Length != 0)
    throw new InvalidDataException("Missing fields: " + string.Join(", ", removed));
var added = after.Keys.Except(before.Keys).Order(StringComparer.Ordinal).ToArray();
var unguarded = added.Where(name => after[name].Contains("")).ToArray();
if (unguarded.Length != 0)
    throw new InvalidDataException("Unguarded additions: " + string.Join(", ", unguarded));
if (added.Length == 0) throw new InvalidDataException("Expected the Q3 extensions.");
var groups = added.GroupBy(name => string.Join(" | ",after[name].Order(StringComparer.Ordinal)))
    .ToDictionary(g => g.Key, g => g.ToArray());
Console.WriteLine(JsonSerializer.Serialize(new { prior = before.Count, current = after.Count,
    removed = removed.Length, added = added.Length, unguarded = unguarded.Length, groups },
    new JsonSerializerOptions { WriteIndented = true }));

Assembly Load(string path) => new AssemblyLoadContext(null).LoadFromAssemblyPath(Path.GetFullPath(path));

Dictionary<string,HashSet<string>> Visit(Assembly core)
{
    var seen = new HashSet<(Type,string)>();
    var fields = new Dictionary<string,HashSet<string>>();
    void Follow(Type type, string gate)
    {
        if (!seen.Add((type,gate))) return;
        if (type.IsArray) { Follow(type.GetElementType()!,gate); return; }
        foreach (var item in type.GetGenericArguments()) Follow(item,gate);
        if (type.IsEnum || type.Assembly != core) return;
        foreach (var field in type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public))
        {
            string name = field.Name;
            if (name.StartsWith('<') && name.EndsWith(">k__BackingField",StringComparison.Ordinal))
                name = name[1..name.IndexOf('>')];
            string edge = type.Name + "." + name;
            string next = boundaries.Contains(edge) ? edge : gate;
            string key = $"{type.FullName}.{name} : {field.FieldType}";
            if (!fields.TryGetValue(key,out var routes)) fields[key] = routes = [];
            routes.Add(next);
            Follow(field.FieldType,next);
        }
    }
    Follow(core.GetTypes().Single(t => t.Name == "BattleStepResult"), "");
    Follow(core.GetType("NewKOF.BattleCore.State.BattleCheckpoint+Wire",true)!, "");
    return fields;
}
