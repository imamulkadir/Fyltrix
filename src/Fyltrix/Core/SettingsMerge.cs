using System.Text.Json.Nodes;

namespace Fyltrix.Core;

/// <summary>Puts together what two running copies of Fyltrix changed, starting from the same settings. What only one of them changed
/// is taken from that one. Lists and dictionaries are put together entry by entry; a single value changed by both is ours.</summary>
internal static class SettingsMerge
{
    public static JsonNode? Merge(JsonNode? before, JsonNode? ours, JsonNode? theirs)
    {
        if (Same(ours, before)) return theirs?.DeepClone();
        if (Same(theirs, before) || Same(theirs, ours)) return ours?.DeepClone();
        return (ours, theirs) switch
        {
            (JsonObject o, JsonObject t) => Objects(before as JsonObject, o, t),
            (JsonArray o, JsonArray t) => Lists(before as JsonArray, o, t),
            _ => ours?.DeepClone(),
        };
    }

    public static bool Same(JsonNode? a, JsonNode? b) => JsonNode.DeepEquals(a, b);

    private static JsonObject Objects(JsonObject? before, JsonObject ours, JsonObject theirs)
    {
        // folder paths are keys too, and may differ in case only
        static Dictionary<string, JsonNode?> Entries(JsonObject? o)
        {
            var d = new Dictionary<string, JsonNode?>(StringComparer.OrdinalIgnoreCase);
            if (o != null) foreach (var (name, value) in o) d[name] = value;
            return d;
        }
        var (b, o, t) = (Entries(before), Entries(ours), Entries(theirs));
        var result = new JsonObject();
        foreach (var name in t.Keys.Concat(o.Keys.Where(k => !t.ContainsKey(k))))
        {
            bool had = b.TryGetValue(name, out var was);
            if (!o.TryGetValue(name, out var our)) { if (!had || !Same(t[name], was)) result[name] = t[name]?.DeepClone(); }      // we removed it, unless they changed it
            else if (!t.TryGetValue(name, out var their)) { if (!had || !Same(our, was)) result[name] = our?.DeepClone(); }        // they removed it
            else result[name] = Merge(was, our, their);
        }
        return result;
    }

    private static JsonArray Lists(JsonArray? before, JsonArray ours, JsonArray theirs)
    {
        var (b, o, t) = (Keyed(before), Keyed(ours), Keyed(theirs));
        var (was, our, their) = (ByKey(b), ByKey(o), ByKey(t));

        // in their order, unless the order is what we changed
        var orderBefore = b.Select(e => e.Key).Where(our.ContainsKey);
        bool weMoved = !orderBefore.SequenceEqual(o.Select(e => e.Key).Where(was.ContainsKey));
        var (first, second) = weMoved ? (o, t) : (t, o);
        var (inFirst, inSecond) = weMoved ? (our, their) : (their, our);

        bool Stays(string key, JsonNode? value) => !was.TryGetValue(key, out var old) || !Same(value, old); // new, or changed while the other removed it
        var keys = first.Where(e => inSecond.ContainsKey(e.Key) || Stays(e.Key, e.Value)).Select(e => e.Key).ToList();
        int after = 0;
        foreach (var (key, value) in second)
        {
            int at = keys.IndexOf(key);
            if (at >= 0) { after = at + 1; continue; }
            if (inFirst.ContainsKey(key) || !Stays(key, value)) continue;
            keys.Insert(after++, key); // behind the entry it followed
        }
        var result = new JsonArray();
        foreach (var key in keys)
            result.Add(our.TryGetValue(key, out var x) && their.TryGetValue(key, out var y) ? Merge(was.GetValueOrDefault(key), x, y)
                : (our.TryGetValue(key, out var only) ? only : their[key])?.DeepClone());
        return result;
    }

    private static Dictionary<string, JsonNode?> ByKey(List<(string Key, JsonNode? Value)> list) => list.ToDictionary(e => e.Key, e => e.Value);

    /// <summary>What an entry is recognised by: the text itself, or an object's id or name; the second of the same is another entry.</summary>
    private static List<(string Key, JsonNode? Value)> Keyed(JsonArray? list)
    {
        var seen = new Dictionary<string, int>();
        var result = new List<(string, JsonNode?)>();
        foreach (var node in list ?? new JsonArray())
        {
            var name = node is JsonObject o ? Text(o["Id"]) ?? Text(o["Title"]) ?? Text(o["Name"]) : Text(node)?.TrimEnd('\\');
            var key = (name ?? node?.ToJsonString() ?? "").ToUpperInvariant();
            int count = seen[key] = seen.GetValueOrDefault(key) + 1;
            result.Add(($"{key}\n{count}", node));
        }
        return result;
        static string? Text(JsonNode? n) => n is JsonValue v && v.TryGetValue(out string? s) && s.Length > 0 ? s : null;
    }
}
