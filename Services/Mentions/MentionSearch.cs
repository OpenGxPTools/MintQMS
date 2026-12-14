using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using OpenQMS.Authorization;
using OpenQMS.Controllers;
using OpenQMS.Data;
using OpenQMS.Models;

namespace OpenQMS.Services.Mentions;

public enum MentionSection { Documents, Attachments, MasterData }

/// <summary>Whether a mention may need action: a controlled document; a record still in use (check whether an
/// update is needed); or a record of an event in time (usually information only).</summary>
public enum MentionKind { Document, InUse, Event }

/// <summary>One place where a document number is mentioned.</summary>
public sealed class MentionRow
{
    public MentionSection Section { get; init; }
    public MentionKind Kind { get; init; }
    public string Module { get; init; } = "";          // menu name, e.g. "Deviations" (translated in the view)
    public string Controller { get; init; } = "";
    public int RecordId { get; init; }
    public string Number { get; init; } = "";
    public string? Version { get; init; }              // documents and master data
    public string? Title { get; init; }                // null when the person may not open the record
    public string Status { get; init; } = "";          // English display text (translated in the view)
    public string? FileName { get; init; }             // null when the person may not open the record
    public string? Note { get; init; }                 // e.g. "links v1.00", "earlier approval cycle"
    public string? Contact { get; set; }               // who to ask, for a record the person may not open
    public bool ContactIsQualityManagers { get; set; } // no named person: Contact lists the Quality Managers
    public bool MayOpen { get; init; }
    public bool ObsoleteVersion { get; init; }         // an obsolete version of another document
}

/// <summary>Files that could not be searched, by reason.</summary>
public sealed record NotSearched(string Module, string FileName, FileTextStatus Reason);

public sealed class MentionResult
{
    public AppDocument Document { get; init; } = null!;
    public string Number { get; init; } = "";
    public bool Searchable { get; init; } = true;      // false: the number is too short to search reliably
    public List<MentionRow> Rows { get; init; } = new();
    public List<NotSearched> NotSearched { get; init; } = new();
    public MentionIndexer.Progress Progress { get; init; } = new(0, 0);
    public int HiddenObsolete { get; init; }           // obsolete versions left out (filter off)
}

/// <summary>A document that a new version mentions and that is not in force.</summary>
public sealed record ReferenceProblem(string Number, AppDocument Latest, string State, bool MayOpen);

/// <summary>
/// "Where is this document mentioned?" (1.7.0): searches the stored text of every other document version and of every
/// module's attachments for a document NUMBER (whole number only: SOP-001 is not found in SOP-0010, XSOP-001 or
/// SOP-001-F01), and lists the master-data records that link to the document. Information only — the search cannot
/// see scanned files, images, unreadable formats or a document mentioned in other words; the screens say so.
/// Everyone may run it; for a record the person may not open, only its number, type and status are shown.
/// </summary>
public class MentionSearch
{
    public const int MinNumberLength = 4;

    private readonly ApplicationDbContext _db;
    private readonly MentionIndexer _indexer;
    private readonly DocumentLinkService _links;

    public MentionSearch(ApplicationDbContext db, MentionIndexer indexer, DocumentLinkService links)
    {
        _db = db; _indexer = indexer; _links = links;
    }

    // ── Matching ──────────────────────────────────────────────────────────────────────────────────────────

    static readonly ConcurrentDictionary<string, Regex> Patterns = new();

    /// <summary>The whole-number pattern: not preceded by a letter or digit (or "X-"), not followed by a letter or
    /// digit (or "-X"). Works on normalised text (upper case, unified dashes).</summary>
    public static Regex PatternFor(string normalisedNumber) => Patterns.GetOrAdd(normalisedNumber, n =>
        new Regex($"(?<![A-Z0-9])(?<![A-Z0-9]-){Regex.Escape(n)}(?![A-Z0-9])(?!-[A-Z0-9])", RegexOptions.CultureInvariant));

    public static bool Mentions(string? normalisedText, string normalisedNumber) =>
        normalisedText != null && normalisedText.Contains(normalisedNumber, StringComparison.Ordinal)
        && PatternFor(normalisedNumber).IsMatch(normalisedText);

    // ── Who may open what ─────────────────────────────────────────────────────────────────────────────────

    static readonly ConcurrentDictionary<Type, string[][]> RoleRules = new();

    /// <summary>The role lists a controller's Details page requires ([Authorize(Roles)] on the class and the action),
    /// read from the code itself so the report never drifts from the pages.</summary>
    static string[][] RulesFor(Type controller) => RoleRules.GetOrAdd(controller, t =>
    {
        var attrs = t.GetCustomAttributes<AuthorizeAttribute>(true).ToList();
        var details = t.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.Name == "Details" && m.GetCustomAttributes<Microsoft.AspNetCore.Mvc.HttpPostAttribute>().Count() == 0)
            .ToList();
        foreach (var m in details) attrs.AddRange(m.GetCustomAttributes<AuthorizeAttribute>(true));
        return attrs.Where(a => !string.IsNullOrWhiteSpace(a.Roles))
                    .Select(a => a.Roles!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                    .ToArray();
    });

    static readonly Dictionary<string, Type> Controllers = new()
    {
        ["Deviations"] = typeof(DeviationsController), ["Capas"] = typeof(CapasController), ["Changes"] = typeof(ChangesController),
        ["Complaints"] = typeof(ComplaintsController), ["Audits"] = typeof(AuditsController), ["Risks"] = typeof(RisksController),
        ["Maintenances"] = typeof(MaintenancesController), ["Trainings"] = typeof(TrainingsController), ["Suppliers"] = typeof(SuppliersController),
        ["Products"] = typeof(ProductsController), ["Materials"] = typeof(MaterialsController), ["Processes"] = typeof(ProcessesController),
        ["Assets"] = typeof(AssetsController), ["Customers"] = typeof(CustomersController), ["Services"] = typeof(ServicesController),
        ["Release"] = typeof(ReleaseController), ["Pharmacovigilance"] = typeof(PharmacovigilanceController),
        ["PVPeriodicReports"] = typeof(PVPeriodicReportsController), ["RegulatoryIntelligence"] = typeof(RegulatoryIntelligenceController),
        ["LicencesCertifications"] = typeof(LicencesCertificationsController), ["AppDocuments"] = typeof(AppDocumentsController),
    };

    /// <summary>True when the person's roles pass the Details page's role rules of this module.</summary>
    public static bool MayOpenModule(ClaimsPrincipal user, string controller) =>
        Controllers.TryGetValue(controller, out var t) && RulesFor(t).All(roles => roles.Any(user.IsInRole));

    /// <summary>Training records: the roles that see every training, or a trainee of it (TrainingsController.Details).</summary>
    static readonly string[] SeeAllTrainings =
    {
        Constants.AdministratorsRole, Constants.QualityManagerRole, Constants.RegulatoryManagerRole,
        Constants.TrainerRole, Constants.AuthorisedPersonRole, Constants.AuditorRole
    };

    // ── The search ────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Where the number of <paramref name="doc"/> is mentioned. Runs a short reading pass first, so a file
    /// uploaded a moment ago is included when there is little to read.</summary>
    public async Task<MentionResult> FindAsync(AppDocument doc, ClaimsPrincipal user, bool includeObsolete)
    {
        await _indexer.RunPassAsync(TimeSpan.FromSeconds(5), 50);
        var number = TextExtractor.Normalise(doc.DocumentId ?? "");
        var progress = await _indexer.ProgressAsync();
        var notSearched = await NotSearchedAsync();
        var links = await MasterDataRowsAsync(doc.DocumentId ?? "", user);
        if (number.Length < MinNumberLength) await AddContactsAsync(links);
        if (number.Length < MinNumberLength)
            return new MentionResult { Document = doc, Number = doc.DocumentId ?? "", Searchable = false, Rows = links, NotSearched = notSearched, Progress = progress };

        // candidates: the database narrows down, the whole-number rule decides
        var candidates = await _db.FileTextIndex.AsNoTracking()
            .Where(f => f.Status == FileTextStatus.Indexed && f.Text != null && f.Text.Contains(number))
            .Select(f => new { f.Source, f.SourceId, f.FileName, f.Text }).ToListAsync();
        var hits = candidates.Where(c => Mentions(c.Text, number))
            .GroupBy(c => c.Source).ToDictionary(g => g.Key, g => g.Select(c => (c.SourceId, c.FileName)).ToList());

        var rows = new List<MentionRow>();
        foreach (var (source, files) in hits)
            rows.AddRange(await RowsAsync(source, files, doc, user));
        var hidden = includeObsolete ? 0 : rows.Count(r => r.ObsoleteVersion);
        if (!includeObsolete) rows.RemoveAll(r => r.ObsoleteVersion);
        rows.AddRange(links);
        await AddContactsAsync(rows);
        return new MentionResult
        {
            Document = doc, Number = doc.DocumentId ?? "", Rows = Order(rows).ToList(), NotSearched = notSearched,
            Progress = progress, HiddenObsolete = hidden
        };
    }

    // ── Who to ask about a record the person may not open ─────────────────────────────────────────────────

    /// <summary>For each row the person may not open, the person to ask: whoever is currently assigned to the record's
    /// step (Task assignment); otherwise the record's named person (document author, lead auditor, risk owner,
    /// regulatory lead, licence responsible person, trainer, or who created the supplier / release record); otherwise
    /// the Quality Managers. Deactivated people are skipped. Only a name is shown: never the record's title.</summary>
    async Task AddContactsAsync(List<MentionRow> rows)
    {
        var need = rows.Where(r => !r.MayOpen).ToList();
        if (need.Count == 0) return;
        var users = (await _db.Users.AsNoTracking().ToListAsync()).Where(OpenQMS.Services.Workflow.TaskAssignmentService.IsActive).ToList();
        string? Name(string? who)
        {
            if (string.IsNullOrWhiteSpace(who)) return null;
            var w = who.Trim();
            var u = users.FirstOrDefault(x => x.Id.ToString() == w || string.Equals(x.UserName, w, StringComparison.OrdinalIgnoreCase)
                                              || string.Equals(x.Email, w, StringComparison.OrdinalIgnoreCase));
            if (u != null) return OpenQMS.Services.Workflow.TaskAssignmentService.DisplayName(u);
            if (w.Contains('@') || int.TryParse(w, out _)) return null;   // a person no longer active
            return w;                                                      // a name typed in (e.g. an external lead auditor)
        }
        var byId = users.ToDictionary(u => u.Id);

        // 1. current task assignments (a started step before a planned one, the latest first)
        var keys = need.Select(r => r.Controller).Distinct().ToList();
        var ids = need.Select(r => r.RecordId).Distinct().ToList();
        var tasks = await _db.Set<TaskAssignment>().AsNoTracking()
            .Where(t => t.IsCurrent && keys.Contains(t.Module) && ids.Contains(t.RecordId)).ToListAsync();
        foreach (var r in need)
        {
            var t = tasks.Where(x => x.Module == r.Controller && x.RecordId == r.RecordId && byId.ContainsKey(x.AssignedToUserId))
                .OrderBy(x => x.IsPlanned).ThenByDescending(x => x.AssignedOn).FirstOrDefault();
            if (t != null) r.Contact = OpenQMS.Services.Workflow.TaskAssignmentService.DisplayName(byId[t.AssignedToUserId]);
        }

        // 2. the record's named person
        List<int> Ids(string c) => need.Where(r => r.Contact == null && r.Controller == c).Select(r => r.RecordId).Distinct().ToList();
        async Task Named(string controller, Func<List<int>, Task<Dictionary<int, string?>>> load)
        {
            var list = Ids(controller);
            if (list.Count == 0) return;
            var who = await load(list);
            foreach (var r in need.Where(r => r.Contact == null && r.Controller == controller))
                if (who.TryGetValue(r.RecordId, out var w)) r.Contact = Name(w);
        }
        await Named("AppDocuments", l => _db.AppDocument.AsNoTracking().Where(x => l.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => (string?)x.AuthoredBy));
        await Named("Audits", l => _db.Audit.AsNoTracking().Where(x => l.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.LeadAuditor));
        await Named("Risks", l => _db.Risk.AsNoTracking().Where(x => l.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.RiskOwner));
        await Named("RegulatoryIntelligence", l => _db.RegulatoryApplications.AsNoTracking().Where(x => l.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.InternalRALead));
        await Named("LicencesCertifications", l => _db.LicenceCertificationRecords.AsNoTracking().Where(x => l.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.InternalResponsiblePersonId));
        await Named("Trainings", l => _db.Training.AsNoTracking().Where(x => l.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.TrainerId ?? x.TrainerEmail));
        await Named("Suppliers", l => _db.Supplier.AsNoTracking().Where(x => l.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.CreatedBy));
        await Named("Release", l => _db.ReleaseRecords.AsNoTracking().Where(x => l.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.CreatedBy));

        // 3. the Quality Managers
        if (need.Any(r => r.Contact == null))
        {
            var qmIds = await (from ur in _db.UserRoles join ro in _db.Roles on ur.RoleId equals ro.Id
                               where ro.Name == Constants.QualityManagerRole select ur.UserId).ToListAsync();
            var qms = string.Join(", ", users.Where(u => qmIds.Contains(u.Id))
                .Select(OpenQMS.Services.Workflow.TaskAssignmentService.DisplayName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
            foreach (var r in need.Where(r => r.Contact == null)) { r.Contact = qms; r.ContactIsQualityManagers = true; }
        }
    }

    static IEnumerable<MentionRow> Order(IEnumerable<MentionRow> rows) => rows
        .OrderBy(r => r.Section).ThenBy(r => r.Kind == MentionKind.Event).ThenBy(r => r.Module)
        .ThenBy(r => r.Number, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Version);

    /// <summary>Files that could not be searched (still existing, not deleted), with the reason.</summary>
    public async Task<List<NotSearched>> NotSearchedAsync()
    {
        var bad = await _db.FileTextIndex.AsNoTracking().Where(f => f.Status != FileTextStatus.Indexed)
            .Select(f => new { f.Source, f.SourceId, f.FileName, f.Status }).ToListAsync();
        var list = new List<NotSearched>();
        foreach (var g in bad.GroupBy(b => b.Source))
        {
            var src = MentionIndexer.Sources.FirstOrDefault(s => s.Key == g.Key);
            if (src == null) continue;
            var live = (await src.Ids(_db).ToListAsync()).ToHashSet();
            list.AddRange(g.Where(b => live.Contains(b.SourceId)).Select(b => new NotSearched(ModuleOf(g.Key), b.FileName, b.Status)));
        }
        return list.OrderBy(n => n.Module).ThenBy(n => n.FileName).ToList();
    }

    public static string ModuleOf(string source) => source switch
    {
        "AppDocument" => "Documents", "TrainingAttachment" => "Training", "DeviationAttachment" => "Deviations",
        "CapaAttachment" => "CAPA", "ChangeAttachment" => "Change Control", "ComplaintAttachment" => "Complaints",
        "AuditAttachment" => "Audits", "RiskAttachment" => "Risks", "MaintenanceAttachment" => "Maintenance",
        "SupplierDocument" or "SupplierSnapshotDocument" => "Suppliers", "ProductDocument" => "Products",
        "MaterialDocument" => "Materials", "ProcessDocument" => "Processes", "AssetDocument" => "Assets",
        "CustomerDocument" => "Customers", "ServiceDocument" => "Services", "ReleaseDocument" => "Batch Release",
        "AEAttachment" => "Adverse Events", "PSURAttachment" => "Periodic Reports",
        "RIDocument" => "Regulatory Intelligence", "LCDocument" => "Licences & Certifications",
        _ => source
    };

    /// <summary>Master-data records linking any version of the number (the 1.6.0 links, as in the Obsolete note).</summary>
    async Task<List<MentionRow>> MasterDataRowsAsync(string documentNumber, ClaimsPrincipal user)
    {
        var rows = new List<MentionRow>();
        foreach (var l in await _links.LinksAsync(documentNumber))
        {
            var may = MayOpenModule(user, l.Controller);
            var ended = l.RecordStatus.ToString() == "Obsolete";
            rows.Add(new MentionRow
            {
                Section = MentionSection.MasterData, Kind = ended ? MentionKind.Event : MentionKind.InUse,
                Module = l.Module, Controller = l.Controller, RecordId = l.RecordId, Number = l.RecordNumber,
                Version = l.RecordVersion.ToString("0.00"), Title = may ? l.RecordName : null,
                Status = EnumHelper.Display(l.RecordStatus), Note = "links v" + l.Document.Version.ToString("0.00"), MayOpen = may
            });
        }
        return rows;
    }

    // One parent record of an attachment.
    sealed record Parent(int Id, string Number, string? Title, string Status, bool Ended, int? Cycle = null);

    MentionRow Row(string module, string controller, Parent p, string fileName, MentionKind kind, bool may, string? note = null) => new()
    {
        Section = MentionSection.Attachments, Kind = kind, Module = module, Controller = controller, RecordId = p.Id,
        Number = p.Number, Title = may ? (string.IsNullOrWhiteSpace(p.Title) ? null : p.Title) : null,
        Status = p.Status, FileName = may ? fileName : null, MayOpen = may, Note = note
    };

    /// <summary>Attachments of one table → rows. Event modules are always "event"; records in use are "in use" while
    /// current (not ended; for regulatory and licence files, of the current approval cycle).</summary>
    async Task<List<MentionRow>> AttachmentRowsAsync<TParent>(
        List<(int Id, string FileName)> files, string module, string controller, MentionKind kind, ClaimsPrincipal user,
        Func<List<int>, Task<List<(int FileId, int ParentId, int? Cycle)>>> parentsOfFiles,
        Func<List<int>, Task<List<Parent>>> parents)
    {
        var map = await parentsOfFiles(files.Select(f => f.Id).ToList());
        var ps = (await parents(map.Select(m => m.ParentId).Distinct().ToList())).ToDictionary(p => p.Id);
        var may = MayOpenModule(user, controller);
        var rows = new List<MentionRow>();
        foreach (var (fileId, fileName) in files)
        {
            var m = map.FirstOrDefault(x => x.FileId == fileId);
            if (m == default || !ps.TryGetValue(m.ParentId, out var p)) continue;   // deleted file or record
            var k = kind;
            string? note = null;
            if (kind == MentionKind.InUse && p.Ended) k = MentionKind.Event;
            if (kind == MentionKind.InUse && m.Cycle != null && p.Cycle != null && m.Cycle < p.Cycle)
            {
                k = MentionKind.Event; note = "earlier approval cycle";
            }
            rows.Add(Row(module, controller, p, fileName, k, may, note));
        }
        return rows;
    }

    static string D(Enum e) => EnumHelper.Display(e);

    async Task<List<MentionRow>> RowsAsync(string source, List<(int Id, string FileName)> files, AppDocument target, ClaimsPrincipal user)
    {
        const MentionKind E = MentionKind.Event, U = MentionKind.InUse;
        switch (source)
        {
            case "AppDocument":
            {
                var ids = files.Select(f => f.Id).ToList();
                var docs = await _db.AppDocument.AsNoTracking().Where(d => ids.Contains(d.Id) && !d.IsDeleted && d.DocumentId != target.DocumentId).ToListAsync();
                var kinds = await _links.KindsAsync(docs);
                var seesAll = DocumentWorkflowService.SeesAllVersions(user);
                var me = user.Identity?.Name;
                return docs.Select(d =>
                {
                    var may = DocumentWorkflowService.MayView(d, seesAll, me);
                    return new MentionRow
                    {
                        Section = MentionSection.Documents, Kind = MentionKind.Document, Module = "Documents", Controller = "AppDocuments",
                        RecordId = d.Id, Number = d.DocumentId, Version = d.Version.ToString("0.00"), Title = may ? d.Title : null,
                        Status = kinds.TryGetValue(d.Id, out var k) ? DocumentLinkService.KindLabel(k) : D(d.Status),
                        FileName = may ? files.First(f => f.Id == d.Id).FileName : null, MayOpen = may,
                        ObsoleteVersion = d.Status == AppDocument.DocumentStatus.Obsolete
                    };
                }).ToList();
            }
            case "TrainingAttachment":
            {
                var ids = files.Select(f => f.Id).ToList();
                var map = await _db.TrainingAttachment.AsNoTracking().Where(a => ids.Contains(a.Id))
                    .Select(a => new { a.Id, a.UserTraining.TrainingId }).ToListAsync();
                var tids = map.Select(m => m.TrainingId).Distinct().ToList();
                var trainings = await _db.Training.AsNoTracking().Where(t => tids.Contains(t.Id) && !t.IsDeleted).ToDictionaryAsync(t => t.Id);
                var me = user.Identity?.Name;
                var mine = (await _db.UserTraining.AsNoTracking().Where(u => tids.Contains(u.TrainingId) && u.Trainee.UserName == me)
                    .Select(u => u.TrainingId).ToListAsync()).ToHashSet();
                var seesAll = SeeAllTrainings.Any(user.IsInRole);
                var rows = new List<MentionRow>();
                foreach (var (id, name) in files)
                {
                    var m = map.FirstOrDefault(x => x.Id == id);
                    if (m == null || !trainings.TryGetValue(m.TrainingId, out var t)) continue;
                    var may = seesAll || mine.Contains(t.Id);
                    rows.Add(Row("Training", "Trainings", new Parent(t.Id, t.TrainingId, t.Name, D(t.Status), false), name, E, may));
                }
                return rows;
            }
            case "DeviationAttachment":
                return await AttachmentRowsAsync<Deviation>(files, "Deviations", "Deviations", E, user,
                    async ids => (await _db.DeviationAttachment.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.DeviationId }).ToListAsync()).Select(a => (a.Id, a.DeviationId, (int?)null)).ToList(),
                    async ids => (await _db.Set<Deviation>().AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync()).Select(p => new Parent(p.Id, p.DeviationId, p.Title, D(p.Status), false)).ToList());
            case "CapaAttachment":
                return await AttachmentRowsAsync<Capa>(files, "CAPA", "Capas", E, user,
                    async ids => (await _db.CapaAttachment.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.CapaId }).ToListAsync()).Select(a => (a.Id, a.CapaId, (int?)null)).ToList(),
                    async ids => (await _db.Set<Capa>().AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync()).Select(p => new Parent(p.Id, p.CapaId, p.Title, D(p.Status), false)).ToList());
            case "ChangeAttachment":
                return await AttachmentRowsAsync<Change>(files, "Change Control", "Changes", E, user,
                    async ids => (await _db.ChangeAttachment.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.ChangeId }).ToListAsync()).Select(a => (a.Id, a.ChangeId, (int?)null)).ToList(),
                    async ids => (await _db.Set<Change>().AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync()).Select(p => new Parent(p.Id, p.ChangeId, p.Title, D(p.Status), false)).ToList());
            case "ComplaintAttachment":
                return await AttachmentRowsAsync<Complaint>(files, "Complaints", "Complaints", E, user,
                    async ids => (await _db.ComplaintAttachment.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.ComplaintId }).ToListAsync()).Select(a => (a.Id, a.ComplaintId, (int?)null)).ToList(),
                    async ids => (await _db.Complaint.AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync()).Select(p => new Parent(p.Id, p.ComplaintId, p.Title, D(p.Status), false)).ToList());
            case "AuditAttachment":
                return await AttachmentRowsAsync<Audit>(files, "Audits", "Audits", E, user,
                    async ids => (await _db.AuditAttachment.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.AuditId }).ToListAsync()).Select(a => (a.Id, a.AuditId, (int?)null)).ToList(),
                    async ids => (await _db.Audit.AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync()).Select(p => new Parent(p.Id, p.AuditId, p.Title, D(p.Status), false)).ToList());
            case "RiskAttachment":
                return await AttachmentRowsAsync<Risk>(files, "Risks", "Risks", E, user,
                    async ids => (await _db.RiskAttachment.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.RiskId }).ToListAsync()).Select(a => (a.Id, a.RiskId, (int?)null)).ToList(),
                    async ids => (await _db.Risk.AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync()).Select(p => new Parent(p.Id, p.RiskId, p.Title, D(p.Status), false)).ToList());
            case "MaintenanceAttachment":
                return await AttachmentRowsAsync<Maintenance>(files, "Maintenance", "Maintenances", E, user,
                    async ids => (await _db.MaintenanceAttachment.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.MaintenanceId }).ToListAsync()).Select(a => (a.Id, a.MaintenanceId, (int?)null)).ToList(),
                    async ids => (await _db.Maintenance.AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync()).Select(p => new Parent(p.Id, p.MaintenanceId, p.Title, D(p.Status), false)).ToList());
            case "SupplierDocument":
                return await AttachmentRowsAsync<Supplier>(files, "Suppliers", "Suppliers", U, user,
                    async ids => (await _db.SupplierDocument.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.SupplierId }).ToListAsync()).Select(a => (a.Id, a.SupplierId, (int?)null)).ToList(),
                    async ids => (await _db.Supplier.AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync())
                        .Select(p => new Parent(p.Id, p.SupplierCode, p.LegalName, D(p.Status), p.Status is SupplierStatus.Cancelled or SupplierStatus.Rejected)).ToList());
            case "SupplierSnapshotDocument":
            {
                // a copy kept with an earlier approval of the supplier: history, information only
                var ids = files.Select(f => f.Id).ToList();
                var map = await _db.SupplierSnapshotDocument.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.SnapshotId }).ToListAsync();
                var sids = map.Select(m => m.SnapshotId).Distinct().ToList();
                var snaps = await _db.SupplierSnapshot.AsNoTracking().Where(s => sids.Contains(s.Id)).ToDictionaryAsync(s => s.Id);
                var supIds = snaps.Values.Select(s => s.SupplierId).Distinct().ToList();
                var sups = await _db.Supplier.AsNoTracking().Where(p => supIds.Contains(p.Id) && !p.IsDeleted).ToDictionaryAsync(p => p.Id);
                var may = MayOpenModule(user, "Suppliers");
                var rows = new List<MentionRow>();
                foreach (var (id, name) in files)
                {
                    var m = map.FirstOrDefault(x => x.Id == id);
                    if (m == null || !snaps.TryGetValue(m.SnapshotId, out var sn) || !sups.TryGetValue(sn.SupplierId, out var sup)) continue;
                    rows.Add(Row("Suppliers", "Suppliers", new Parent(sup.Id, sup.SupplierCode, sup.LegalName, D(sup.Status), true), name, E, may, "earlier approval snapshot"));
                }
                return rows;
            }
            case "ProductDocument":
                return await AttachmentRowsAsync<Product>(files, "Products", "Products", U, user,
                    async ids => (await _db.ProductDocument.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.ProductId }).ToListAsync()).Select(a => (a.Id, a.ProductId, (int?)null)).ToList(),
                    async ids => (await _db.Product.AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync()).Select(p => new Parent(p.Id, p.ProductId, p.Name, D(p.Status), p.Status.ToString() == "Obsolete")).ToList());
            case "MaterialDocument":
                return await AttachmentRowsAsync<Material>(files, "Materials", "Materials", U, user,
                    async ids => (await _db.MaterialDocument.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.MaterialId }).ToListAsync()).Select(a => (a.Id, a.MaterialId, (int?)null)).ToList(),
                    async ids => (await _db.Material.AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync()).Select(p => new Parent(p.Id, p.MaterialId, p.Name, D(p.Status), p.Status.ToString() == "Obsolete")).ToList());
            case "ProcessDocument":
                return await AttachmentRowsAsync<Process>(files, "Processes", "Processes", U, user,
                    async ids => (await _db.ProcessDocument.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.ProcessId }).ToListAsync()).Select(a => (a.Id, a.ProcessId, (int?)null)).ToList(),
                    async ids => (await _db.Process.AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync()).Select(p => new Parent(p.Id, p.ProcessId, p.Name, D(p.Status), p.Status.ToString() == "Obsolete")).ToList());
            case "AssetDocument":
                return await AttachmentRowsAsync<Asset>(files, "Assets", "Assets", U, user,
                    async ids => (await _db.AssetDocument.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.AssetId }).ToListAsync()).Select(a => (a.Id, a.AssetId, (int?)null)).ToList(),
                    async ids => (await _db.Asset.AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync()).Select(p => new Parent(p.Id, p.AssetId, p.Name, D(p.Status), p.Status.ToString() == "Obsolete")).ToList());
            case "CustomerDocument":
                return await AttachmentRowsAsync<Customer>(files, "Customers", "Customers", U, user,
                    async ids => (await _db.CustomerDocument.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.CustomerId }).ToListAsync()).Select(a => (a.Id, a.CustomerId, (int?)null)).ToList(),
                    async ids => (await _db.Customer.AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync()).Select(p => new Parent(p.Id, p.CustomerId, p.LegalName, D(p.Status), p.Status.ToString() == "Obsolete")).ToList());
            case "ServiceDocument":
                return await AttachmentRowsAsync<Service>(files, "Services", "Services", U, user,
                    async ids => (await _db.ServiceDocument.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.ServiceId }).ToListAsync()).Select(a => (a.Id, a.ServiceId, (int?)null)).ToList(),
                    async ids => (await _db.Service.AsNoTracking().Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync()).Select(p => new Parent(p.Id, p.ServiceId, p.Name, D(p.Status), p.Status.ToString() == "Obsolete")).ToList());
            case "ReleaseDocument":
                return await AttachmentRowsAsync<object>(files, "Batch Release", "Release", E, user,
                    async ids => (await _db.ReleaseDocuments.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.ReleaseRecordId }).ToListAsync()).Select(a => (a.Id, a.ReleaseRecordId, (int?)null)).ToList(),
                    async ids => (await _db.ReleaseRecords.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync()).Select(p => new Parent(p.Id, p.RecordNumber, $"{p.ProductName} — {p.BatchNumber}", D(p.Status), false)).ToList());
            case "AEAttachment":
                // no title for adverse events: case details may identify a patient
                return await AttachmentRowsAsync<object>(files, "Adverse Events", "Pharmacovigilance", E, user,
                    async ids => (await _db.AEAttachment.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.AdverseEventId }).ToListAsync()).Select(a => (a.Id, a.AdverseEventId, (int?)null)).ToList(),
                    async ids => (await _db.AdverseEvent.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync()).Select(p => new Parent(p.Id, p.AENumber, null, D(p.Status), false)).ToList());
            case "PSURAttachment":
                return await AttachmentRowsAsync<object>(files, "Periodic Reports", "PVPeriodicReports", E, user,
                    async ids => (await _db.PSURAttachments.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.PSURId }).ToListAsync()).Select(a => (a.Id, a.PSURId, (int?)null)).ToList(),
                    async ids => (await _db.PVPeriodicReport.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync()).Select(p => new Parent(p.Id, $"PSUR-{p.Id}", p.Title, D(p.Status), false)).ToList());
            case "RIDocument":
                return await AttachmentRowsAsync<object>(files, "Regulatory Intelligence", "RegulatoryIntelligence", U, user,
                    async ids => (await _db.RIDocuments.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.RegulatoryApplicationId, a.ApprovalCycle }).ToListAsync()).Select(a => (a.Id, a.RegulatoryApplicationId, a.ApprovalCycle)).ToList(),
                    async ids => (await _db.RegulatoryApplications.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync())
                        .Select(p => new Parent(p.Id, p.RINumber, p.ProductName, D(p.Status),
                            p.Status is OpenQMS.Models.RI.RIApplicationStatus.Rejected or OpenQMS.Models.RI.RIApplicationStatus.Withdrawn, p.RenewalCycle)).ToList());
            case "LCDocument":
                return await AttachmentRowsAsync<object>(files, "Licences & Certifications", "LicencesCertifications", U, user,
                    async ids => (await _db.LCDocuments.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.LicenceCertificationRecordId, a.ApprovalCycle }).ToListAsync()).Select(a => (a.Id, a.LicenceCertificationRecordId, a.ApprovalCycle)).ToList(),
                    async ids => (await _db.LicenceCertificationRecords.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync())
                        .Select(p => new Parent(p.Id, p.LCNumber, p.HolderName, D(p.Status),
                            p.Status is OpenQMS.Models.LC.LCStatus.Expired or OpenQMS.Models.LC.LCStatus.Withdrawn or OpenQMS.Models.LC.LCStatus.NotApplicable, p.RenewalCycle)).ToList());
        }
        return new List<MentionRow>();
    }

    // ── A new version's own references (submission and approval) ────────────────────────────────────────

    /// <summary>The documents a version mentions that are not in force: withdrawn (nothing in force), or not yet in
    /// force (only drafts or versions under review). Null when the version's file could not be read.</summary>
    public async Task<List<ReferenceProblem>?> ReferenceProblemsAsync(AppDocument doc, ClaimsPrincipal user)
    {
        var entry = await _indexer.TextOfAsync("AppDocument", doc.Id);
        if (entry == null || entry.Status != FileTextStatus.Indexed) return null;
        var others = await _db.AppDocument.AsNoTracking().Where(d => !d.IsDeleted && d.DocumentId != doc.DocumentId).ToListAsync();
        var seesAll = DocumentWorkflowService.SeesAllVersions(user);
        var me = user.Identity?.Name;
        var problems = new List<ReferenceProblem>();
        foreach (var g in others.GroupBy(d => d.DocumentId))
        {
            var n = TextExtractor.Normalise(g.Key ?? "");
            if (n.Length < MinNumberLength || !Mentions(entry.Text, n)) continue;
            if (g.Any(v => v.Status is AppDocument.DocumentStatus.Effective or AppDocument.DocumentStatus.Approved)) continue;   // in force
            var latest = g.OrderByDescending(v => v.Version).First();
            var state = g.Any(v => v.Status is AppDocument.DocumentStatus.Draft or AppDocument.DocumentStatus.UnderReview or AppDocument.DocumentStatus.Rejected)
                ? "Not yet in force" : "Obsolete (withdrawn)";
            problems.Add(new ReferenceProblem(g.Key!, latest, state, DocumentWorkflowService.MayView(latest, seesAll, me)));
        }
        return problems.OrderBy(p => p.Number, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
