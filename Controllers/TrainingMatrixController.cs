using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenQMS.Data;
using OpenQMS.Localization;
using OpenQMS.Models;
using OpenQMS.Services;
using OpenQMS.Services.Trainings;
using OpenQMS.Services.Workflow;
using static OpenQMS.Localization.RecordText;

namespace OpenQMS.Controllers
{
    /// <summary>
    /// Training Matrix: which roles must be trained on which documents (role × document), and where each person
    /// stands on each document (person × document), from the live data. Printable and exportable as audit evidence.
    /// </summary>
    [Authorize(Roles = "Administrator,QualityManager,RegulatoryManager,Trainer,AuthorisedPerson,Auditor")]
    public class TrainingMatrixController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<AppUser> _users;
        private readonly TrainingRequirementService _svc;

        public TrainingMatrixController(ApplicationDbContext db, UserManager<AppUser> users, TrainingRequirementService svc)
        {
            _db = db;
            _users = users;
            _svc = svc;
        }

        public sealed class MatrixData
        {
            public List<AppDocument> Documents { get; init; } = new();
            public List<string> Roles { get; init; } = new();
            public Dictionary<int, List<TrainingRoleRequirement>> Lines { get; init; } = new();
            public List<AppUser> People { get; init; } = new();
            public Dictionary<int, HashSet<string>> RolesOf { get; init; } = new();
            public Dictionary<(int user, int doc), TrainingRequirementService.PersonState> States { get; init; } = new();
            public string? Role { get; init; }
            public int? PersonId { get; init; }
            public string? Category { get; init; }
            public bool GapsOnly { get; init; }
            public string? DocType { get; init; }
            public int? DocumentId { get; init; }
            public bool HideEmpty { get; init; }
            public List<AppUser> AllPeople { get; init; } = new();
            public List<AppDocument> AllDocuments { get; init; } = new();   // for the document filter
            public List<string> ShownRoles { get; init; } = new();          // rows of the by-role view
        }

        private async Task<MatrixData> LoadAsync(string? role, int? personId, string? category, bool gapsOnly,
                                                 string? docType = null, int? documentId = null, bool hideEmpty = false)
        {
            var docs = await _svc.LiveDocumentsAsync();
            var lines = await _svc.InForceAsync(docs.Select(d => d.Id));
            docs = docs.Where(d => lines.ContainsKey(d.Id)).OrderBy(d => d.DocumentId).ToList();
            var allDocs = docs;
            if (!string.IsNullOrEmpty(category) && Enum.TryParse<AppDocument.DocumentCategory>(category, out var cat))
                docs = docs.Where(d => d.Category == cat).ToList();
            if (!string.IsNullOrEmpty(docType) && Enum.TryParse<AppDocument.DocumentType>(docType, out var dt))
                docs = docs.Where(d => d.DocType == dt).ToList();
            if (documentId.HasValue)
                docs = docs.Where(d => d.Id == documentId).ToList();
            if (!string.IsNullOrEmpty(role))
                docs = docs.Where(d => lines[d.Id].Any(l => l.RoleName == role)).ToList();

            var rolesOf = await _svc.RolesByUserAsync();
            var allPeople = (await _users.Users.ToListAsync()).Where(TaskAssignmentService.IsActive)
                .OrderBy(u => u.LastName).ThenBy(u => u.FirstName).ToList();
            var people = allPeople;
            if (!string.IsNullOrEmpty(role))
                people = people.Where(u => rolesOf.TryGetValue(u.Id, out var r) && r.Contains(role)).ToList();
            if (personId.HasValue)
                people = people.Where(u => u.Id == personId).ToList();

            var states = await _svc.StatesAsync(people, docs);
            if (gapsOnly)
                people = people.Where(u => docs.Any(d => states[(u.Id, d.Id)].Cell is not (MatrixCell.Trained or MatrixCell.NotRequired))).ToList();
            if (hideEmpty)
                people = people.Where(u => docs.Any(d => states[(u.Id, d.Id)].Cell != MatrixCell.NotRequired)).ToList();

            // By role: every role (as By person shows every person); one role when filtered; optionally only roles
            // that something shown requires.
            var allRoles = await _db.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync();
            var shownRoles = string.IsNullOrEmpty(role) ? allRoles : allRoles.Where(r => r == role).ToList();
            if (hideEmpty)
                shownRoles = shownRoles.Where(r => docs.Any(d => lines[d.Id].Any(l => l.RoleName == r))).ToList();

            return new MatrixData
            {
                Documents = docs,
                Roles = allRoles,
                ShownRoles = shownRoles,
                AllDocuments = allDocs,
                DocType = docType, DocumentId = documentId, HideEmpty = hideEmpty,
                Lines = lines,
                People = people,
                RolesOf = rolesOf,
                States = states,
                Role = role, PersonId = personId, Category = category, GapsOnly = gapsOnly,
                AllPeople = allPeople
            };
        }

        // GET: TrainingMatrix
        public async Task<IActionResult> Index(string? role, int? personId, string? category, bool gapsOnly = false, string view = "people",
                                               string? docType = null, int? documentId = null, bool hideEmpty = false)
        {
            ViewBag.View = view == "roles" ? "roles" : "people";
            ViewBag.Generated = $"{SiteTime.Now:dd MMM yyyy HH:mm} {SiteTime.Label}";
            ViewBag.GeneratedBy = _users.GetUserName(User);
            ViewBag.MayRetrain = User.IsInRole(OpenQMS.Authorization.Constants.QualityManagerRole)
                              || User.IsInRole(OpenQMS.Authorization.Constants.AuthorisedPersonRole)
                              || User.IsInRole(OpenQMS.Authorization.Constants.TrainerRole);
            return View(await LoadAsync(role, personId, category, gapsOnly, docType, documentId, hideEmpty));
        }

        // GET: TrainingMatrix/Export — Excel: role × document, person × document, detail list, export info
        [RecordLanguage]
        public async Task<IActionResult> Export(string? role, int? personId, string? category, bool gapsOnly = false,
                                                string? docType = null, int? documentId = null, bool hideEmpty = false)
        {
            var m = await LoadAsync(role, personId, category, gapsOnly, docType, documentId, hideEmpty);
            using var wb = new XLWorkbook();
            var generated = R("Generated: {0}", $"{SiteTime.Now:dd MMM yyyy HH:mm} {SiteTime.Label}") + " — " + (_users.GetUserName(User) ?? "");
            var filters = R("Filters: role {0}; person {1}; category {2}; document type {3}; document {4}; only people with training outstanding {5}; hide roles and people with nothing required {6}",
                string.IsNullOrEmpty(role) ? R("All") : R(EnumHelper.RoleName(role)),
                personId.HasValue ? (m.People.FirstOrDefault()?.Email ?? "-") : R("All"),
                string.IsNullOrEmpty(category) ? R("All") : category,
                string.IsNullOrEmpty(docType) ? R("All") : docType,
                documentId.HasValue ? (m.Documents.FirstOrDefault()?.DocumentId ?? "-") : R("All"),
                gapsOnly ? R("Yes") : R("No"), hideEmpty ? R("Yes") : R("No"));

            void Title(IXLWorksheet ws, string title)
            {
                ws.Cell(1, 1).Value = title;
                ws.Cell(1, 1).Style.Font.Bold = true;
                ws.Cell(1, 1).Style.Font.FontSize = 14;
                ws.Cell(2, 1).Value = generated;
                ws.Cell(3, 1).Value = filters;
            }
            void Head(IXLCell c, string v)
            {
                c.Value = v;
                c.Style.Font.Bold = true;
                c.Style.Fill.BackgroundColor = ExcelExportHelper.HeaderFill;
                c.Style.Font.FontColor = XLColor.White;
                c.Style.Alignment.WrapText = true;
            }
            string DocHead(AppDocument d) => $"{d.DocumentId} v{d.Version:0.00}\n{d.Title}";

            // Sheet 1: role × document
            var ws1 = wb.Worksheets.Add(Sheet(R("Role x Document")));
            Title(ws1, R("Training Matrix — required training by role"));
            Head(ws1.Cell(5, 1), R("Role"));
            for (int j = 0; j < m.Documents.Count; j++) Head(ws1.Cell(5, j + 2), DocHead(m.Documents[j]));
            int r = 6;
            foreach (var role1 in m.ShownRoles)
            {
                ws1.Cell(r, 1).Value = R(EnumHelper.RoleName(role1));
                for (int j = 0; j < m.Documents.Count; j++)
                {
                    var l = m.Lines[m.Documents[j].Id].FirstOrDefault(x => x.RoleName == role1);
                    ws1.Cell(r, j + 2).Value = l == null ? "—" : RE(l.TrainingType);   // "—": not required for this role
                }
                r++;
            }
            ws1.Column(1).Width = 26;
            for (int j = 0; j < m.Documents.Count; j++) ws1.Column(j + 2).Width = 22;
            ws1.SheetView.Freeze(5, 1);

            // Sheet 2: person × document
            var ws2 = wb.Worksheets.Add(Sheet(R("Person x Document")));
            Title(ws2, R("Training Matrix — status by person"));
            Head(ws2.Cell(5, 1), R("Person"));
            Head(ws2.Cell(5, 2), R("Email"));
            for (int j = 0; j < m.Documents.Count; j++) Head(ws2.Cell(5, j + 3), DocHead(m.Documents[j]));
            r = 6;
            foreach (var u in m.People)
            {
                ws2.Cell(r, 1).Value = TaskAssignmentService.DisplayName(u);
                ws2.Cell(r, 2).Value = u.Email;
                for (int j = 0; j < m.Documents.Count; j++)
                {
                    var s = m.States[(u.Id, m.Documents[j].Id)];
                    var c = ws2.Cell(r, j + 3);
                    c.Value = s.Cell == MatrixCell.NotRequired ? "—" : RE(s.Cell);   // "—": not required for this person's roles
                    var colour = s.Cell switch
                    {
                        MatrixCell.Trained => "#D4EDDA",
                        MatrixCell.Overdue or MatrixCell.NotAssigned or MatrixCell.FullTrainingMissing => "#F8D7DA",
                        MatrixCell.InProgress or MatrixCell.WaitingForTrainer or MatrixCell.Proposed => "#FFF3CD",
                        _ => null
                    };
                    if (colour != null) c.Style.Fill.BackgroundColor = XLColor.FromHtml(colour);
                }
                r++;
            }
            ws2.Column(1).Width = 24;
            ws2.Column(2).Width = 28;
            for (int j = 0; j < m.Documents.Count; j++) ws2.Column(j + 3).Width = 20;
            ws2.SheetView.Freeze(5, 2);

            // Sheet 3: one line per person and required document
            var ws3 = wb.Worksheets.Add(Sheet(R("Detail")));
            Title(ws3, R("Training Matrix — detail"));
            var heads = new[] { R("Person"), R("Email"), R("Roles"), R("Document"), R("Version"), R("Title"), R("Required training"),
                                R("Status"), R("Training ID"), R("Due Date"), R("Completed On") };
            for (int i = 0; i < heads.Length; i++) Head(ws3.Cell(5, i + 1), heads[i]);
            r = 6;
            var trainingNos = await _db.Training.Where(t => m.States.Values.Select(s => s.TrainingId).Contains(t.Id))
                .ToDictionaryAsync(t => t.Id, t => t.TrainingId);
            foreach (var u in m.People)
                foreach (var d in m.Documents)
                {
                    var s = m.States[(u.Id, d.Id)];
                    if (s.Cell == MatrixCell.NotRequired && s.TrainingId == null) continue;
                    ws3.Cell(r, 1).Value = TaskAssignmentService.DisplayName(u);
                    ws3.Cell(r, 2).Value = u.Email;
                    ws3.Cell(r, 3).Value = string.Join(", ", (m.RolesOf.TryGetValue(u.Id, out var ur) ? ur : new()).OrderBy(x => x).Select(x => R(EnumHelper.RoleName(x))));
                    ws3.Cell(r, 4).Value = d.DocumentId;
                    ws3.Cell(r, 5).Value = d.Version.ToString("0.00");
                    ws3.Cell(r, 6).Value = d.Title;
                    ws3.Cell(r, 7).Value = s.Needed == null ? R("Not required") : RE(s.Needed);
                    ws3.Cell(r, 8).Value = RE(s.Cell);
                    ws3.Cell(r, 9).Value = s.TrainingId is { } tid && trainingNos.TryGetValue(tid, out var no) ? no : "—";
                    ws3.Cell(r, 10).Value = s.DueDate?.ToString("dd MMM yyyy") ?? "—";
                    ws3.Cell(r, 11).Value = s.CompletedOn.ToSite()?.ToString("dd MMM yyyy") ?? "—";
                    r++;
                }
            ws3.Columns().AdjustToContents(10, 50);
            ws3.SheetView.FreezeRows(5);

            ExcelExportHelper.AddExportInfoSheet(wb, _users.GetUserName(User) ?? "Unknown", R("Training Matrix"), m.People.Count);
            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"TrainingMatrix_{SiteTime.Today:yyyyMMdd}.xlsx");
        }
    }
}
