using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OpenQMS.Data;
using OpenQMS.Models;
using OpenQMS.Models.Navigation;
using OpenQMS.Services.Workflow;
using Doc = OpenQMS.Models.AppDocument;

namespace OpenQMS.Services.Trainings
{
    /// <summary>One line of a requirements table as edited or proposed.</summary>
    public record RequirementLine(string RoleName, TrainingType TrainingType);


    /// <summary>
    /// Training requirements per document (role → full training type), the trainings MintQMS proposes from them,
    /// and what happens to open trainings when a person's roles change. Record texts and audit lines are English.
    /// </summary>
    public class TrainingRequirementService
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<AppUser> _users;

        public TrainingRequirementService(ApplicationDbContext db, UserManager<AppUser> users)
        {
            _db = db;
            _users = users;
        }

        // ── States ───────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>The table can be edited directly while the document is a draft (Draft or Rejected).</summary>
        public static bool IsDraft(Doc d) =>
            d.Status is Doc.DocumentStatus.Draft or Doc.DocumentStatus.Rejected;

        /// <summary>An Approved or Effective version: requirements change only through an approved change.</summary>
        public static bool IsLive(Doc d) =>
            !d.IsDeleted && d.Status is Doc.DocumentStatus.Approved or Doc.DocumentStatus.Effective;

        /// <summary>Who may change this document's table now: Trainer, Quality Manager, Authorised Person (a draft
        /// also its author); never a Read-Only user. Live documents change through an approved change.</summary>
        public static bool MayEdit(System.Security.Claims.ClaimsPrincipal user, string? userName, Doc d)
        {
            if (user.IsInRole(OpenQMS.Authorization.Constants.ReadOnlyRole) || !d.TrainingRequired || d.IsDeleted) return false;
            var editor = user.IsInRole(OpenQMS.Authorization.Constants.QualityManagerRole)
                         || user.IsInRole(OpenQMS.Authorization.Constants.AuthorisedPersonRole)
                         || user.IsInRole(OpenQMS.Authorization.Constants.TrainerRole);
            // A live version being revised (locked: a newer draft exists) is changed on the new version instead.
            return IsDraft(d) ? editor || (userName != null && d.AuthoredBy == userName) : IsLive(d) && !d.IsLocked && editor;
        }

        /// <summary>The lines shown for this version: draft lines before approval, the lines in force after.</summary>
        public async Task<List<TrainingRoleRequirement>> LinesAsync(Doc d)
        {
            var q = _db.TrainingRoleRequirement.Where(r => r.AppDocumentId == d.Id);
            q = IsLive(d) || d.Status == Doc.DocumentStatus.Obsolete
                ? q.Where(r => r.InForceFrom != null && r.InForceTo == null)
                : q.Where(r => r.InForceFrom == null);
            return await q.OrderBy(r => r.RoleName).ToListAsync();
        }

        /// <summary>Every line this version ever had in force (history), newest first.</summary>
        public Task<List<TrainingRoleRequirement>> HistoryAsync(int docId) =>
            _db.TrainingRoleRequirement.Where(r => r.AppDocumentId == docId && r.InForceFrom != null)
                .OrderByDescending(r => r.InForceFrom).ThenBy(r => r.RoleName).ToListAsync();

        public static string Describe(IEnumerable<RequirementLine> lines)
        {
            var l = lines.OrderBy(x => x.RoleName).Select(x => $"{x.RoleName}: {TypeName(x.TrainingType)}").ToList();
            return l.Count == 0 ? "(none)" : string.Join("; ", l);
        }

        public static string TypeName(TrainingType t) =>
            t == TrainingType.CompetencyAssessment ? "Competency Assessment" : "Read & Acknowledge";

        /// <summary>Cleans posted lines: known roles only, one line per role (the stronger type wins).</summary>
        public async Task<List<RequirementLine>> NormaliseAsync(IEnumerable<RequirementLine>? lines)
        {
            var roles = (await _db.Roles.Select(r => r.Name).ToListAsync()).Where(n => n != null).ToHashSet()!;
            return (lines ?? Enumerable.Empty<RequirementLine>())
                .Where(l => !string.IsNullOrWhiteSpace(l.RoleName) && roles.Contains(l.RoleName)
                            && Enum.IsDefined(l.TrainingType))
                .GroupBy(l => l.RoleName)
                .Select(g => new RequirementLine(g.Key, g.Max(x => x.TrainingType)))
                .OrderBy(l => l.RoleName).ToList();
        }

        // ── Draft table ──────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Replaces a draft's lines (caller checks state and role). Returns false when nothing changed.</summary>
        public async Task<bool> SaveDraftAsync(Doc d, List<RequirementLine> lines, string by)
        {
            var current = await _db.TrainingRoleRequirement.Where(r => r.AppDocumentId == d.Id && r.InForceFrom == null).ToListAsync();
            var before = current.Select(r => new RequirementLine(r.RoleName, r.TrainingType)).ToList();
            if (Describe(before) == Describe(lines)) return false;
            _db.TrainingRoleRequirement.RemoveRange(current);
            var now = DateTime.UtcNow;
            foreach (var l in lines)
                _db.TrainingRoleRequirement.Add(new TrainingRoleRequirement
                {
                    AppDocumentId = d.Id, RoleName = l.RoleName, TrainingType = l.TrainingType, CreatedOn = now, CreatedBy = by
                });
            _db.DocumentAuditLog.Add(new DocumentAuditLog
            {
                AppDocumentId = d.Id, Action = "Training Requirements Edited", FromStatus = d.Status.ToString(),
                ToStatus = d.Status.ToString(), PerformedBy = by, PerformedOn = now,
                Notes = $"{Describe(before)} → {Describe(lines)}"
            });
            return true;
        }

        /// <summary>A new version starts with a copy of the lines in force on the version it comes from.</summary>
        public async Task CopyToNewVersionAsync(Doc from, Doc to, string by)
        {
            var lines = await LinesAsync(from);
            var now = DateTime.UtcNow;
            foreach (var l in lines)
                _db.TrainingRoleRequirement.Add(new TrainingRoleRequirement
                {
                    AppDocumentId = to.Id, RoleName = l.RoleName, TrainingType = l.TrainingType, CreatedOn = now, CreatedBy = by
                });
            // A change still waiting on the old version would be lost (the new version starts from the lines in force):
            // it is withdrawn, and can be made on the new version's table instead.
            foreach (var c in await _db.TrainingRequirementChange
                         .Where(c => c.AppDocumentId == from.Id && c.Status == TrainingRequirementChangeStatus.Pending).ToListAsync())
            {
                c.Status = TrainingRequirementChangeStatus.Withdrawn;
                c.DecidedOn = now;
                c.DecisionNote = $"Withdrawn: a new version (v{to.Version:0.00}) was started; change its training requirements instead.";
                _db.DocumentAuditLog.Add(new DocumentAuditLog
                {
                    AppDocumentId = from.Id, Action = "Training Requirements Change Withdrawn", FromStatus = from.Status.ToString(),
                    ToStatus = from.Status.ToString(), PerformedBy = by, PerformedOn = now, Notes = c.DecisionNote
                });
            }
        }

        /// <summary>
        /// At approval: when the draft table is empty, the roles picked in the training groups become the
        /// requirements; the draft lines are put in force and the previous version's lines are closed.
        /// </summary>
        public async Task PutInForceAsync(Doc d, IEnumerable<RequirementLine> fromGroups, string by)
        {
            var now = DateTime.UtcNow;
            var draft = await _db.TrainingRoleRequirement.Where(r => r.AppDocumentId == d.Id && r.InForceFrom == null).ToListAsync();
            if (draft.Count == 0 && d.TrainingRequired)
            {
                var picked = await NormaliseAsync(fromGroups);
                foreach (var l in picked)
                {
                    var row = new TrainingRoleRequirement
                    {
                        AppDocumentId = d.Id, RoleName = l.RoleName, TrainingType = l.TrainingType, CreatedOn = now, CreatedBy = by
                    };
                    _db.TrainingRoleRequirement.Add(row);
                    draft.Add(row);
                }
            }
            if (!d.TrainingRequired)
            {
                _db.TrainingRoleRequirement.RemoveRange(draft);
                draft.Clear();
            }
            foreach (var r in draft) r.InForceFrom = now;

            if (int.TryParse(d.GeneratedFrom, out var prevId))
                foreach (var r in await _db.TrainingRoleRequirement
                             .Where(r => r.AppDocumentId == prevId && r.InForceFrom != null && r.InForceTo == null).ToListAsync())
                    r.InForceTo = now;

            if (draft.Count > 0)
                _db.DocumentAuditLog.Add(new DocumentAuditLog
                {
                    AppDocumentId = d.Id, Action = "Training Requirements In Force", FromStatus = "UnderReview", ToStatus = "Approved",
                    PerformedBy = by, PerformedOn = now,
                    Notes = Describe(draft.Select(r => new RequirementLine(r.RoleName, r.TrainingType)))
                });
        }

        // ── Changes to a live document's requirements ────────────────────────────────────────────────────────

        public static List<RequirementLine> Parse(string json) =>
            JsonSerializer.Deserialize<List<RequirementLine>>(json) ?? new();

        public static string Serialise(IEnumerable<RequirementLine> lines) => JsonSerializer.Serialize(lines.ToList());

        public Task<TrainingRequirementChange?> PendingChangeAsync(int docId) =>
            _db.TrainingRequirementChange.Include(c => c.PreparedBy)
                .Where(c => c.AppDocumentId == docId && c.Status == TrainingRequirementChangeStatus.Pending)
                .OrderByDescending(c => c.Id).FirstOrDefaultAsync();

        /// <summary>Approves a pending change: the old lines are closed and the new ones put in force.</summary>
        public async Task ApproveChangeAsync(TrainingRequirementChange c, Doc d, AppUser by, string? note)
        {
            var now = DateTime.UtcNow;
            var old = await _db.TrainingRoleRequirement
                .Where(r => r.AppDocumentId == d.Id && r.InForceFrom != null && r.InForceTo == null).ToListAsync();
            var before = old.Select(r => new RequirementLine(r.RoleName, r.TrainingType)).ToList();
            foreach (var r in old) r.InForceTo = now;
            var lines = await NormaliseAsync(Parse(c.ProposedJson));
            foreach (var l in lines)
                _db.TrainingRoleRequirement.Add(new TrainingRoleRequirement
                {
                    AppDocumentId = d.Id, RoleName = l.RoleName, TrainingType = l.TrainingType, InForceFrom = now,
                    ChangeId = c.Id, CreatedOn = now, CreatedBy = by.UserName ?? ""
                });
            c.Status = TrainingRequirementChangeStatus.Approved;
            c.DecidedById = by.Id;
            c.DecidedOn = now;
            c.DecisionNote = note;
            _db.DocumentAuditLog.Add(new DocumentAuditLog
            {
                AppDocumentId = d.Id, Action = "Training Requirements Change Approved", FromStatus = d.Status.ToString(),
                ToStatus = d.Status.ToString(), PerformedBy = by.UserName ?? "", PerformedOn = now,
                Notes = $"{Describe(before)} → {Describe(lines)}. Reason: {c.Reason}" + (string.IsNullOrWhiteSpace(note) ? "" : $". Note: {note}")
            });
        }

        // ── Who needs what ───────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// The version people must be trained on, per document: the newest Approved or Effective version. While a new
        /// version is Approved with its training running, the version it replaces is still Effective; training is
        /// then on the new one.
        /// </summary>
        public async Task<List<Doc>> LiveDocumentsAsync() =>
            (await _db.AppDocument.Where(d => !d.IsDeleted
                    && (d.Status == Doc.DocumentStatus.Approved || d.Status == Doc.DocumentStatus.Effective)).ToListAsync())
                .GroupBy(d => d.DocumentId).Select(g => g.OrderByDescending(d => d.Version).First())
                .Where(d => d.TrainingRequired)
                .OrderBy(d => d.DocumentId).ToList();

        /// <summary>Lines in force per document row Id.</summary>
        public async Task<Dictionary<int, List<TrainingRoleRequirement>>> InForceAsync(IEnumerable<int> docIds)
        {
            var ids = docIds.ToList();
            return (await _db.TrainingRoleRequirement
                    .Where(r => ids.Contains(r.AppDocumentId) && r.InForceFrom != null && r.InForceTo == null).ToListAsync())
                .GroupBy(r => r.AppDocumentId).ToDictionary(g => g.Key, g => g.ToList());
        }

        /// <summary>Roles of every user (one query).</summary>
        public async Task<Dictionary<int, HashSet<string>>> RolesByUserAsync() =>
            (await (from ur in _db.UserRoles join r in _db.Roles on ur.RoleId equals r.Id select new { ur.UserId, r.Name }).ToListAsync())
            .GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.Select(x => x.Name!).ToHashSet());

        /// <summary>The full training type a person needs on a document through their roles, or null.</summary>
        public static TrainingType? Needed(IEnumerable<TrainingRoleRequirement> lines, ISet<string> roles)
        {
            var m = lines.Where(l => roles.Contains(l.RoleName)).Select(l => (TrainingType?)l.TrainingType).ToList();
            return m.Count == 0 ? null : m.Max();
        }

        /// <summary>Trainee rows on any version of these document families (DocumentId text), with their training.</summary>
        private async Task<List<UserTraining>> RowsAsync(IEnumerable<string> families)
        {
            var fam = families.Distinct().ToList();
            var versionIds = await _db.AppDocument.Where(d => fam.Contains(d.DocumentId)).Select(d => d.Id).ToListAsync();
            return await _db.UserTraining.Include(ut => ut.Training)
                .Where(ut => ut.Training != null && !ut.Training.IsDeleted && versionIds.Contains(ut.Training.PolicyId)).ToListAsync();
        }

        public sealed class PersonState
        {
            public MatrixCell Cell;
            public TrainingType? Needed;
            public int? TrainingId;
            public DateTime? DueDate;
            public DateTime? CompletedOn;
        }

        /// <summary>
        /// The state of every (person, live document) pair. A person is trained when they completed a training on
        /// the live version and, when their roles need a Competency Assessment, completed one on some version.
        /// </summary>
        public async Task<Dictionary<(int user, int doc), PersonState>> StatesAsync(List<AppUser> people, List<Doc> docs)
        {
            var inForce = await InForceAsync(docs.Select(d => d.Id));
            var roles = await RolesByUserAsync();
            var rows = await RowsAsync(docs.Select(d => d.DocumentId));
            var versions = await _db.AppDocument.Where(v => docs.Select(d => d.DocumentId).Contains(v.DocumentId))
                .Select(v => new { v.Id, v.DocumentId }).ToListAsync();
            var familyOf = versions.ToDictionary(v => v.Id, v => v.DocumentId);
            var proposals = await _db.TrainingProposal.Where(p => p.Status == TrainingProposalStatus.Proposed)
                .Select(p => new { p.AppDocumentId, p.TraineeId }).ToListAsync();
            var proposed = proposals.Select(p => (p.TraineeId, p.AppDocumentId)).ToHashSet();
            var today = SiteTime.Today;
            var result = new Dictionary<(int, int), PersonState>();

            foreach (var d in docs)
            {
                var lines = inForce.TryGetValue(d.Id, out var l) ? l : new();
                foreach (var u in people)
                {
                    var needed = Needed(lines, roles.TryGetValue(u.Id, out var r) ? r : new HashSet<string>());
                    var mine = rows.Where(x => x.TraineeId == u.Id && x.Status != UserTrainingStatus.Cancelled
                                               && x.Training!.Status != OpenQMS.Models.Training.TrainingStatus.Cancelled).ToList();
                    var onLive = mine.Where(x => x.Training!.PolicyId == d.Id).OrderByDescending(x => x.Id).FirstOrDefault();
                    var fullDone = mine.Any(x => x.Status == UserTrainingStatus.Completed && familyOf.TryGetValue(x.Training!.PolicyId, out var f)
                                                 && f == d.DocumentId && x.Training.TrainingType == TrainingType.CompetencyAssessment);
                    var s = new PersonState { Needed = needed, TrainingId = onLive?.TrainingId, DueDate = onLive?.Training?.DueDate };
                    if (onLive?.Status == UserTrainingStatus.Completed)
                    {
                        s.CompletedOn = onLive.CompetencyVerifiedOn ?? onLive.ReadAcknowledgedOn ?? onLive.Training?.CompletedOn;
                        s.Cell = needed == TrainingType.CompetencyAssessment && !fullDone
                            ? (proposed.Contains((u.Id, d.Id)) ? MatrixCell.Proposed : MatrixCell.FullTrainingMissing)   // the next step is already waiting for confirmation
                            : MatrixCell.Trained;
                    }
                    else if (onLive != null)
                        s.Cell = onLive.Training?.DueDate is { } due && due.Date < today ? MatrixCell.Overdue
                            : onLive.Status == UserTrainingStatus.PendingTrainerConfirmation ? MatrixCell.WaitingForTrainer
                            : MatrixCell.InProgress;
                    else if (proposed.Contains((u.Id, d.Id)))
                        s.Cell = MatrixCell.Proposed;
                    else
                        s.Cell = needed == null ? MatrixCell.NotRequired : MatrixCell.NotAssigned;
                    result[(u.Id, d.Id)] = s;
                }
            }
            return result;
        }

        // ── Proposals ────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Adds a proposal for every active person who needs a live document through their roles and has no
        /// training on its live version, no open proposal and no declined proposal for it; withdraws open
        /// role proposals no longer needed. Safe to run any time. Returns how many proposals were added.
        /// </summary>
        // One check at a time (MintQMS runs as one process): two people opening Home together must not both add the
        // same proposal.
        private static readonly SemaphoreSlim SyncGate = new(1, 1);

        public async Task<int> SyncProposalsAsync(string by = "System")
        {
            await SyncGate.WaitAsync();
            try { return await SyncProposalsCoreAsync(by); }
            finally { SyncGate.Release(); }
        }

        private async Task<int> SyncProposalsCoreAsync(string by)
        {
            var docs = await LiveDocumentsAsync();
            var inForce = await InForceAsync(docs.Select(d => d.Id));
            // A live document with no requirement in force (e.g. an approved change removed every role) needs no
            // role-based training: its open role proposals are withdrawn (below, with the docs that keep lines).
            var noLines = docs.Where(d => !inForce.ContainsKey(d.Id)).Select(d => d.Id).ToHashSet();
            docs = docs.Where(d => inForce.ContainsKey(d.Id)).ToList();
            var people = (await _users.Users.ToListAsync()).Where(TaskAssignmentService.IsActive).ToList();
            var roles = await RolesByUserAsync();
            var rows = await RowsAsync(docs.Select(d => d.DocumentId));
            var familyOf = (await _db.AppDocument.Where(v => docs.Select(d => d.DocumentId).Contains(v.DocumentId))
                .Select(v => new { v.Id, v.DocumentId }).ToListAsync()).ToDictionary(v => v.Id, v => v.DocumentId);
            var proposals = await _db.TrainingProposal
                .Where(p => p.Status == TrainingProposalStatus.Proposed || p.Status == TrainingProposalStatus.Declined).ToListAsync();
            var now = DateTime.UtcNow;
            int added = 0;
            // A proposal on a version no longer in force (superseded, obsolete, or replaced by an approved revision)
            // is withdrawn: the version in force gets its own proposals below.
            var allLive = (await LiveDocumentsAsync()).Select(d => d.Id).ToHashSet();
            foreach (var p in proposals.Where(p => p.Status == TrainingProposalStatus.Proposed && !allLive.Contains(p.AppDocumentId)).ToList())
            {
                p.Status = TrainingProposalStatus.Withdrawn;
                p.DecidedOn = now;
                p.DecisionNote = "The document version is no longer the one in force.";
                Audit(p.Id, "Proposal Withdrawn", "Proposed", "Withdrawn", by, p.DecisionNote);
                proposals.Remove(p);
            }
            foreach (var p in proposals.Where(p => p.Status == TrainingProposalStatus.Proposed && p.Reason == TrainingProposalReason.RoleRequirement
                                                  && noLines.Contains(p.AppDocumentId)).ToList())
            {
                p.Status = TrainingProposalStatus.Withdrawn;
                p.DecidedOn = now;
                p.DecisionNote = "The document no longer lists training requirements for this role.";
                Audit(p.Id, "Proposal Withdrawn", "Proposed", "Withdrawn", by, p.DecisionNote);
                proposals.Remove(p);
            }
            // Lookups (instead of searching every list for every person × document): fast with hundreds of each.
            var proposalsOf = proposals.GroupBy(p => (p.AppDocumentId, p.TraineeId)).ToDictionary(g => g.Key, g => g.ToList());
            var rowsOfUser = rows.GroupBy(x => x.TraineeId).ToDictionary(g => g.Key, g => g.ToList());
            var noRows = new List<UserTraining>();

            foreach (var d in docs)
            {
                var lines = inForce[d.Id];
                var cycleType = await CycleTypeAsync(d.Id);
                foreach (var u in people)
                {
                    var userRoles = roles.TryGetValue(u.Id, out var r) ? r : new HashSet<string>();
                    var needed = Needed(lines, userRoles);
                    var open = proposalsOf.TryGetValue((d.Id, u.Id), out var op) ? op : new List<TrainingProposal>();
                    var mine = rowsOfUser.TryGetValue(u.Id, out var mr) ? mr : noRows;
                    if (needed == null)
                    {
                        foreach (var p in open.Where(p => p.Status == TrainingProposalStatus.Proposed && p.Reason == TrainingProposalReason.RoleRequirement))
                        {
                            p.Status = TrainingProposalStatus.Withdrawn;
                            p.DecidedOn = now;
                            p.DecisionNote = "No longer required by the person's roles.";
                            Audit(p.Id, "Proposal Withdrawn", "Proposed", "Withdrawn", by, p.DecisionNote);
                        }
                        continue;
                    }
                    // An open proposal (any reason), or a role proposal declined for this version, stops a new one; a
                    // declined RETRAINING request does not (it says nothing about what the person's role requires)
                    if (open.Any(p => p.Status == TrainingProposalStatus.Proposed
                                      || p.Reason == TrainingProposalReason.RoleRequirement)) continue;
                    var fullDone = mine.Any(x => x.Status == UserTrainingStatus.Completed
                                                 && familyOf.TryGetValue(x.Training!.PolicyId, out var f) && f == d.DocumentId
                                                 && (needed == TrainingType.ReadAndAcknowledge || x.Training.TrainingType == TrainingType.CompetencyAssessment));
                    var onThis = mine.Where(x => x.Training!.PolicyId == d.Id && x.Status != UserTrainingStatus.Cancelled
                                                 && x.Training.Status != OpenQMS.Models.Training.TrainingStatus.Cancelled).ToList();
                    // Trained on this version already — unless the role needs a Competency Assessment the person never
                    // completed and nothing is running (e.g. the requirement became Competency after they read it):
                    // then the Competency Assessment is proposed, so the gap never stays without a next step.
                    var competencyGap = needed == TrainingType.CompetencyAssessment && !fullDone
                                        && onThis.All(x => x.Status == UserTrainingStatus.Completed);
                    if (onThis.Count > 0 && !competencyGap)
                        continue;
                    var role = lines.Where(l => userRoles.Contains(l.RoleName)).OrderByDescending(l => l.TrainingType).First().RoleName;
                    var p2 = new TrainingProposal
                    {
                        AppDocumentId = d.Id, TraineeId = u.Id, RoleName = role, Reason = TrainingProposalReason.RoleRequirement,
                        TrainingType = fullDone ? cycleType : needed.Value, CreatedOn = now,
                        Note = onThis.Count > 0 ? "Read this version; the role requires a Competency Assessment."
                             : fullDone ? "Trained on an earlier version." : null
                    };
                    _db.TrainingProposal.Add(p2);
                    proposals.Add(p2);
                    proposalsOf[(d.Id, u.Id)] = new List<TrainingProposal> { p2 };
                    added++;
                }
            }
            if (added > 0 || _db.ChangeTracker.HasChanges())
            {
                await _db.SaveChangesAsync();
                var docNo = docs.ToDictionary(d => d.Id, d => $"{d.DocumentId} v{d.Version:0.00}");
                foreach (var p in proposals.Where(p => p.CreatedOn == now && p.Status == TrainingProposalStatus.Proposed))
                    Audit(p.Id, "Training Proposed", null, "Proposed", by,
                        $"Role {p.RoleName} requires {docNo[p.AppDocumentId]}; {TypeName(p.TrainingType)}.");
                if (added > 0)
                    await QueueProposalEmailsAsync(added, people, roles, by);
                await _db.SaveChangesAsync();
            }
            return added;
        }

        /// <summary>One e-mail to each active Quality Manager and Authorised Person (not the person whose action caused it)
        /// when assignment e-mails are on.</summary>
        private async Task QueueProposalEmailsAsync(int count, List<AppUser> people, Dictionary<int, HashSet<string>> roles, string by)
        {
            var settings = await _db.SystemSettings.FindAsync(1);
            if (settings?.SendAssignmentEmails != true) return;
            foreach (var u in people.Where(u => !string.IsNullOrWhiteSpace(u.Email)
                         && roles.TryGetValue(u.Id, out var r)
                         && (r.Contains(OpenQMS.Authorization.Constants.QualityManagerRole) || r.Contains(OpenQMS.Authorization.Constants.AuthorisedPersonRole))
                         && !string.Equals(u.UserName, by, StringComparison.OrdinalIgnoreCase)))
                _db.EmailOutbox.Add(OpenQMS.Services.Email.TrainingProposalEmail.Compose(u, count, settings));
        }

        /// <summary>Changes to training requirements waiting for a Quality Manager or Authorised Person, oldest first.</summary>
        public Task<List<TrainingRequirementChange>> PendingChangesAsync() =>
            _db.TrainingRequirementChange.Include(c => c.Document).Include(c => c.PreparedBy)
                .Where(c => c.Status == TrainingRequirementChangeStatus.Pending && c.Document != null && !c.Document.IsDeleted)
                .OrderBy(c => c.PreparedOn).ToListAsync();

        /// <summary>One e-mail to each active Quality Manager and Authorised Person (not the person who prepared it)
        /// that a training requirement change waits for approval, when assignment e-mails are on. Saved by the caller.</summary>
        public async Task QueueChangeEmailsAsync(string by)
        {
            var settings = await _db.SystemSettings.FindAsync(1);
            if (settings?.SendAssignmentEmails != true) return;
            var roles = await RolesByUserAsync();
            var people = await _db.Users.Where(u => u.Email != null).ToListAsync();
            foreach (var u in people.Where(u => TaskAssignmentService.IsActive(u)
                         && roles.TryGetValue(u.Id, out var r)
                         && (r.Contains(OpenQMS.Authorization.Constants.QualityManagerRole) || r.Contains(OpenQMS.Authorization.Constants.AuthorisedPersonRole))
                         && !string.Equals(u.UserName, by, StringComparison.OrdinalIgnoreCase)))
                _db.EmailOutbox.Add(OpenQMS.Services.Email.TrainingRequirementChangeEmail.Compose(u, settings));
        }

        /// <summary>The strongest type used by the approval cycles of this version (R&A when none).</summary>
        private async Task<TrainingType> CycleTypeAsync(int docId)
        {
            var types = await _db.DocumentTrainingRequirement.Where(r => r.DocumentId == docId)
                .Select(r => r.Training.TrainingType).ToListAsync();
            return types.Count == 0 ? TrainingType.ReadAndAcknowledge : types.Max();
        }

        /// <summary>The next free training number (TRN-0001 …), as document approval makes them.</summary>
        public async Task<string> NextTrainingIdAsync()
        {
            var ids = await _db.Training.Select(t => t.TrainingId).ToListAsync();
            var max = ids.Select(s => { var p = s?.Split('-'); return p?.Length == 2 && int.TryParse(p[1], out var n) ? n : 0; })
                .DefaultIfEmpty(0).Max();
            return $"TRN-{(max + 1).ToString().PadLeft(4, '0')}";
        }

        public void Audit(int proposalId, string action, string? from, string? to, string by, string? notes) =>
            _db.MasterDataAuditLog.Add(new MasterDataAuditLog
            {
                EntityType = "TrainingProposal", ParentId = proposalId, Action = action, FromStatus = from, ToStatus = to,
                PerformedBy = by, PerformedOn = DateTime.UtcNow, Notes = notes
            });

        /// <summary>Role change / deactivation / reactivation: end what is no longer needed, recalculate the trainings
        /// concerned (a document whose remaining trainees are all done becomes Effective) and propose what is now needed.</summary>
        public async Task AfterUserChangeAsync(AppUser user, string by, bool deactivated, DocumentWorkflowService docs)
        {
            var touched = await EndForChangedRolesAsync(user, by, deactivated);
            await _db.SaveChangesAsync();
            foreach (var tid in touched)
            {
                var t = await _db.Training.FirstAsync(x => x.Id == tid);
                await docs.RecalculateTrainingStatusAsync(t);
                await _db.SaveChangesAsync();
                await docs.CheckAndAutoEffective(t.Id, by);
                await _db.SaveChangesAsync();
            }
            await SyncProposalsAsync(by);
        }

        // ── Roles taken away ─────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// After a person's roles changed: open role proposals no longer needed are withdrawn, and open trainee rows
        /// that came through a role and are no longer needed by any remaining role are cancelled (audit note in the
        /// training). After a deactivation: every open proposal and open trainee row of the person ends (they can no
        /// longer sign in to complete it). Returns the trainings whose status must be recalculated.
        /// </summary>
        public async Task<List<int>> EndForChangedRolesAsync(AppUser user, string by, bool deactivated = false)
        {
            var roles = deactivated ? new HashSet<string>() : (await _users.GetRolesAsync(user)).ToHashSet();
            var now = DateTime.UtcNow;
            var touched = new List<int>();

            foreach (var p in await _db.TrainingProposal.Where(p => p.TraineeId == user.Id && p.Status == TrainingProposalStatus.Proposed).ToListAsync())
            {
                var lines = await _db.TrainingRoleRequirement
                    .Where(r => r.AppDocumentId == p.AppDocumentId && r.InForceFrom != null && r.InForceTo == null).ToListAsync();
                if (!deactivated && (p.Reason == TrainingProposalReason.Retrain || Needed(lines, roles) != null)) continue;
                p.Status = TrainingProposalStatus.Withdrawn;
                p.DecidedOn = now;
                p.DecisionNote = deactivated ? "Account deactivated." : "No longer required by the person's roles.";
                Audit(p.Id, "Proposal Withdrawn", "Proposed", "Withdrawn", by, p.DecisionNote);
            }

            var open = await _db.UserTraining.Include(ut => ut.Training)
                .Where(ut => ut.TraineeId == user.Id && (deactivated || ut.AssignedViaRole != null)
                             && ut.Status != UserTrainingStatus.Completed && ut.Status != UserTrainingStatus.Cancelled
                             && ut.Status != UserTrainingStatus.Failed   // a failed attempt is kept as evidence, never rewritten
                             && ut.Training != null && !ut.Training.IsDeleted
                             && ut.Training.Status != OpenQMS.Models.Training.TrainingStatus.Completed
                             && ut.Training.Status != OpenQMS.Models.Training.TrainingStatus.Cancelled)
                .ToListAsync();
            foreach (var ut in open)
            {
                if (!deactivated && roles.Contains(ut.AssignedViaRole!)) continue;
                var lines = await _db.TrainingRoleRequirement
                    .Where(r => r.AppDocumentId == ut.Training!.PolicyId && r.InForceFrom != null && r.InForceTo == null).ToListAsync();
                if (Needed(lines, roles) != null) continue;
                var from = ut.Status.ToString();
                ut.Status = UserTrainingStatus.Cancelled;
                _db.MasterDataAuditLog.Add(new MasterDataAuditLog
                {
                    EntityType = "Training", ParentId = ut.TrainingId, Action = "Trainee Removed", FromStatus = from, ToStatus = "Cancelled",
                    PerformedBy = by, PerformedOn = now,
                    Notes = deactivated
                        ? $"{TaskAssignmentService.DisplayName(user)} ({user.Email}): account deactivated."
                        : $"{TaskAssignmentService.DisplayName(user)} ({user.Email}) no longer holds the role {ut.AssignedViaRole}, and no other role of theirs requires this document."
                });
                touched.Add(ut.TrainingId);
            }
            return touched.Distinct().ToList();
        }
    }
}
