using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using OpenQMS.Data;
using OpenQMS.Models;

namespace OpenQMS.Services.Search;

/// <summary>A row of a server-side pick list before it gets its label.</summary>
public sealed class PickRow
{
    public int Id { get; set; }
    public string? Number { get; set; }
    public string? Title { get; set; }
    public decimal Version { get; set; }
}

/// <summary>
/// Search boxes (1.8.0): the pick lists that grow without limit (quality records, controlled documents) are searched
/// on the server. Each list's rule — which items may be picked — lives here ONLY, used by the search and by nothing
/// else, so a screen and its search can never disagree. The labels are the ones the screens used before.
/// Also gives the label of any item already chosen (whether or not it may still be picked), so an Edit screen shows
/// every current link and nothing is dropped unless removed on purpose.
/// </summary>
public class PickLists
{
    private readonly ApplicationDbContext _db;
    public PickLists(ApplicationDbContext db) { _db = db; }

    const string Dash = " - ", Em = " — ";

    static readonly Deviation.DeviationStatus[] DeviationOpen =
        { Deviation.DeviationStatus.Accepted, Deviation.DeviationStatus.Resolution, Deviation.DeviationStatus.Approved };
    static readonly Complaint.ComplaintStatus[] ComplaintForCapa =
        { Complaint.ComplaintStatus.Accepted, Complaint.ComplaintStatus.Resolution, Complaint.ComplaintStatus.Closed };
    static readonly Audit.AuditStatus[] AuditForCapa =
        { Audit.AuditStatus.InProgress, Audit.AuditStatus.ReportDraft, Audit.AuditStatus.UnderReview, Audit.AuditStatus.Approved };
    static readonly Capa.CapaStatus[] CapaForMaintenance =
        { Capa.CapaStatus.Assessment, Capa.CapaStatus.Accepted, Capa.CapaStatus.PendingApproval, Capa.CapaStatus.Implementation, Capa.CapaStatus.Approved };

    /// <summary>The server-side lists: the items that may be picked, in the order the screens showed them.</summary>
    public IQueryable<PickRow>? Eligible(string list) => list switch
    {
        // CAPA: the deviations, complaints and audits a CAPA may be raised from (before 1.8.0: the latest 100 only)
        "capa-deviations" => _db.Deviation.Where(x => !x.IsDeleted && DeviationOpen.Contains(x.Status))
            .OrderByDescending(x => x.IdentifiedOn).ThenByDescending(x => x.Id)
            .Select(x => new PickRow { Id = x.Id, Number = x.DeviationId, Title = x.Title }),
        "capa-complaints" => _db.Complaint.Where(x => !x.IsDeleted && ComplaintForCapa.Contains(x.Status))
            .OrderByDescending(x => x.ReceivedOn).ThenByDescending(x => x.Id)
            .Select(x => new PickRow { Id = x.Id, Number = x.ComplaintId, Title = x.Title }),
        "capa-audits" => _db.Audit.Where(x => !x.IsDeleted && AuditForCapa.Contains(x.Status))
            .OrderByDescending(x => x.ScheduledOn).ThenByDescending(x => x.Id)
            .Select(x => new PickRow { Id = x.Id, Number = x.AuditId, Title = x.Title }),
        // Change control: approved CAPAs
        "change-capas" => _db.Capa.Where(x => !x.IsDeleted && x.Status == Capa.CapaStatus.Approved)
            .OrderBy(x => x.CapaId).ThenBy(x => x.Id)
            .Select(x => new PickRow { Id = x.Id, Number = x.CapaId, Title = x.Title }),
        // Maintenance: open deviations and CAPAs (before 1.8.0: the latest 50 only)
        "maintenance-deviations" => _db.Deviation.Where(x => !x.IsDeleted && DeviationOpen.Contains(x.Status))
            .OrderByDescending(x => x.IdentifiedOn).ThenByDescending(x => x.Id)
            .Select(x => new PickRow { Id = x.Id, Number = x.DeviationId, Title = x.Title }),
        "maintenance-capas" => _db.Capa.Where(x => !x.IsDeleted && CapaForMaintenance.Contains(x.Status))
            .OrderByDescending(x => x.DeterminedOn).ThenByDescending(x => x.Id)
            .Select(x => new PickRow { Id = x.Id, Number = x.CapaId, Title = x.Title }),
        // Master data: documents in force (DocumentLinkService.MayLink keeps a link already made, whatever its state)
        "effective-documents" => _db.AppDocument.Where(d => !d.IsDeleted && d.Status == AppDocument.DocumentStatus.Effective)
            .OrderBy(d => d.DocumentId).ThenBy(d => d.Id)
            .Select(d => new PickRow { Id = d.Id, Number = d.DocumentId, Title = d.Title, Version = d.Version }),
        _ => null
    };

    /// <summary>The label of a row of a server-side list (as the screens showed it before).</summary>
    public static string Label(string list, PickRow r) => list switch
    {
        "maintenance-deviations" or "maintenance-capas" => $"{r.Number}{Em}{r.Title}",
        "effective-documents" => $"{r.Number} v{r.Version:0.00}{Em}{r.Title}",
        _ => $"{r.Number}{Dash}{r.Title}"
    };

    /// <summary>One page of a server-side list matching every word of <paramref name="q"/> (number or title).</summary>
    public async Task<object?> SearchAsync(string list, string? q, int page)
    {
        var rows = Eligible(list);
        if (rows == null) return null;
        rows = rows.MatchWords(q, r => r.Number, r => r.Title);
        return await PickSearch.PageAsync(rows, page, r => (r.Id.ToString(), Label(list, r)));
    }

    /// <summary>
    /// The chosen items of a box, for its chips: those in the page's list keep that label; any other chosen item (one
    /// that may no longer be picked, e.g. closed or obsolete, or a server-side list) is labelled from the database,
    /// so it stays chosen. <paramref name="kind"/> is a server list name or one of: product, process, asset,
    /// material, supplier, service.
    /// </summary>
    public List<SelectListItem> Chosen(IEnumerable<SelectListItem>? pageList, IEnumerable<int>? ids, string kind)
    {
        var want = ids?.Distinct().ToList() ?? new List<int>();
        if (want.Count == 0) return new List<SelectListItem>();
        var have = (pageList ?? Enumerable.Empty<SelectListItem>())
            .Where(x => int.TryParse(x.Value, out var v) && want.Contains(v)).ToList();
        var missing = want.Except(have.Select(x => int.Parse(x.Value))).ToList();
        if (missing.Count > 0) have.AddRange(Labels(kind, missing));
        return have;
    }

    List<SelectListItem> Labels(string kind, List<int> ids)
    {
        IQueryable<PickRow>? rows = kind switch
        {
            "product" => _db.Product.Where(x => ids.Contains(x.Id)).Select(x => new PickRow { Id = x.Id, Title = x.Name }),
            "process" => _db.Process.Where(x => ids.Contains(x.Id)).Select(x => new PickRow { Id = x.Id, Title = x.Name }),
            "asset" => _db.Asset.Where(x => ids.Contains(x.Id)).Select(x => new PickRow { Id = x.Id, Title = x.Name }),
            "material" => _db.Material.Where(x => ids.Contains(x.Id)).Select(x => new PickRow { Id = x.Id, Title = x.Name }),
            "supplier" => _db.Supplier.Where(x => ids.Contains(x.Id)).Select(x => new PickRow { Id = x.Id, Title = x.LegalName }),
            "service" => _db.Service.Where(x => ids.Contains(x.Id)).Select(x => new PickRow { Id = x.Id, Title = x.Name }),
            "capa-deviations" or "maintenance-deviations" => _db.Deviation.Where(x => ids.Contains(x.Id)).Select(x => new PickRow { Id = x.Id, Number = x.DeviationId, Title = x.Title }),
            "capa-complaints" => _db.Complaint.Where(x => ids.Contains(x.Id)).Select(x => new PickRow { Id = x.Id, Number = x.ComplaintId, Title = x.Title }),
            "capa-audits" => _db.Audit.Where(x => ids.Contains(x.Id)).Select(x => new PickRow { Id = x.Id, Number = x.AuditId, Title = x.Title }),
            "change-capas" or "maintenance-capas" => _db.Capa.Where(x => ids.Contains(x.Id)).Select(x => new PickRow { Id = x.Id, Number = x.CapaId, Title = x.Title }),
            "effective-documents" => _db.AppDocument.Where(x => ids.Contains(x.Id)).Select(x => new PickRow { Id = x.Id, Number = x.DocumentId, Title = x.Title, Version = x.Version }),
            _ => null
        };
        if (rows == null) throw new ArgumentException($"Unknown pick list kind '{kind}'", nameof(kind));
        var found = rows.AsNoTracking().ToList().ToDictionary(r => r.Id);
        // in the order chosen; an id that no longer exists at all is left out (nothing to show or keep)
        return ids.Where(found.ContainsKey).Select(id => new SelectListItem
        {
            Value = id.ToString(),
            Text = found[id].Number == null ? found[id].Title ?? "" : Label(kind, found[id])
        }).ToList();
    }
}
