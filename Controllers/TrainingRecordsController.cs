using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenQMS.Authorization;
using OpenQMS.Data;
using OpenQMS.Localization;
using OpenQMS.Models;
using OpenQMS.Models.Navigation;
using OpenQMS.Services;
using OpenQMS.Services.Trainings;
using OpenQMS.Services.Workflow;
using static OpenQMS.Localization.RecordText;

namespace OpenQMS.Controllers
{
    /// <summary>
    /// Training record per person (1.5.0): one page — printable, exportable — with everything about one person's
    /// training, for an inspector who asks "show me this person's training file": what their roles require now (the
    /// same states as the Training Matrix), every training they were in (failed and cancelled attempts included, with
    /// signatures and certificates), proposed trainings and retraining requests, and their role and account history.
    /// People who see every training open anyone's record (deactivated people included); everyone opens their own.
    /// </summary>
    [Authorize]
    public class TrainingRecordsController : Controller
    {
        public const string SeesAll = "Administrator,QualityManager,RegulatoryManager,Trainer,AuthorisedPerson,Auditor";

        private readonly ApplicationDbContext _db;
        private readonly UserManager<AppUser> _users;
        private readonly TrainingRequirementService _svc;

        public TrainingRecordsController(ApplicationDbContext db, UserManager<AppUser> users, TrainingRequirementService svc)
        {
            _db = db;
            _users = users;
            _svc = svc;
        }

        public sealed class CurrentLine
        {
            public AppDocument Document = default!;
            public TrainingRequirementService.PersonState State = default!;
            public string? TrainingNo;
        }

        public sealed class HistoryLine
        {
            public UserTraining Row = default!;
            public Training Training = default!;
            public AppDocument? Document;
            public DateTime? DoneOn;            // acknowledged (R&A) or competency verified (CA)
            public string? CancelNote;          // why the person's part was cancelled (from the training's audit trail)
            public IssuedRecordCopy? Certificate;
            public int Evidence;                // evidence files uploaded for this attempt
        }

        public sealed class RecordData
        {
            public AppUser Person = default!;
            public bool Active;
            public List<string> Roles = new();
            public List<CurrentLine> Current = new();
            public List<HistoryLine> History = new();
            public List<TrainingProposal> Proposals = new();
            public List<UserAuditLog> Account = new();
            public bool Own;
        }

        private bool MaySeeAll() => SeesAll.Split(',').Any(User.IsInRole);

        // GET: TrainingRecords — choose a person (people who see every training)
        [Authorize(Roles = SeesAll)]
        public async Task<IActionResult> Index(int? userId)
        {
            ViewBag.People = (await _users.Users.ToListAsync())
                .OrderBy(u => u.LastName).ThenBy(u => u.FirstName).ToList();
            ViewBag.RolesOf = await _svc.RolesByUserAsync();
            ViewBag.UserId = userId;
            Stamp();
            if (userId == null) return View((RecordData?)null);
            var data = await LoadAsync(userId.Value);
            return data == null ? NotFound() : View(data);
        }

        // GET: TrainingRecords/Mine — your own record (everyone)
        public async Task<IActionResult> Mine()
        {
            var me = await _users.GetUserAsync(User);
            if (me == null) return Forbid();
            Stamp();
            ViewBag.People = null;
            return View("Index", await LoadAsync(me.Id));
        }

        private void Stamp()
        {
            ViewBag.Generated = $"{SiteTime.Now:dd MMM yyyy HH:mm} {SiteTime.Label}";
            ViewBag.GeneratedBy = _users.GetUserName(User);
        }

        private async Task<RecordData?> LoadAsync(int userId)
        {
            var person = await _users.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (person == null) return null;
            var meId = (await _users.GetUserAsync(User))?.Id;
            var roles = (await _users.GetRolesAsync(person)).OrderBy(r => r).ToList();

            // 1. what the person's roles require now — exactly as the Training Matrix shows it
            var docs = await _svc.LiveDocumentsAsync();
            var lines = await _svc.InForceAsync(docs.Select(d => d.Id));
            docs = docs.Where(d => lines.ContainsKey(d.Id)).OrderBy(d => d.DocumentId).ToList();
            var states = await _svc.StatesAsync(new List<AppUser> { person }, docs);
            var current = docs.Select(d => new CurrentLine { Document = d, State = states[(person.Id, d.Id)] })
                              .Where(c => c.State.Cell != MatrixCell.NotRequired || c.State.TrainingId != null).ToList();
            var trainingNos = await _db.Training.Where(t => current.Select(c => c.State.TrainingId).Contains(t.Id))
                                                .ToDictionaryAsync(t => t.Id, t => t.TrainingId);
            foreach (var c in current)
                c.TrainingNo = c.State.TrainingId is { } tid && trainingNos.TryGetValue(tid, out var no) ? no : null;

            // 2. every training the person was in: each attempt is its own row (failed and cancelled kept)
            var rows = await _db.UserTraining.Include(ut => ut.Training)
                .Where(ut => ut.TraineeId == person.Id && ut.Training != null && !ut.Training.IsDeleted)
                .OrderByDescending(ut => ut.Id).ToListAsync();
            var docIds = rows.Select(r => r.Training!.PolicyId).Distinct().ToList();
            var docsById = await _db.AppDocument.Where(d => docIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id);
            var trainingIds = rows.Select(r => r.TrainingId).Distinct().ToList();
            var email = person.Email ?? "~";
            var removals = await _db.MasterDataAuditLog
                .Where(l => l.EntityType == "Training" && trainingIds.Contains(l.ParentId) && l.Notes != null && l.Notes.Contains(email))
                .OrderByDescending(l => l.PerformedOn).ToListAsync();
            var lastRemoval = removals.GroupBy(l => l.ParentId).ToDictionary(g => g.Key, g => g.First());   // newest per training
            var rowIds = rows.Select(r => r.Id).ToList();
            var certs = await _db.IssuedRecordCopies
                .Where(c => c.Kind == IssuedRecordKinds.TrainingCertificate && rowIds.Contains(c.SourceId) && c.SupersededOn == null)
                .ToListAsync();
            var certByRow = certs.GroupBy(c => c.SourceId).ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.CreatedOn).First());
            var evidence = (await _db.TrainingAttachment.Where(a => rowIds.Contains(a.UserTrainingId))
                    .Select(a => a.UserTrainingId).ToListAsync())   // file contents are not loaded
                .GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
            var history = rows.Select(r => new HistoryLine
            {
                Row = r,
                Training = r.Training!,
                Document = docsById.TryGetValue(r.Training!.PolicyId, out var d) ? d : null,
                DoneOn = r.Training.TrainingType == TrainingType.CompetencyAssessment ? r.CompetencyVerifiedOn : r.ReadAcknowledgedOn,
                CancelNote = r.Status == UserTrainingStatus.Cancelled
                    ? Reason(lastRemoval.TryGetValue(r.TrainingId, out var rm) ? rm.Notes : null, email) : null,
                Certificate = certByRow.TryGetValue(r.Id, out var cert) ? cert : null,
                Evidence = evidence.TryGetValue(r.Id, out var n) ? n : 0
            }).ToList();

            // 3. proposed trainings and retraining requests — the ones still waiting for a decision first
            var proposals = (await _db.TrainingProposal.Include(p => p.Document).Include(p => p.DecidedBy)
                    .Where(p => p.TraineeId == person.Id).ToListAsync())
                .OrderBy(p => p.Status == TrainingProposalStatus.Proposed ? 0 : 1).ThenByDescending(p => p.CreatedOn).ToList();

            // 4. account and role history
            var account = await _db.UserAuditLog
                .Where(l => l.UserId == person.Id && (l.Action == "User Created" || l.Action == "Role Added" || l.Action == "Role Removed"
                                                      || l.Action == "Account Activated" || l.Action == "Account Deactivated"))
                .OrderByDescending(l => l.PerformedOn).ToListAsync();

            return new RecordData
            {
                Person = person, Active = TaskAssignmentService.IsActive(person), Roles = roles,
                Current = current, History = history, Proposals = proposals, Account = account,
                Own = meId == person.Id
            };
        }

        /// <summary>"Required now: 12 documents — Trained 9 · Overdue 1 · In progress 2" (only the states that occur).</summary>
        public static IEnumerable<(MatrixCell Cell, int Count)> CurrentCounts(RecordData m) =>
            m.Current.GroupBy(c => c.State.Cell).Select(g => (g.Key, g.Count()))
                .OrderBy(x => x.Key == MatrixCell.Trained ? 1 : 0).ThenBy(x => x.Key);

        public static bool Outstanding(MatrixCell c) => c != MatrixCell.Trained && c != MatrixCell.NotRequired;

        /// <summary>The audit note is "Name (e-mail): reason" — on the person's own record only the reason is shown.</summary>
        private static string? Reason(string? note, string email)
        {
            if (note == null) return null;
            var i = note.IndexOf($"({email}):", StringComparison.OrdinalIgnoreCase);
            return i < 0 ? note : note[(i + email.Length + 3)..].Trim();
        }

        // GET: TrainingRecords/Export/5 — Excel (people who see every training, or the person themselves)
        [RecordLanguage]
        public async Task<IActionResult> Export(int id)
        {
            var me = await _users.GetUserAsync(User);
            if (me == null || (!MaySeeAll() && me.Id != id)) return Forbid();
            var m = await LoadAsync(id);
            if (m == null) return NotFound();

            using var wb = new XLWorkbook();
            var name = TaskAssignmentService.DisplayName(m.Person);
            var generated = R("Generated: {0}", $"{SiteTime.Now:dd MMM yyyy HH:mm} {SiteTime.Label}") + " — " + (_users.GetUserName(User) ?? "");
            var who = $"{name} ({m.Person.Email}) — {(m.Active ? R("Active") : R("Deactivated"))} — "
                      + R("Roles") + ": " + (m.Roles.Count == 0 ? "—" : string.Join(", ", m.Roles.Select(r => R(EnumHelper.RoleName(r)))));
            string D(DateTime? d) => d.HasValue ? d.Value.ToSite().ToString("dd MMM yyyy") : "—";
            string S(string? s) => string.IsNullOrWhiteSpace(s) ? "—" : s;

            IXLWorksheet Sheet1(string sheet, string title, string[] heads)
            {
                var ws = wb.Worksheets.Add(Sheet(sheet));
                ws.Cell(1, 1).Value = title; ws.Cell(1, 1).Style.Font.Bold = true; ws.Cell(1, 1).Style.Font.FontSize = 14;
                ws.Cell(2, 1).Value = who;
                ws.Cell(3, 1).Value = generated;
                for (int i = 0; i < heads.Length; i++)
                {
                    var c = ws.Cell(5, i + 1); c.Value = heads[i]; c.Style.Font.Bold = true;
                    c.Style.Fill.BackgroundColor = ExcelExportHelper.HeaderFill; c.Style.Font.FontColor = XLColor.White;
                }
                ws.SheetView.FreezeRows(5);
                return ws;
            }

            var ws1 = Sheet1(R("Required now"), R("Training record — required now"),
                new[] { R("Document"), R("Version"), R("Title"), R("Required training"), R("Status"), R("Training ID"), R("Due Date"), R("Completed On") });
            ws1.Cell(4, 1).Value = R("Required now: {0} documents", m.Current.Count.ToString())
                + (m.Current.Count == 0 ? "" : " — " + string.Join(" · ", CurrentCounts(m).Select(x => $"{RE(x.Cell)} {x.Count}")));
            int r = 6;
            foreach (var c in m.Current)
            {
                ws1.Cell(r, 1).Value = c.Document.DocumentId; ws1.Cell(r, 2).Value = c.Document.Version.ToString("0.00");
                ws1.Cell(r, 3).Value = c.Document.Title;
                ws1.Cell(r, 4).Value = c.State.Needed == null ? R("Not required") : RE(c.State.Needed);
                ws1.Cell(r, 5).Value = RE(c.State.Cell); ws1.Cell(r, 6).Value = S(c.TrainingNo);
                ws1.Cell(r, 7).Value = c.State.DueDate?.ToString("dd MMM yyyy") ?? "—"; ws1.Cell(r, 8).Value = D(c.State.CompletedOn);
                r++;
            }
            if (m.Current.Count == 0) ws1.Cell(6, 1).Value = R("No document requires training for this person's roles.");

            var ws2 = Sheet1(R("Training history"), R("Training record — history"),
                new[] { R("Training ID"), R("Training"), R("Document"), R("Version"), R("Type"), R("Through role"), R("Status"),
                        R("Due Date"), R("Acknowledged On"), R("Competency verified by"), R("Competency verified on"), R("Notes"),
                        R("Certificate"), R("Evidence files") });
            r = 6;
            foreach (var h in m.History)
            {
                ws2.Cell(r, 1).Value = h.Training.TrainingId; ws2.Cell(r, 2).Value = h.Training.Name;
                ws2.Cell(r, 3).Value = S(h.Document?.DocumentId); ws2.Cell(r, 4).Value = h.Training.SourceDocumentVersion?.ToString("0.00") ?? h.Document?.Version.ToString("0.00") ?? "—";
                ws2.Cell(r, 5).Value = RE(h.Training.TrainingType);
                ws2.Cell(r, 6).Value = h.Row.AssignedViaRole == null ? R("Named") : R(EnumHelper.RoleName(h.Row.AssignedViaRole));
                ws2.Cell(r, 7).Value = RE(h.Row.Status);
                ws2.Cell(r, 8).Value = h.Training.DueDate?.ToString("dd MMM yyyy") ?? "—";
                ws2.Cell(r, 9).Value = D(h.Row.ReadAcknowledgedOn);
                ws2.Cell(r, 10).Value = S(h.Row.CompetencyVerifiedBy); ws2.Cell(r, 11).Value = D(h.Row.CompetencyVerifiedOn);
                ws2.Cell(r, 12).Value = S(h.CancelNote ?? h.Row.CompetencyNotes);
                ws2.Cell(r, 13).Value = h.Certificate == null ? "—" : $"{D(h.Certificate.CreatedOn)} · SHA-256 {h.Certificate.Sha256[..16]}…";
                ws2.Cell(r, 14).Value = h.Evidence.ToString();
                r++;
            }
            if (m.History.Count == 0) ws2.Cell(6, 1).Value = R("No training yet.");

            var ws3 = Sheet1(R("Proposals"), R("Training record — proposed trainings and retraining"),
                new[] { R("Proposed on"), R("Document"), R("Version"), R("Reason"), R("Type"), R("Status"), R("Decided by"), R("Decided on"), R("Notes") });
            r = 6;
            foreach (var p in m.Proposals)
            {
                ws3.Cell(r, 1).Value = D(p.CreatedOn); ws3.Cell(r, 2).Value = S(p.Document?.DocumentId);
                ws3.Cell(r, 3).Value = p.Document?.Version.ToString("0.00") ?? "—"; ws3.Cell(r, 4).Value = RE(p.Reason);
                ws3.Cell(r, 5).Value = RE(p.TrainingType); ws3.Cell(r, 6).Value = RE(p.Status);
                ws3.Cell(r, 7).Value = p.DecidedBy == null ? "—" : TaskAssignmentService.DisplayName(p.DecidedBy);
                ws3.Cell(r, 8).Value = D(p.DecidedOn); ws3.Cell(r, 9).Value = S(p.DecisionNote ?? p.Note);
                r++;
            }
            if (m.Proposals.Count == 0) ws3.Cell(6, 1).Value = R("No proposed training or retraining.");

            var ws4 = Sheet1(R("Roles and account"), R("Training record — roles and account"),
                new[] { R("Date"), R("Change"), R("Detail"), R("By") });
            r = 6;
            foreach (var a in m.Account)
            {
                ws4.Cell(r, 1).Value = D(a.PerformedOn); ws4.Cell(r, 2).Value = R(a.Action);
                ws4.Cell(r, 3).Value = a.Action.StartsWith("Role") && a.Detail != null ? R(EnumHelper.RoleName(a.Detail)) : S(a.Detail);
                ws4.Cell(r, 4).Value = S(a.PerformedBy);
                r++;
            }
            if (m.Account.Count == 0) ws4.Cell(6, 1).Value = R("No recorded changes.");
            foreach (var ws in wb.Worksheets) ws.Columns().AdjustToContents(10, 60);

            ExcelExportHelper.AddExportInfoSheet(wb, _users.GetUserName(User) ?? "Unknown", R("Training record"), m.History.Count);
            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            var safe = new string((m.Person.Email ?? $"user{m.Person.Id}").Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"TrainingRecord_{safe}_{SiteTime.Today:yyyyMMdd}.xlsx");
        }
    }
}
