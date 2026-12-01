using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit;

namespace TheSecret.Tests;

internal static class ReviewedCompatibility
{
    internal static string Reviewed(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Compatibility", "Reviewed", name));
    internal static string Baseline(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Baselines", name));
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed record ApiChange(string Section, string Name, string Pointer, bool BeforeExists, JsonNode? Before,
        bool AfterExists, JsonNode? After, string Reason);

    internal static JsonNode ReviewedOpenApi(JsonNode original)
    {
        var expected = original.DeepClone();
        foreach (var change in JsonSerializer.Deserialize<ApiChange[]>(Reviewed("OpenApiChanges.json"), JsonOptions)!)
        {
            Assert.False(string.IsNullOrWhiteSpace(change.Reason));
            var section = change.Section == "paths" ? expected["paths"]! : expected["components"]!["schemas"]!;
            var target = section[change.Name]!.AsObject();
            var parts = change.Pointer.Split('/', StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts.SkipLast(1)) target = target[part]!.AsObject();
            var exists = target.TryGetPropertyValue(parts[^1], out var before);
            Assert.True(exists == change.BeforeExists && JsonNode.DeepEquals(before, change.Before),
                $"Reviewed change no longer applies to the original baseline: {change.Name}{change.Pointer}");
            if (change.AfterExists) target[parts[^1]] = change.After?.DeepClone();
            else target.Remove(parts[^1]);
        }
        return expected;
    }

    internal static void AssertOpenApi(JsonNode original, JsonNode current)
    {
        var expected = ReviewedOpenApi(original);
        // New modules may introduce entirely new paths/schemas. Existing baseline contracts
        // must match exactly after applying only the separately reviewed, exact deltas.
        foreach (var entry in expected["paths"]!.AsObject())
            Assert.True(JsonNode.DeepEquals(entry.Value, current["paths"]?[entry.Key]), $"Existing endpoint changed outside reviewed allowances: {entry.Key}");
        foreach (var entry in expected["components"]!["schemas"]!.AsObject())
            Assert.True(JsonNode.DeepEquals(entry.Value, current["components"]?["schemas"]?[entry.Key]), $"Existing DTO changed outside reviewed allowances: {entry.Key}");
    }

    internal sealed record TableDefinition(string Name, string[] Lines);
    private sealed record TableChange(string Name, string[] AddedLines, string Reason);
    private sealed record Replacement(string Before, string After, string Reason);
    private sealed record SchemaChanges(string Review, TableChange[] TableChanges, TableDefinition[] NewTables,
        Replacement[] Replacements, string[] AddedStatements);

    internal static string[] Statements(string sql) => Regex.Split(sql.Replace("\r\n", "\n").Trim(), @"(?m)^GO\s*$")
        .Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();

    internal static TableDefinition? Table(string statement)
    {
        var match = Regex.Match(statement, @"^CREATE TABLE \[([^\]]+)\] \(([\s\S]*)\);$");
        return match.Success ? new(match.Groups[1].Value, match.Groups[2].Value.Trim().Split('\n')
            .Select(l => l.Trim().TrimEnd(',')).ToArray()) : null;
    }

    internal static (Dictionary<string, string[]> Tables, HashSet<string> Other) ReviewedSchema(string baseline)
    {
        var changes = JsonSerializer.Deserialize<SchemaChanges>(Reviewed("SchemaChanges.json"), JsonOptions)!;
        var statements = Statements(baseline);
        var tables = statements.Select(Table).OfType<TableDefinition>().ToDictionary(t => t.Name, t => t.Lines);
        var other = statements.Where(s => Table(s) is null).ToHashSet(StringComparer.Ordinal);
        foreach (var change in changes.TableChanges)
        {
            Assert.False(string.IsNullOrWhiteSpace(change.Reason));
            Assert.True(tables.ContainsKey(change.Name));
            Assert.Empty(change.AddedLines.Intersect(tables[change.Name], StringComparer.Ordinal));
            tables[change.Name] = tables[change.Name].Concat(change.AddedLines).ToArray();
        }
        foreach (var table in changes.NewTables) Assert.True(tables.TryAdd(table.Name, table.Lines), $"Reviewed table already exists: {table.Name}");
        foreach (var replacement in changes.Replacements)
        {
            Assert.False(string.IsNullOrWhiteSpace(replacement.Reason));
            Assert.True(other.Remove(replacement.Before), "Reviewed index replacement no longer matches baseline.");
            Assert.True(other.Add(replacement.After));
        }
        foreach (var statement in changes.AddedStatements) Assert.True(other.Add(statement));
        return (tables, other);
    }

    internal static void AssertSchema(string baseline, string current)
    {
        var expected = ReviewedSchema(baseline);
        var statements = Statements(current);
        var actualTables = statements.Select(Table).OfType<TableDefinition>().ToArray();
        Assert.Equal(expected.Tables.Keys.OrderBy(k => k), actualTables.Select(t => t.Name).OrderBy(k => k));
        foreach (var table in actualTables)
            Assert.Equal(expected.Tables[table.Name].OrderBy(l => l, StringComparer.Ordinal), table.Lines.OrderBy(l => l, StringComparer.Ordinal));
        var other = statements.Where(s => Table(s) is null).OrderBy(s => s, StringComparer.Ordinal);
        Assert.Equal(expected.Other.OrderBy(s => s, StringComparer.Ordinal), other);
    }
}
