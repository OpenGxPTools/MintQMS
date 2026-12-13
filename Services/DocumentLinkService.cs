using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using OpenQMS.Data;
using OpenQMS.Models;

namespace OpenQMS.Services;

/// <summary>How an Obsolete version came to be Obsolete.</summary>
public enum ObsoleteKind
{
    Withdrawn,      // made obsolete by hand, not replaced by a newer version
    Superseded,     // replaced when a newer version became Effective
    Retired         // a rejected revision closed when its document was withdrawn
}

/// <summary>Where a linked document version stands now.</summary>
public enum LinkState
{
    Current,        // the version in force (Effective)
    Pending,        // approved, not yet Effective, or still in progress
    Superseded,     // a newer version is in force (or replaced it)
    Withdrawn,      // the document was withdrawn (nothing newer in force)
    Retired
}

/// <summary>One master-data record's link to a document version.</summary>
public sealed record MasterDataLink(string Module, string Controller, int RecordId, string RecordNumber, string RecordName,
                                    Enum RecordStatus, decimal RecordVersion, AppDocument Document);

/// <summary>
/// Document versions linked from master-data records (Products, Materials, Processes, Assets, Customers, Services):
/// a link stays on the version the record was approved with — MintQMS never moves it by itself (the record's content
/// would change without review). This service says where each linked version stands now (in force, superseded by
/// which version, withdrawn), keeps such links in the edit pickers so they are never dropped silently, and lists
/// the records concerned for the review report and the notes at document approval and obsolescence.
/// </summary>
public class DocumentLinkService
{
    private readonly ApplicationDbContext _db;
    public DocumentLinkService(ApplicationDbContext db) => _db = db;

    // ── Obsolete: withdrawn or superseded ────────────────────────────────────────────────────────────────

    /// <summary>For each Obsolete version given: withdrawn, superseded or retired — from its audit trail ("Obsoleted",
    /// "Superseded", "Retired"); older data without such a line: superseded when a newer approved version exists.</summary>
    public async Task<Dictionary<int, ObsoleteKind>> KindsAsync(IEnumerable<AppDocument> docs)
    {
        var obsolete = docs.Where(d => d.Status == AppDocument.DocumentStatus.Obsolete).DistinctBy(d => d.Id).ToList();
        var result = new Dictionary<int, ObsoleteKind>();
        if (obsolete.Count == 0) return result;
        var ids = obsolete.Select(d => d.Id).ToList();
        var lines = (await _db.DocumentAuditLog
                .Where(l => ids.Contains(l.AppDocumentId) && (l.Action == "Obsoleted" || l.Action == "Superseded" || l.Action == "Retired"))
                .Select(l => new { l.AppDocumentId, l.Action, l.PerformedOn, l.Id }).ToListAsync())
            .GroupBy(l => l.AppDocumentId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(l => l.PerformedOn).ThenByDescending(l => l.Id).First().Action);
        var numbers = obsolete.Select(d => d.DocumentId).Distinct().ToList();
        var approved = (await _db.AppDocument
                .Where(v => numbers.Contains(v.DocumentId) && !v.IsDeleted && v.ApprovedOn != null)
                .Select(v => new { v.DocumentId, v.Version }).ToListAsync())
            .GroupBy(v => v.DocumentId).ToDictionary(g => g.Key, g => g.Select(v => v.Version).ToList());
        foreach (var d in obsolete)
            result[d.Id] = lines.TryGetValue(d.Id, out var action)
                ? action switch { "Superseded" => ObsoleteKind.Superseded, "Retired" => ObsoleteKind.Retired, _ => ObsoleteKind.Withdrawn }
                : approved.TryGetValue(d.DocumentId, out var vs) && vs.Any(v => v > d.Version) ? ObsoleteKind.Superseded : ObsoleteKind.Withdrawn;
        return result;
    }

    public static string KindLabel(ObsoleteKind k) => k switch
    {
        ObsoleteKind.Superseded => "Obsolete (superseded)",
        ObsoleteKind.Retired    => "Obsolete (retired)",
        _                       => "Obsolete (withdrawn)"
    };

    // ── Linked versions: where they stand now ────────────────────────────────────────────────────────────

    public sealed record LinkInfo(AppDocument Linked, LinkState State, AppDocument? InForce);

    /// <summary>For each linked version: its state now and the version of its number in force (if any).</summary>
    public async Task<Dictionary<int, LinkInfo>> StatesAsync(IEnumerable<AppDocument> linked)
    {
        var docs = linked.Where(d => d != null).DistinctBy(d => d.Id).ToList();
        var result = new Dictionary<int, LinkInfo>();
        if (docs.Count == 0) return result;
        var numbers = docs.Select(d => d.DocumentId).Distinct().ToList();
        var inForce = (await _db.AppDocument
                .Where(v => numbers.Contains(v.DocumentId) && !v.IsDeleted && v.Status == AppDocument.DocumentStatus.Effective)
                .ToListAsync())
            .GroupBy(v => v.DocumentId).ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.Version).First());
        var kinds = await KindsAsync(docs);
        foreach (var d in docs)
        {
            inForce.TryGetValue(d.DocumentId, out var cur);
            var state = d.Status switch
            {
                AppDocument.DocumentStatus.Effective => cur != null && cur.Id != d.Id ? LinkState.Superseded : LinkState.Current,
                AppDocument.DocumentStatus.Obsolete =>
                    cur != null && cur.Version > d.Version ? LinkState.Superseded
                    : kinds.GetValueOrDefault(d.Id) switch
                    {
                        ObsoleteKind.Superseded => LinkState.Superseded,
                        ObsoleteKind.Retired => LinkState.Retired,
                        _ => LinkState.Withdrawn
                    },
                _ => LinkState.Pending
            };
            result[d.Id] = new LinkInfo(d, state, cur);
        }
        return result;
    }

    /// <summary>The edit pickers: every Effective document, plus the versions the record already links to that are no
    /// longer (or not yet) in force — so saving the record keeps them; their text says where they stand.</summary>
    public List<SelectListItem> PickerItems(IEnumerable<int>? linkedIds, Func<string, object[], string> t)
    {
        var items = _db.AppDocument
            .Where(d => !d.IsDeleted && d.Status == AppDocument.DocumentStatus.Effective)
            .OrderBy(d => d.DocumentId).ToList()
            .Select(d => new SelectListItem { Value = d.Id.ToString(), Text = $"{d.DocumentId} v{d.Version:0.00} — {d.Title}" })
            .ToList();
        var ids = linkedIds?.ToList() ?? new List<int>();
        var extra = _db.AppDocument.Where(d => ids.Contains(d.Id) && d.Status != AppDocument.DocumentStatus.Effective).ToList();
        if (extra.Count == 0) return items;
        var states = StatesAsync(extra).GetAwaiter().GetResult();
        foreach (var d in extra.OrderBy(d => d.DocumentId))
        {
            var info = states[d.Id];
            items.Add(new SelectListItem
            {
                Value = d.Id.ToString(),
                Text = $"{d.DocumentId} v{d.Version:0.00} — {d.Title} [{StateText(info, t)}]"
            });
        }
        return items;
    }

    /// <summary>Short text for a link's state, e.g. "Superseded by v2.00", "Obsolete (withdrawn)".</summary>
    public static string StateText(LinkInfo i, Func<string, object[], string> t) => i.State switch
    {
        LinkState.Current    => t("In force", Array.Empty<object>()),
        LinkState.Superseded => i.InForce != null ? t("Superseded by v{0}", new object[] { i.InForce.Version.ToString("0.00") })
                                                  : t("Obsolete (superseded)", Array.Empty<object>()),
        LinkState.Withdrawn  => t("Obsolete (withdrawn)", Array.Empty<object>()),
        LinkState.Retired    => t("Obsolete (retired)", Array.Empty<object>()),
        _                    => t("Not yet in force ({0})", new object[] { t(EnumHelper.Display(i.Linked.Status), Array.Empty<object>()) })
    };

    /// <summary>Saving a record's links: a document may be newly linked only while it is Effective; a version the record
    /// already links to is kept whatever its state now (never dropped or moved silently).</summary>
    public static bool MayLink(AppDocument doc, IEnumerable<int> alreadyLinked) =>
        !doc.IsDeleted && (doc.Status == AppDocument.DocumentStatus.Effective || alreadyLinked.Contains(doc.Id));

    /// <summary>Audit note for a record's link changes ("Added: X v2.00; Removed: Y v1.00"), or null when unchanged.
    /// The links kept are those Sync keeps: requested ids that are Effective or were already linked.</summary>
    public static async Task<string?> ChangeNoteAsync(ApplicationDbContext db, IEnumerable<int> before, IEnumerable<int> requested)
    {
        var was = before.ToHashSet();
        var req = requested.Distinct().ToList();
        var all = was.Concat(req).Distinct().ToList();
        var docs = await db.AppDocument.AsNoTracking().Where(d => all.Contains(d.Id)).ToDictionaryAsync(d => d.Id);
        var now = req.Where(id => docs.TryGetValue(id, out var d) && MayLink(d, was)).ToHashSet();
        string Name(int id) => docs.TryGetValue(id, out var d) ? $"{d.DocumentId} v{d.Version:0.00}" : $"#{id}";
        var added = now.Except(was).Select(Name).OrderBy(x => x).ToList();
        var removed = was.Except(now).Select(Name).OrderBy(x => x).ToList();
        if (added.Count == 0 && removed.Count == 0) return null;
        var parts = new List<string>();
        if (added.Count > 0) parts.Add("Added: " + string.Join(", ", added));
        if (removed.Count > 0) parts.Add("Removed: " + string.Join(", ", removed));
        return string.Join("; ", parts);
    }

    // ── Which records link to what ───────────────────────────────────────────────────────────────────────

    /// <summary>Every link from a master-data record that is not deleted (all states of the record), optionally only to
    /// versions of one document number.</summary>
    public async Task<List<MasterDataLink>> LinksAsync(string? documentNumber = null)
    {
        var list = new List<MasterDataLink>();
        bool Want(AppDocument? d) => d != null && (documentNumber == null || d.DocumentId == documentNumber);

        foreach (var x in await _db.ProductLinkedDocument.Include(l => l.Product).Include(l => l.Document)
                     .Where(l => l.Product != null && !l.Product.IsDeleted).ToListAsync())
            if (Want(x.Document)) list.Add(new("Products", "Products", x.ProductId, x.Product!.ProductId, x.Product.Name, x.Product.Status, x.Product.Version, x.Document!));
        foreach (var x in await _db.MaterialLinkedDocument.Include(l => l.Material).Include(l => l.Document)
                     .Where(l => l.Material != null && !l.Material.IsDeleted).ToListAsync())
            if (Want(x.Document)) list.Add(new("Materials", "Materials", x.MaterialId, x.Material!.MaterialId, x.Material.Name, x.Material.Status, x.Material.Version, x.Document!));
        foreach (var x in await _db.ProcessLinkedDocument.Include(l => l.Process).Include(l => l.Document)
                     .Where(l => l.Process != null && !l.Process.IsDeleted).ToListAsync())
            if (Want(x.Document)) list.Add(new("Processes", "Processes", x.ProcessId, x.Process!.ProcessId, x.Process.Name, x.Process.Status, x.Process.Version, x.Document!));
        foreach (var x in await _db.AssetLinkedDocument.Include(l => l.Asset).Include(l => l.Document)
                     .Where(l => l.Asset != null && !l.Asset.IsDeleted).ToListAsync())
            if (Want(x.Document)) list.Add(new("Assets", "Assets", x.AssetId, x.Asset!.AssetId, x.Asset.Name, x.Asset.Status, x.Asset.Version, x.Document!));
        foreach (var x in await _db.CustomerLinkedDocument.Include(l => l.Customer).Include(l => l.Document)
                     .Where(l => l.Customer != null && !l.Customer.IsDeleted).ToListAsync())
            if (Want(x.Document)) list.Add(new("Customers", "Customers", x.CustomerId, x.Customer!.CustomerId, x.Customer.LegalName, x.Customer.Status, x.Customer.Version, x.Document!));
        foreach (var x in await _db.ServiceLinkedDocument.Include(l => l.Service).Include(l => l.Document)
                     .Where(l => l.Service != null && !l.Service.IsDeleted).ToListAsync())
            if (Want(x.Document)) list.Add(new("Services", "Services", x.ServiceId, x.Service!.ServiceId, x.Service.Name, x.Service.Status, x.Service.Version, x.Document!));
        return list;
    }
}
