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

namespace OpenQMS.Controllers
{
    /// <summary>
    /// Training → Trainings to confirm: the trainings MintQMS proposes from the documents' training requirements, and the
    /// retrainings people ask for. Trainers, Quality Managers and Authorised Persons can prepare them (type, trainer,
    /// due date, note); a Quality Manager or Authorised Person confirms (the training starts) or declines them with an
    /// electronic signature.
    /// </summary>
    [Authorize(Roles = "QualityManager,AuthorisedPerson,Trainer")]
    public class TrainingProposalsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<AppUser> _users;
        private readonly TrainingRequirementService _svc;

        public TrainingProposalsController(ApplicationDbContext db, UserManager<AppUser> users, TrainingRequirementService svc)
        {
            _db = db;
            _users = users;
            _svc = svc;
        }

        /// <summary>One line of the grouped list: a document and its proposals waiting.</summary>
        public sealed record ProposalGroup(AppDocument Document, int Waiting, int Retrainings, int Prepared, List<string> Roles, DateTime Oldest);

        /// <summary>Back to the list the person was working in: the document's (or person's) list when the form said so.</summary>
        private IActionResult Back()
        {
            int? doc = null, user = null;
            if (Request.HasFormContentType)
            {
                if (int.TryParse(Request.Form["returnDocumentId"], out var d)) doc = d;
                if (int.TryParse(Request.Form["returnUserId"], out var u)) user = u;
            }
            return RedirectToAction(nameof(Index), new { documentId = doc, userId = user });
        }

        private bool IsApprover() =>
            User.IsInRole(Constants.QualityManagerRole) || User.IsInRole(Constants.AuthorisedPersonRole);

        // GET: TrainingProposals
        public async Task<IActionResult> Index(int? documentId, int? userId)
        {
            await _svc.SyncProposalsAsync(User.Identity?.Name ?? "System");
            // Without a document or person: one line per document (there can be thousands of proposals, e.g. at go-live);
            // with one: that document's (or person's) proposals, to prepare and confirm together.
            var grouped = !documentId.HasValue && !userId.HasValue;
            var open = new List<TrainingProposal>();
            if (grouped)
            {
                var rows = await _db.TrainingProposal.Where(p => p.Status == TrainingProposalStatus.Proposed)
                    .Select(p => new { p.AppDocumentId, p.Reason, p.RoleName, p.TrainerId, p.PreparedById, p.CreatedOn }).ToListAsync();
                var docIds = rows.Select(r => r.AppDocumentId).Distinct().ToList();
                var docs = await _db.AppDocument.Where(d => docIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id);
                ViewBag.Summary = rows.GroupBy(r => r.AppDocumentId).Where(g => docs.ContainsKey(g.Key))
                    .Select(g => new ProposalGroup(docs[g.Key], g.Count(), g.Count(r => r.Reason == TrainingProposalReason.Retrain),
                        g.Count(r => r.PreparedById != null || r.TrainerId != null),
                        g.Where(r => r.Reason == TrainingProposalReason.RoleRequirement && r.RoleName != null).Select(r => r.RoleName!).Distinct().OrderBy(x => x).ToList(),
                        g.Min(r => r.CreatedOn)))
                    .OrderBy(x => x.Document.DocumentId).ToList();
            }
            else
            {
                var q = _db.TrainingProposal.Include(p => p.Document).Include(p => p.Trainee)
                    .Where(p => p.Status == TrainingProposalStatus.Proposed);
                if (documentId.HasValue) q = q.Where(p => p.AppDocumentId == documentId);
                if (userId.HasValue) q = q.Where(p => p.TraineeId == userId);
                open = await q.OrderBy(p => p.Trainee!.LastName).ThenBy(p => p.Trainee!.FirstName).ToListAsync();
                ViewBag.FocusDocument = documentId.HasValue ? await _db.AppDocument.FirstOrDefaultAsync(d => d.Id == documentId) : null;
                ViewBag.FocusPerson = userId.HasValue ? await _db.Users.FirstOrDefaultAsync(u => u.Id == userId) : null;
            }
            var recentQ = _db.TrainingProposal.Include(p => p.Document).Include(p => p.Trainee).Include(p => p.DecidedBy)
                .Include(p => p.Training).Where(p => p.Status != TrainingProposalStatus.Proposed);
            if (documentId.HasValue) recentQ = recentQ.Where(p => p.AppDocumentId == documentId);
            if (userId.HasValue) recentQ = recentQ.Where(p => p.TraineeId == userId);
            ViewBag.Recent = await recentQ.OrderByDescending(p => p.DecidedOn).Take(50).ToListAsync();
            ViewBag.Grouped = grouped;
            ViewBag.Trainers = (await _users.GetUsersInRoleAsync(Constants.TrainerRole)).Where(TaskAssignmentService.IsActive)
                .OrderBy(u => u.UserName).ToList();
            ViewBag.MayDecide = IsApprover();
            ViewBag.PendingChanges = await _svc.PendingChangesAsync();
            return View(open);
        }

        // POST: TrainingProposals/Prepare/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Prepare(int id, TrainingType trainingType, string? trainerId, DateTime? dueDate, string? note)
        {
            var p = await _db.TrainingProposal.FirstOrDefaultAsync(x => x.Id == id);
            if (p == null) return NotFound();
            if (p.Status != TrainingProposalStatus.Proposed)
            {
                TempData["WorkflowError"] = this.T("This proposal is no longer open.");
                return Back();
            }
            if (!Enum.IsDefined(trainingType)) return BadRequest();
            if (dueDate.HasValue && dueDate.Value.Date < SiteTime.Today)
            {
                TempData["WorkflowError"] = this.T("The due date cannot be in the past.");
                return Back();
            }
            string? trainerEmail = null;
            if (!string.IsNullOrEmpty(trainerId))
            {
                var t = await _users.FindByIdAsync(trainerId);
                if (t == null || !await _users.IsInRoleAsync(t, Constants.TrainerRole)) return BadRequest();
                trainerEmail = t.Email;
            }
            var me = await _users.GetUserAsync(User);
            var before = $"{TrainingRequirementService.TypeName(p.TrainingType)}, trainer {p.TrainerId ?? "-"}, due {p.DueDate:yyyy-MM-dd}, note {p.Note ?? "-"}";
            p.TrainingType = trainingType;
            p.TrainerId = string.IsNullOrEmpty(trainerId) ? null : trainerId;
            p.DueDate = dueDate?.Date;
            p.Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
            p.PreparedById = me!.Id;
            p.PreparedOn = DateTime.UtcNow;
            _svc.Audit(p.Id, "Proposal Prepared", "Proposed", "Proposed", me.UserName ?? "",
                $"{before} → {TrainingRequirementService.TypeName(p.TrainingType)}, trainer {trainerEmail ?? "-"}, due {p.DueDate:yyyy-MM-dd}, note {p.Note ?? "-"}");
            await _db.SaveChangesAsync();
            TempData["Success"] = this.T("Proposal updated.");
            return Back();
        }

        // POST: TrainingProposals/PrepareSelected — the same training type (or each one's own), trainer, due date and note
        // for every ticked proposal (e.g. all people waiting on one document).
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PrepareSelected(int[] ids, string? bulkType, string? bulkTrainerId, DateTime? bulkDueDate, string? bulkNote)
        {
            var list = await OpenAsync(ids ?? Array.Empty<int>());
            if (list.Count == 0)
            {
                TempData["WorkflowError"] = this.T("Select at least one proposal.");
                return Back();
            }
            TrainingType? type = null;
            if (!string.IsNullOrEmpty(bulkType))
            {
                if (!Enum.TryParse<TrainingType>(bulkType, out var t) || !Enum.IsDefined(t)) return BadRequest();
                type = t;
            }
            if (bulkDueDate.HasValue && bulkDueDate.Value.Date < SiteTime.Today)
            {
                TempData["WorkflowError"] = this.T("The due date cannot be in the past.");
                return Back();
            }
            string? trainerEmail = null;
            if (!string.IsNullOrEmpty(bulkTrainerId))
            {
                var tr = await _users.FindByIdAsync(bulkTrainerId);
                if (tr == null || !await _users.IsInRoleAsync(tr, Constants.TrainerRole)) return BadRequest();
                trainerEmail = tr.Email;
            }
            var me = await _users.GetUserAsync(User);
            foreach (var p in list)
            {
                var before = $"{TrainingRequirementService.TypeName(p.TrainingType)}, trainer {p.TrainerId ?? "-"}, due {p.DueDate:yyyy-MM-dd}, note {p.Note ?? "-"}";
                if (type.HasValue) p.TrainingType = type.Value;
                if (!string.IsNullOrEmpty(bulkTrainerId)) p.TrainerId = bulkTrainerId;
                if (bulkDueDate.HasValue) p.DueDate = bulkDueDate.Value.Date;
                if (!string.IsNullOrWhiteSpace(bulkNote)) p.Note = bulkNote.Trim();
                p.PreparedById = me!.Id;
                p.PreparedOn = DateTime.UtcNow;
                _svc.Audit(p.Id, "Proposal Prepared", "Proposed", "Proposed", me.UserName ?? "",
                    $"{before} → {TrainingRequirementService.TypeName(p.TrainingType)}, trainer {trainerEmail ?? p.TrainerId ?? "-"}, due {p.DueDate:yyyy-MM-dd}, note {p.Note ?? "-"} (prepared together with {list.Count - 1} other(s))");
            }
            await _db.SaveChangesAsync();
            TempData["Success"] = this.T("{0} proposal(s) prepared.", list.Count);
            return Back();
        }

        /// <summary>The open proposals among <paramref name="ids"/>. No four-eyes rule: deciding who is trained is not a
        /// GMP decision on the work itself, and the same Quality Manager or Authorised Person may raise, prepare and
        /// confirm a proposal (the training itself is still completed by the trainee and verified by the trainer).</summary>
        private Task<List<TrainingProposal>> OpenAsync(int[] ids) =>
            _db.TrainingProposal.Include(p => p.Document).Include(p => p.Trainee)
                .Where(p => ids.Contains(p.Id) && p.Status == TrainingProposalStatus.Proposed).ToListAsync();

        /// <summary>Nobody decides on their own training (always, whatever the four-eyes setting): another Quality
        /// Manager or Authorised Person confirms or declines it. Returns the refusal, or null.</summary>
        private IActionResult? SelfDecision(List<TrainingProposal> ok, AppUser signer)
        {
            var own = ok.Where(p => p.TraineeId == signer.Id).ToList();
            if (own.Count == 0) return null;
            TempData["WorkflowError"] = this.T("You cannot confirm or decline your own training: another Quality Manager or Authorised Person must decide on it. Untick: {0}",
                string.Join(", ", own.Select(p => $"{p.Document!.DocumentId}")));
            return Back();
        }

        // POST: TrainingProposals/Confirm — the selected proposals start (one training per document, type, trainer, due date)
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "QualityManager,AuthorisedPerson")]
        public async Task<IActionResult> Confirm(int[] ids, string InputEmail, string InputPassword)
        {
            var signer = await this.VerifyAsync(InputEmail, InputPassword);
            if (signer == null)
            {
                TempData["WorkflowError"] = this.T("Invalid email or password.");
                return Back();
            }
            var ok = await OpenAsync(ids ?? Array.Empty<int>());
            if (SelfDecision(ok, signer) is { } selfC) return selfC;
            var live = (await _svc.LiveDocumentsAsync()).Select(d => d.Id).ToHashSet();
            if (ok.FirstOrDefault(p => !live.Contains(p.AppDocumentId)) is { } dead)
            {
                TempData["WorkflowError"] = this.T("{0} is no longer the version in force; its proposals cannot be confirmed. Open the list again.",
                    $"{dead.Document!.DocumentId} v{dead.Document.Version:0.00}");
                return Back();
            }
            var missingTrainer = ok.Where(p => p.TrainingType == TrainingType.CompetencyAssessment && p.TrainerId == null).ToList();
            if (missingTrainer.Any())
            {
                TempData["WorkflowError"] = this.T("A Competency Assessment needs a trainer. Prepare these proposals first: {0}",
                    string.Join(", ", missingTrainer.Select(p => $"{p.Document!.DocumentId} — {TaskAssignmentService.DisplayName(p.Trainee!)}")));
                return Back();
            }
            var now = DateTime.UtcNow;
            int created = 0;
            foreach (var g in ok.GroupBy(p => (p.AppDocumentId, p.TrainingType, p.TrainerId, p.DueDate)))
            {
                var d = g.First().Document!;
                var trainer = g.Key.TrainerId == null ? null : await _users.FindByIdAsync(g.Key.TrainerId);
                var t = new Models.Training
                {
                    TrainingId = await _svc.NextTrainingIdAsync(),
                    Name = $"Training — {d.Title} v{d.Version:0.0}" + (g.All(p => p.Reason == TrainingProposalReason.Retrain) ? " (retraining)" : ""),
                    Description = string.Join("; ", g.Select(p => p.Note).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct()),
                    CreatedOn = now, PolicyId = d.Id, PolicyTitle = d.Title, TrainerId = g.Key.TrainerId, TrainerEmail = trainer?.Email,
                    TrainingType = g.Key.TrainingType, DueDate = g.Key.DueDate, SourceDocumentVersion = d.Version,
                    Status = Models.Training.TrainingStatus.Scheduled,
                    Trainees = g.Select(p => new UserTraining
                    {
                        TraineeId = p.TraineeId, Status = UserTrainingStatus.Scheduled,
                        AssignedViaRole = p.Reason == TrainingProposalReason.RoleRequirement ? p.RoleName : null
                    }).ToList()
                };
                _db.Training.Add(t);
                await _db.SaveChangesAsync();
                _db.MasterDataAuditLog.Add(new MasterDataAuditLog
                {
                    EntityType = "Training", ParentId = t.Id, Action = "Created from Proposals", ToStatus = "Scheduled",
                    PerformedBy = signer.UserName ?? "", PerformedOn = now,
                    Notes = $"Confirmed by {signer.Email}: " + string.Join("; ", g.Select(p =>
                        $"{TaskAssignmentService.DisplayName(p.Trainee!)} ({p.Trainee!.Email}) — " +
                        (p.Reason == TrainingProposalReason.Retrain ? $"retraining{(p.LinkedRecord != null ? $", {p.LinkedRecord}" : "")}" : $"role {p.RoleName}")))
                });
                foreach (var p in g)
                {
                    p.Status = TrainingProposalStatus.Confirmed;
                    p.DecidedById = signer.Id;
                    p.DecidedOn = now;
                    p.TrainingId = t.Id;
                    _svc.Audit(p.Id, "Proposal Confirmed", "Proposed", "Confirmed", signer.UserName ?? "", $"Training {t.TrainingId}.");
                }
                created++;
            }
            await _db.SaveChangesAsync();
            if (ok.Count > 0)
                TempData["Success"] = this.T("{0} proposal(s) confirmed; {1} training record(s) created.", ok.Count, created);
            return Back();
        }

        // POST: TrainingProposals/Decline
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "QualityManager,AuthorisedPerson")]
        public async Task<IActionResult> Decline(int[] ids, string? reason, string InputEmail, string InputPassword)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                TempData["WorkflowError"] = this.T("A reason is required to decline.");
                return Back();
            }
            var signer = await this.VerifyAsync(InputEmail, InputPassword);
            if (signer == null)
            {
                TempData["WorkflowError"] = this.T("Invalid email or password.");
                return Back();
            }
            var ok = await OpenAsync(ids ?? Array.Empty<int>());
            if (SelfDecision(ok, signer) is { } selfD) return selfD;
            var now = DateTime.UtcNow;
            foreach (var p in ok)
            {
                p.Status = TrainingProposalStatus.Declined;
                p.DecidedById = signer.Id;
                p.DecidedOn = now;
                p.DecisionNote = reason.Trim();
                _svc.Audit(p.Id, "Proposal Declined", "Proposed", "Declined", signer.UserName ?? "", $"Reason: {p.DecisionNote}");
            }
            await _db.SaveChangesAsync();
            if (ok.Count > 0)
                TempData["Success"] = this.T("{0} proposal(s) declined.", ok.Count);
            return Back();
        }

        // GET: TrainingProposals/Retrain?userId=3&documentId=7
        public async Task<IActionResult> Retrain(int userId, int documentId)
        {
            var d = await _db.AppDocument.FirstOrDefaultAsync(x => x.Id == documentId);
            var u = await _users.FindByIdAsync(userId.ToString());
            if (d == null || u == null) return NotFound();
            if (!TrainingRequirementService.IsLive(d) || !TaskAssignmentService.IsActive(u))
            {
                TempData["WorkflowError"] = this.T("Retraining can be asked for an active person on an Approved or Effective document.");
                return RedirectToAction("Index", "TrainingMatrix");
            }
            ViewBag.Document = d;
            ViewBag.Trainee = u;
            ViewBag.TraineeRoles = await _users.GetRolesAsync(u);
            ViewBag.Trainers = (await _users.GetUsersInRoleAsync(Constants.TrainerRole)).Where(TaskAssignmentService.IsActive)
                .OrderBy(x => x.UserName).ToList();
            return View();
        }

        // POST: TrainingProposals/Retrain
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Retrain(int userId, int documentId, TrainingType trainingType, string? reason,
            string? linkedRecord, string? trainerId, DateTime? dueDate)
        {
            var d = await _db.AppDocument.FirstOrDefaultAsync(x => x.Id == documentId);
            var u = await _users.FindByIdAsync(userId.ToString());
            if (d == null || u == null) return NotFound();
            if (!TrainingRequirementService.IsLive(d) || !TaskAssignmentService.IsActive(u) || !Enum.IsDefined(trainingType))
                return BadRequest();
            if (string.IsNullOrWhiteSpace(reason))
            {
                TempData["WorkflowError"] = this.T("A reason for the retraining is required.");
                return RedirectToAction(nameof(Retrain), new { userId, documentId });
            }
            if (dueDate.HasValue && dueDate.Value.Date < SiteTime.Today)
            {
                TempData["WorkflowError"] = this.T("The due date cannot be in the past.");
                return RedirectToAction(nameof(Retrain), new { userId, documentId });
            }
            if (!string.IsNullOrEmpty(trainerId))
            {
                var t = await _users.FindByIdAsync(trainerId);
                if (t == null || !await _users.IsInRoleAsync(t, Constants.TrainerRole)) return BadRequest();
            }
            if (await _db.TrainingProposal.AnyAsync(p => p.AppDocumentId == d.Id && p.TraineeId == u.Id && p.Status == TrainingProposalStatus.Proposed))
            {
                TempData["WorkflowError"] = this.T("This person already has an open proposal for this document.");
                return Back();
            }
            var me = await _users.GetUserAsync(User);
            var p = new TrainingProposal
            {
                AppDocumentId = d.Id, TraineeId = u.Id, Reason = TrainingProposalReason.Retrain, TrainingType = trainingType,
                TrainerId = string.IsNullOrEmpty(trainerId) ? null : trainerId, DueDate = dueDate?.Date,
                Note = reason.Trim(), LinkedRecord = string.IsNullOrWhiteSpace(linkedRecord) ? null : linkedRecord.Trim(),
                CreatedOn = DateTime.UtcNow, RaisedById = me!.Id
            };
            _db.TrainingProposal.Add(p);
            await _db.SaveChangesAsync();
            _svc.Audit(p.Id, "Retraining Asked", null, "Proposed", me.UserName ?? "",
                $"{TaskAssignmentService.DisplayName(u)} ({u.Email}), {d.DocumentId} v{d.Version:0.00}, {TrainingRequirementService.TypeName(trainingType)}. Reason: {p.Note}"
                + (p.LinkedRecord != null ? $". Linked record: {p.LinkedRecord}" : ""));
            await _db.SaveChangesAsync();
            TempData["Success"] = this.T("Retraining proposed. A Quality Manager or Authorised Person confirms it under Training → Trainings to confirm.");
            return RedirectToAction(nameof(Index), new { documentId });
        }
    }
}
