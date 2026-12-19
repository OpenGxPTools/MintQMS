using System.Text.Json;

namespace OpenQMS.Services
{
    /// <summary>
    /// One colour per MEANING of a status, the same in every module (1.8.0): grey new, slate blue being assessed,
    /// yellow waiting for a decision, teal in progress, green done, orange on hold, red rejected / overdue, light grey
    /// ended. The table is Resources/StatusColours/status-colours.json (built into the program); the dashboard charts
    /// read the same table (_Layout passes it to wwwroot/js/chart-colours.js) and tests/e2e/test_status_colours.py
    /// checks that every screen's status colours follow it.
    /// </summary>
    public static class StatusColours
    {
        public sealed record Group(string Key, string Meaning, string Badge, string Name, string Outline, string[] Chart, string[] Statuses);

        private static readonly (IReadOnlyList<Group> Groups, Dictionary<string, string> Overrides) Table = Load();

        public static IReadOnlyList<Group> Groups => Table.Groups;

        /// <summary>EnumType.Member → group, for a module that gives a common status name another meaning.</summary>
        private static readonly Dictionary<string, Group> Overrides =
            Table.Overrides.ToDictionary(kv => kv.Key, kv => Groups.Single(g => g.Key == kv.Value));

        private static readonly Dictionary<string, Group> ByStatus =
            Groups.SelectMany(g => g.Statuses.Select(s => (Key: Norm(s), Group: g)))
                  .ToDictionary(x => x.Key, x => x.Group);

        /// <summary>"Pending Approval", "PendingApproval", "pending-approval" → "pendingapproval".</summary>
        public static string Norm(object? status) =>
            new string((status?.ToString() ?? "").Where(char.IsLetter).Select(char.ToLowerInvariant).ToArray());

        /// <summary>The meaning of a status: a module's own exception first (e.g. a PSUR "Accepted" is final), then the name.</summary>
        public static Group? Of(object? status)
        {
            if (status is Enum e && Overrides.TryGetValue(e.GetType().Name + "." + e, out var o)) return o;
            return ByStatus.TryGetValue(Norm(status), out var g) ? g : null;
        }

        /// <summary>Badge classes, e.g. "bg-warning text-dark" (unknown status: grey).</summary>
        public static string Badge(object? status) => Of(status)?.Badge ?? "bg-secondary";

        /// <summary>Colour name for bg-@name / badges built as "bg-" + name (unknown status: "secondary").</summary>
        public static string Name(object? status) => Of(status)?.Name ?? "secondary";

        /// <summary>Outline button classes for a status filter (unknown status: grey).</summary>
        public static string Outline(object? status) => Of(status)?.Outline ?? "btn-outline-secondary";

        /// <summary>The table for the dashboard charts: { groups: { key: { statuses, chart } }, overrides: { "RiskStatus.review": key } }.</summary>
        public static object ForCharts() => new
        {
            groups = Groups.ToDictionary(g => g.Key, g => new { statuses = g.Statuses.Select(Norm).ToArray(), chart = g.Chart }),
            overrides = Table.Overrides.ToDictionary(kv => kv.Key.Split('.')[0] + "." + Norm(kv.Key.Split('.')[1]), kv => kv.Value)
        };

        private sealed class FileGroup
        {
            public string meaning { get; set; } = "";
            public string badge { get; set; } = "";
            public string name { get; set; } = "";
            public string outline { get; set; } = "";
            public string[] chart { get; set; } = Array.Empty<string>();
            public string[] statuses { get; set; } = Array.Empty<string>();
        }
        private sealed class FileRoot
        {
            public Dictionary<string, FileGroup> groups { get; set; } = new();
            public Dictionary<string, string> overrides { get; set; } = new();
        }

        private static (IReadOnlyList<Group>, Dictionary<string, string>) Load()
        {
            var asm = typeof(StatusColours).Assembly;
            var name = asm.GetManifestResourceNames().Single(n => n.EndsWith("status-colours.json", StringComparison.Ordinal));
            using var stream = asm.GetManifestResourceStream(name)!;
            var root = JsonSerializer.Deserialize<FileRoot>(stream) ?? throw new InvalidOperationException("status-colours.json is empty");
            var groups = root.groups.Select(kv => new Group(kv.Key, kv.Value.meaning, kv.Value.badge, kv.Value.name, kv.Value.outline,
                                                            kv.Value.chart, kv.Value.statuses)).ToList();
            return (groups, root.overrides.Where(kv => !kv.Key.StartsWith('_')).ToDictionary(kv => kv.Key, kv => kv.Value));
        }
    }
}
