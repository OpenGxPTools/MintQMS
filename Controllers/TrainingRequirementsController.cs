using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenQMS.Authorization;
using OpenQMS.Data;
using OpenQMS.Localization;
using OpenQMS.Models;
using OpenQMS.Services.Trainings;

namespace OpenQMS.Controllers
{
    /// <summary>
    /// A document's training requirements (role → full training type). A draft's table is edited directly by its
    /// author, a Trainer, Quality Manager or Authorised Person; an Approved or Effective document's table changes only
    /// through a change that a Quality Manager or Authorised Person approves with an electronic signature (no four-eyes
    /// rule: the approver may be the person who prepared it; a Trainer prepares but never approves).
    /// </summary>
    [Authorize]
    public class TrainingRequirementsController : Controller
    {
        private const string Editors = "QualityManager,AuthorisedPerson,Trainer";
        private readonly ApplicationDbContext _db;
        private readonly UserManager<AppUser> _users;
        private readonly TrainingRequirementService _svc;

        public TrainingRequirementsController(ApplicationDbContext db, UserManager<AppUser> users, TrainingRequirementService svc)
        {
            _db = db;
            _users = users;
            _svc = svc;
        }

        private bool IsEditorRole() =>
            User.IsInRole(Constants.QualityManagerRole) || User.IsInRole(Constants.AuthorisedPersonRole) || User.IsInRole(Constants.TrainerRole);

        private bool IsApprover() =>
            User.IsInRole(Constants.QualityManagerRole) || User.IsInRole(Constants.AuthorisedPersonRole);

        private bool MayEdit(AppDocument d) => TrainingRequirementService.MayEdit(User, _users.GetUserName(User), d);

        private IActionResult BackToDocument(int id) => RedirectToAction("Details", "AppDocuments", new { id });

        // GET: TrainingRequirements/Edit/5 (document row id)
        public async Task<IActionResult> Edit(int id)
        {
            var d = await _db.AppDocument.FirstOrDefaultAsync(x => x.Id == id);
            if (d == null) return NotFound();
            if (!MayEdit(d)) return Forbid();
            if (TrainingRequirementService.IsLive(d) && await _svc.PendingChangeAsync(d.Id) != null)
            {
                TempData["WorkflowError"] = this.T("A change to the training requirements is already waiting for approval.");
                return BackToDocument(id);
            }
            ViewBag.Document = d;
            var roleRows = await _db.Roles.OrderBy(r => r.Name).ToListAsync();
            ViewBag.Roles = roleRows.Select(r => r.Name!).ToList();
            ViewBag.RoleDescriptions = roleRows.ToDictionary(r => r.Name!, r => r.Description ?? "");   // what each role does (ⓘ)
            ViewBag.Lines = (await _svc.LinesAsync(d)).ToDictionary(l => l.RoleName, l => l.TrainingType);
            return View();
        }

        // POST: TrainingRequirements/Edit/5 — req[role] = 0 (not required), 1 (R&A), 2 (Competency)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Dictionary<string, int>? req, string? reason)
        {
            var d = await _db.AppDocument.FirstOrDefaultAsync(x => x.Id == id);
            if (d == null) return NotFound();
            if (!MayEdit(d)) return Forbid();
            var lines = await _svc.NormaliseAsync((req ?? new()).Where(kv => kv.Value is 1 or 2)
                .Select(kv => new RequirementLine(kv.Key, (TrainingType)kv.Value)));
            var me = await _users.GetUserAsync(User);

            if (TrainingRequirementService.IsDraft(d))
            {
                if (await _svc.SaveDraftAsync(d, lines, me!.UserName ?? ""))
                {
                    await _db.SaveChangesAsync();
                    TempData["Success"] = this.T("Training requirements saved.");
                }
                return BackToDocument(id);
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                TempData["WorkflowError"] = this.T("A reason for the change is required.");
                return RedirectToAction(nameof(Edit), new { id });
            }
            if (await _svc.PendingChangeAsync(d.Id) != null)
            {
                TempData["WorkflowError"] = this.T("A change to the training requirements is already waiting for approval.");
                return BackToDocument(id);
            }
            var current = (await _svc.LinesAsync(d)).Select(l => new RequirementLine(l.RoleName, l.TrainingType));
            if (TrainingRequirementService.Describe(current) == TrainingRequirementService.Describe(lines))
            {
                TempData["WorkflowError"] = this.T("The training requirements are unchanged.");
                return RedirectToAction(nameof(Edit), new { id });
            }
            var c = new TrainingRequirementChange
            {
                AppDocumentId = d.Id, ProposedJson = TrainingRequirementService.Serialise(lines), Reason = reason.Trim(),
                PreparedById = me!.Id, PreparedOn = DateTime.UtcNow
            };
            _db.TrainingRequirementChange.Add(c);
            _db.DocumentAuditLog.Add(new DocumentAuditLog
            {
                AppDocumentId = d.Id, Action = "Training Requirements Change Prepared", FromStatus = d.Status.ToString(),
                ToStatus = d.Status.ToString(), PerformedBy = me.UserName ?? "", PerformedOn = DateTime.UtcNow,
                Notes = $"{TrainingRequirementService.Describe(current)} → {TrainingRequirementService.Describe(lines)}. Reason: {c.Reason}"
            });
            await _svc.QueueChangeEmailsAsync(me.UserName ?? "");
            await _db.SaveChangesAsync();
            TempData["Success"] = this.T("The change is waiting for approval by a Quality Manager or Authorised Person.");
            return BackToDocument(id);
        }

        // POST: TrainingRequirements/Decide/7 (change id) — approve or reject, signed
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "QualityManager,AuthorisedPerson")]
        public async Task<IActionResult> Decide(int id, bool approve, string? note, string InputEmail, string InputPassword)
        {
            var c = await _db.TrainingRequirementChange.FirstOrDefaultAsync(x => x.Id == id);
            if (c == null) return NotFound();
            var d = await _db.AppDocument.FirstAsync(x => x.Id == c.AppDocumentId);
            if (c.Status != TrainingRequirementChangeStatus.Pending || !TrainingRequirementService.IsLive(d) || d.IsLocked)
            {
                TempData["WorkflowError"] = this.T("This change is no longer waiting for approval.");
                return BackToDocument(d.Id);
            }
            var signer = await this.VerifyAsync(InputEmail, InputPassword);
            if (signer == null)
            {
                TempData["WorkflowError"] = this.T("Invalid email or password.");
                return BackToDocument(d.Id);
            }
            if (!approve && string.IsNullOrWhiteSpace(note))
            {
                TempData["WorkflowError"] = this.T("A reason is required to reject the change.");
                return BackToDocument(d.Id);
            }

            if (approve)
            {
                await _svc.ApproveChangeAsync(c, d, signer, note?.Trim());
                await _db.SaveChangesAsync();
                await _svc.SyncProposalsAsync(signer.UserName ?? "System");
                TempData["Success"] = this.T("Training requirements changed.");
            }
            else
            {
                c.Status = TrainingRequirementChangeStatus.Rejected;
                c.DecidedById = signer.Id;
                c.DecidedOn = DateTime.UtcNow;
                c.DecisionNote = note!.Trim();
                _db.DocumentAuditLog.Add(new DocumentAuditLog
                {
                    AppDocumentId = d.Id, Action = "Training Requirements Change Rejected", FromStatus = d.Status.ToString(),
                    ToStatus = d.Status.ToString(), PerformedBy = signer.UserName ?? "", PerformedOn = DateTime.UtcNow,
                    Notes = $"Reason: {c.DecisionNote}"
                });
                await _db.SaveChangesAsync();
                TempData["Success"] = this.T("The change was rejected.");
            }
            return BackToDocument(d.Id);
        }

        // POST: TrainingRequirements/Withdraw/7 — by whoever prepared it, or a Quality Manager / Authorised Person
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Editors)]
        public async Task<IActionResult> Withdraw(int id)
        {
            var c = await _db.TrainingRequirementChange.FirstOrDefaultAsync(x => x.Id == id);
            if (c == null) return NotFound();
            var me = await _users.GetUserAsync(User);
            if (c.PreparedById != me!.Id && !IsApprover()) return Forbid();
            if (c.Status == TrainingRequirementChangeStatus.Pending)
            {
                c.Status = TrainingRequirementChangeStatus.Withdrawn;
                c.DecidedById = me.Id;
                c.DecidedOn = DateTime.UtcNow;
                _db.DocumentAuditLog.Add(new DocumentAuditLog
                {
                    AppDocumentId = c.AppDocumentId, Action = "Training Requirements Change Withdrawn",
                    PerformedBy = me.UserName ?? "", PerformedOn = DateTime.UtcNow
                });
                await _db.SaveChangesAsync();
                TempData["Success"] = this.T("The change was withdrawn.");
            }
            return BackToDocument(c.AppDocumentId);
        }
    }
}
