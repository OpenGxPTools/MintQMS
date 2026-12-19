/*
This file is part of the OpenQMS.net project (https://github.com/C-realize/OpenQMS).
Copyright (C) 2022-2024  C-realize IT Services SRL (https://www.c-realize.com)

This program is offered under a commercial and under the AGPL license.
For commercial licensing, contact us at https://www.c-realize.com/contact.  For AGPL licensing, see below.

AGPL:
This program is free software: you can redistribute it and/or modify
it under the terms of the GNU Affero General Public License as published by
the Free Software Foundation, either version 3 of the License, or
(at your option) any later version.

This program is distributed in the hope that it will be useful,
but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
GNU Affero General Public License for more details.

You should have received a copy of the GNU Affero General Public License
along with this program.  If not, see http://www.gnu.org/licenses/.
*/

using System.Data;
using OpenQMS.Localization;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenQMS.Authorization;
using OpenQMS.Data;
using OpenQMS.Models;
using OpenQMS.Models.Navigation;
using OpenQMS.Models.ViewModels;
using OpenQMS.Services;

using static OpenQMS.Localization.RecordText;

namespace OpenQMS.Controllers
{
    [Authorize]
    public class TrainingsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<AppUser> _userManager;
        private readonly RoleManager<AppRole> _roleManager;
        private readonly IPasswordHasher<AppUser> _passwordHasher;
        private readonly DocumentWorkflowService _docWorkflow;
        private readonly IssuedDocumentsService _issuedDocs;

        public TrainingsController(
            ApplicationDbContext context,
            UserManager<AppUser> userManager,
            RoleManager<AppRole> roleManager,
            IPasswordHasher<AppUser> passwordHasher,
            DocumentWorkflowService docWorkflow,
            IssuedDocumentsService issuedDocs)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
            _passwordHasher = passwordHasher;
            _docWorkflow = docWorkflow;
            _issuedDocs = issuedDocs;
        }

        // GET: Trainings
        public async Task<IActionResult> Index()
        {
            var trainings = await _context.Training
                .Where(t => !t.IsDeleted)
                .Include(t => t.Trainees).ThenInclude(x => x.Trainee)
                .ToListAsync();

            var isAuthorized = User.IsInRole(Constants.AdministratorsRole) ||
                               User.IsInRole(Constants.QualityManagerRole) ||
                               User.IsInRole(Constants.RegulatoryManagerRole) ||
                               User.IsInRole(Constants.TrainerRole) ||
                               User.IsInRole(Constants.AuthorisedPersonRole) ||
                               User.IsInRole(Constants.AuditorRole);
            if (!isAuthorized)
            {
                var currentUser = await _userManager.GetUserAsync(User);
                var userTrainingIds = await _context.UserTraining
                    .Where(x => x.TraineeId == currentUser!.Id)
                    .Select(x => x.TrainingId)
                    .ToListAsync();
                trainings = trainings.Where(t => userTrainingIds.Contains(t.Id)).ToList();
            }

            ViewBag.ShowTrainees = isAuthorized;
            var policyIds = trainings.Where(t => t.PolicyId > 0).Select(t => t.PolicyId).Distinct().ToList();
            ViewBag.PolicyDocs = await _context.AppDocument
                .Where(d => policyIds.Contains(d.Id))
                .ToDictionaryAsync(d => d.Id, d => d);

            return View(trainings);
        }

        // GET: Trainings/Dashboard
        [Authorize(Roles = "Administrator,QualityManager,RegulatoryManager,Trainer,AuthorisedPerson,Auditor")]
        public async Task<IActionResult> Dashboard()
        {
            var trainings = await _context.Training
                .Where(t => !t.IsDeleted)
                .Include(t => t.Trainees)
                .ToListAsync();

            ViewBag.TotalTrainings  = trainings.Count;
            ViewBag.ScheduledCount  = trainings.Count(t => t.Status == Training.TrainingStatus.Scheduled);
            ViewBag.CompletedCount  = trainings.Count(t => t.Status == Training.TrainingStatus.Completed);
            ViewBag.OverdueCount    = trainings.Count(t => t.Status == Training.TrainingStatus.Scheduled && t.DueDate.HasValue && t.DueDate.Value.Date < SiteTime.Today);

            ViewBag.OverdueTrainings    = trainings.Where(t => t.Status == Training.TrainingStatus.Scheduled && t.DueDate.HasValue && t.DueDate.Value.Date < SiteTime.Today)
                                                   .OrderBy(t => t.DueDate).ToList();
            // Due soon: within the training due warning window (System Settings)
            var trainWarnDays = (await _context.SystemSettings.FindAsync(1))?.TrainingDueWarningDays ?? 30;
            ViewBag.TrainingDueWarningDays = trainWarnDays;
            ViewBag.UpcomingTrainings   = trainings.Where(t => t.Status == Training.TrainingStatus.Scheduled && t.DueDate.HasValue
                                                            && t.DueDate.Value.Date >= SiteTime.Today
                                                            && t.DueDate.Value.Date <= SiteTime.Today.AddDays(trainWarnDays))
                                                   .OrderBy(t => t.DueDate).ToList();
            ViewBag.RecentlyCompleted   = trainings.Where(t => t.Status == Training.TrainingStatus.Completed)
                                                   .OrderByDescending(t => t.CompletedOn).Take(10).ToList();

            return View();
        }

        // GET: Trainings/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var currentTraining = await _context.Training
                .Include(x => x.CompletedByUser)
                .Include(s => s.Trainees).ThenInclude(t => t.Trainee)
                .Include(s => s.Trainees).ThenInclude(t => t.Attachments)
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == id);

            if (currentTraining == null) return NotFound();

            var isAuthorized = User.IsInRole(Constants.AdministratorsRole) ||
                               User.IsInRole(Constants.QualityManagerRole) ||
                               User.IsInRole(Constants.RegulatoryManagerRole) ||
                               User.IsInRole(Constants.TrainerRole) ||
                               User.IsInRole(Constants.AuthorisedPersonRole) ||
                               User.IsInRole(Constants.AuditorRole);
            if (!isAuthorized)
            {
                bool userIsTrainee = currentTraining.Trainees
                    .Any(t => t.Trainee.UserName == _userManager.GetUserName(User));
                if (!userIsTrainee) return Forbid();
            }

            ViewBag.AuditLogs = await _context.MasterDataAuditLog
                .Where(l => l.EntityType == "Training" && l.ParentId == id)
                .OrderByDescending(l => l.PerformedOn)
                .ToListAsync();

            ViewBag.PolicyDocument = currentTraining.PolicyId > 0
                ? await _context.AppDocument.AsNoTracking()
                    .FirstOrDefaultAsync(d => d.Id == currentTraining.PolicyId)
                : null;

            ViewBag.RolesOf = await OpenQMS.Services.Workflow.PeopleRoles.OfAllAsync(_context);   // roles beside each trainee
            return View(currentTraining);
        }

        // GET: Trainings/Create
        [Authorize(Roles = "QualityManager,RegulatoryManager,Trainer,AuthorisedPerson"   /* not Administrator: a technical role (1.4.0) */)]
        public async Task<IActionResult> Create()
        {
            ViewData["Policies"] = await _context.AppDocument
                .Where(d => d.Status == AppDocument.DocumentStatus.Approved
                         || d.Status == AppDocument.DocumentStatus.Effective)
                .ToListAsync();
            var trainers = (await _userManager.GetUsersInRoleAsync(Constants.TrainerRole))
                .Union(await _userManager.GetUsersInRoleAsync(Constants.QualityManagerRole))
                .Union(await _userManager.GetUsersInRoleAsync(Constants.RegulatoryManagerRole))
                .DistinctBy(u => u.Id).ToList();
            ViewData["Trainer"] = trainers;
            ViewData["Roles"]   = _roleManager.Roles.ToList();
            return View();
        }

        // POST: Trainings/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "QualityManager,RegulatoryManager,Trainer,AuthorisedPerson"   /* not Administrator: a technical role (1.4.0) */)]
        public async Task<IActionResult> Create([Bind("Id,TrainingId,Name,Description,DueDate,PolicyId,PolicyTitle,TrainerId,TrainerEmail,TrainingType")] Training training, string roles)
        {
            try
            {
                if (ModelState.IsValid)
                {
                    // 4-digit numeric ID generation
                    var allIds = await _context.Training.Select(t => t.TrainingId).ToListAsync();
                    int maxNum = allIds
                        .Select(s => { var p = s?.Split('-'); return p?.Length == 2 && int.TryParse(p[1], out var n) ? n : 0; })
                        .DefaultIfEmpty(0).Max();
                    int nextNum = maxNum + 1;

                    var policy  = await _context.AppDocument.FirstOrDefaultAsync(m => m.Id == training.PolicyId);
                    if (policy == null) return NotFound();

                    var trainer = string.IsNullOrEmpty(training.TrainerId)
                        ? null
                        : await _userManager.FindByIdAsync(training.TrainerId);
                    if (trainer == null && training.TrainingType == TrainingType.CompetencyAssessment)
                    {
                        ModelState.AddModelError("TrainerId", this.T("A trainer is required for Competency Assessment."));
                        goto returnView;
                    }

                    training.TrainingId   = $"TRN-{nextNum.ToString().PadLeft(4, '0')}";
                    training.CreatedOn    = DateTime.UtcNow;
                    training.Status       = Training.TrainingStatus.Scheduled;
                    training.PolicyTitle  = policy.Title;
                    training.TrainerEmail = trainer?.Email ?? string.Empty;
                    training.Trainees     = new List<UserTraining>();

                    // active people in the role only; each row remembers the role it came through (so taking the role
                    // away later ends it)
                    var usersInRole = (await _userManager.GetUsersInRoleAsync(roles)).Where(OpenQMS.Services.Workflow.TaskAssignmentService.IsActive);
                    foreach (var user in usersInRole)
                    {
                        training.Trainees.Add(new UserTraining
                        {
                            TraineeId  = user.Id,
                            TrainingId = training.Id,
                            AssignedViaRole = roles,
                        });
                    }

                    _context.Add(training);
                    await _context.SaveChangesAsync();
                    AddAuditLog(training.Id, "Created", null, "Scheduled",
                        $"ID: {training.TrainingId}; Name: {training.Name}; Policy: {training.PolicyTitle}; Trainer: {training.TrainerEmail}");
                    await _context.SaveChangesAsync();
                    TempData["Success"] = this.T("Training {0} created successfully.", training.TrainingId);
                    return RedirectToAction(nameof(Details), new { id = training.Id });
                }
            }
            catch (DataException)
            {
                ModelState.AddModelError("", this.T("Unable to save changes. Try again, and if the problem persists see your system administrator."));
            }

            returnView:
            ViewData["Policies"] = await _context.AppDocument.Where(d => d.Status == AppDocument.DocumentStatus.Approved).ToListAsync();
            var trainers = (await _userManager.GetUsersInRoleAsync(Constants.TrainerRole))
                .Union(await _userManager.GetUsersInRoleAsync(Constants.QualityManagerRole))
                .Union(await _userManager.GetUsersInRoleAsync(Constants.RegulatoryManagerRole))
                .DistinctBy(u => u.Id).ToList();
            ViewData["Trainer"]  = trainers;
            ViewData["Roles"]    = _roleManager.Roles.ToList();
            return View(training);
        }

        // GET: Trainings/Edit/5
        [Authorize(Roles = "QualityManager,RegulatoryManager,Trainer,AuthorisedPerson"   /* not Administrator: a technical role (1.4.0) */)]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var training = await _context.Training
                .Include(t => t.Trainees).ThenInclude(t => t.Trainee)
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == id);

            if (training == null) return NotFound();
            if (training.Status is Training.TrainingStatus.Completed or Training.TrainingStatus.Cancelled) return Forbid();

            ViewData["Document"] = await _context.AppDocument.FirstOrDefaultAsync(d => d.Id == training.PolicyId);
            var trainersEdit = (await _userManager.GetUsersInRoleAsync(Constants.TrainerRole))
                .Union(await _userManager.GetUsersInRoleAsync(Constants.QualityManagerRole))
                .Union(await _userManager.GetUsersInRoleAsync(Constants.RegulatoryManagerRole))
                .DistinctBy(u => u.Id).ToList();
            ViewData["Trainer"]  = trainersEdit;
            await PopulateAssignedTrainees(training);
            return View(training);
        }

        /// <summary>The people who can be trainees: active accounts, plus anyone already on the training. Each with their
        /// name, roles and the state of their latest row; someone who completed it cannot be removed.</summary>
        private async Task PopulateAssignedTrainees(Training training)
        {
            var latest = training.Trainees.GroupBy(t => t.TraineeId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).First());
            var roles = await (from ur in _context.UserRoles join r in _context.Roles on ur.RoleId equals r.Id select new { ur.UserId, r.Name })
                .ToListAsync();
            var rolesOf = roles.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.Select(x => x.Name!).OrderBy(n => n).ToList());
            var viewModel = new List<AssignedTrainees>();
            foreach (var user in (await _userManager.Users.ToListAsync()).OrderBy(u => u.LastName).ThenBy(u => u.FirstName))
            {
                latest.TryGetValue(user.Id, out var row);
                var assigned = row != null && row.Status != UserTrainingStatus.Cancelled;
                var active = OpenQMS.Services.Workflow.TaskAssignmentService.IsActive(user);
                if (!active && !assigned) continue;
                viewModel.Add(new AssignedTrainees
                {
                    UserID    = user.Id,
                    Email     = user.Email ?? "",
                    Name      = OpenQMS.Services.Workflow.TaskAssignmentService.DisplayName(user),
                    Roles     = rolesOf.TryGetValue(user.Id, out var rl) ? rl : new(),
                    Assigned  = assigned,
                    Status    = row?.Status.ToString(),
                    Completed = row?.Status == UserTrainingStatus.Completed,
                    Inactive  = !active,
                });
            }
            ViewData["Trainees"] = viewModel;
        }

        // POST: Trainings/Edit/5
        // Name, description, due date and trainer can be changed; the document cannot (cancel the training and create a
        // new one instead). Trainees can be added; removing one cancels their row with a reason (never deletes it), and a
        // trainee who completed the training cannot be removed. Every addition and removal is in the audit trail.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "QualityManager,RegulatoryManager,Trainer,AuthorisedPerson"   /* not Administrator: a technical role (1.4.0) */)]
        public async Task<IActionResult> Edit(int? id, string[] selectedTrainees, string? removalReason)
        {
            if (id == 0) return NotFound();

            var trainingToUpdate = await _context.Training
                .Include(t => t.Trainees).ThenInclude(t => t.Trainee)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (trainingToUpdate == null) return NotFound();
            if (trainingToUpdate.Status is Training.TrainingStatus.Completed or Training.TrainingStatus.Cancelled) return Forbid();

            var snap = await _context.Training.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id);
            var selected = new HashSet<int>((selectedTrainees ?? Array.Empty<string>()).Select(x => int.TryParse(x, out var n) ? n : 0).Where(n => n > 0));
            var latest = trainingToUpdate.Trainees.GroupBy(t => t.TraineeId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).First());
            var removed = latest.Values.Where(r => r.Status != UserTrainingStatus.Cancelled && !selected.Contains(r.TraineeId)).ToList();
            var added = selected.Where(uid => !latest.TryGetValue(uid, out var r) || r.Status == UserTrainingStatus.Cancelled).ToList();

            if (removed.FirstOrDefault(r => r.Status == UserTrainingStatus.Completed) is { } done)
                ModelState.AddModelError("", this.T("{0} has completed this training and cannot be removed from it.",
                    OpenQMS.Services.Workflow.TaskAssignmentService.DisplayName(done.Trainee)));
            if (removed.Count > 0 && string.IsNullOrWhiteSpace(removalReason))
                ModelState.AddModelError("", this.T("A reason is required to remove a trainee."));
            var addUsers = await _userManager.Users.Where(u => added.Contains(u.Id)).ToListAsync();
            if (addUsers.Count != added.Count || addUsers.Any(u => !OpenQMS.Services.Workflow.TaskAssignmentService.IsActive(u)))
                ModelState.AddModelError("", this.T("Only active people can be added as trainees."));

            if (ModelState.ErrorCount == 0 && await TryUpdateModelAsync<Training>(trainingToUpdate, "",
                t => t.Name, t => t.Description, t => t.DueDate, t => t.TrainerId))
            {
                try
                {
                    var trainer = string.IsNullOrEmpty(trainingToUpdate.TrainerId) ? null : await _userManager.FindByIdAsync(trainingToUpdate.TrainerId);
                    trainingToUpdate.TrainerEmail = trainer?.Email;

                    var diff = new List<string>();
                    if (snap != null)
                    {
                        AuditDiffHelper.Track(diff,     "Name",        snap.Name,         trainingToUpdate.Name);
                        AuditDiffHelper.Track(diff,     "Description", snap.Description,  trainingToUpdate.Description);
                        AuditDiffHelper.TrackDate(diff, "Due Date",    snap.DueDate,      trainingToUpdate.DueDate);
                        AuditDiffHelper.Track(diff,     "Trainer",     snap.TrainerEmail, trainingToUpdate.TrainerEmail);
                    }
                    if (diff.Count > 0) AddAuditLog(trainingToUpdate.Id, "Edited", null, null, AuditDiffHelper.Build(diff));

                    foreach (var r in removed)
                    {
                        var from = r.Status.ToString();
                        r.Status = UserTrainingStatus.Cancelled;
                        AddAuditLog(trainingToUpdate.Id, "Trainee Removed", from, "Cancelled",
                            $"{OpenQMS.Services.Workflow.TaskAssignmentService.DisplayName(r.Trainee)} ({r.Trainee.Email}): {removalReason!.Trim()}");
                    }
                    foreach (var u in addUsers)
                    {
                        trainingToUpdate.Trainees.Add(new UserTraining { TrainingId = trainingToUpdate.Id, TraineeId = u.Id, Status = UserTrainingStatus.Scheduled });
                        AddAuditLog(trainingToUpdate.Id, "Trainee Added", null, "Scheduled",
                            $"{OpenQMS.Services.Workflow.TaskAssignmentService.DisplayName(u)} ({u.Email})");
                    }
                    await _context.SaveChangesAsync();

                    // Saving always re-checks the status: a removal may leave only completed trainees, an addition
                    // reopens it, and a training re-opened by the Administrator completes again here once every trainee
                    // has completed (there is no separate "Mark as Completed" step: a training completes by itself).
                    var before = trainingToUpdate.Status;
                    await RecalculateTrainingStatus(trainingToUpdate);
                    await _context.SaveChangesAsync();
                    await _docWorkflow.CheckAndAutoEffective(trainingToUpdate.Id, User.Identity?.Name);
                    await _context.SaveChangesAsync();
                    if (before != trainingToUpdate.Status)
                    {
                        await _issuedDocs.SyncTrainingAsync(trainingToUpdate.Id, User.Identity?.Name, HttpContext);
                        await _context.SaveChangesAsync();
                    }
                    TempData["Success"] = this.T("Training updated successfully.");
                    return RedirectToAction(nameof(Details), new { id });
                }
                catch (DbUpdateException)
                {
                    ModelState.AddModelError("", this.T("Unable to save changes. Try again, and if the problem persists, see your system administrator."));
                }
            }

            await PopulateAssignedTrainees(trainingToUpdate);
            ViewData["Document"] = await _context.AppDocument.FirstOrDefaultAsync(d => d.Id == trainingToUpdate.PolicyId);
            var trainersEditPost = (await _userManager.GetUsersInRoleAsync(Constants.TrainerRole))
                .Union(await _userManager.GetUsersInRoleAsync(Constants.QualityManagerRole))
                .Union(await _userManager.GetUsersInRoleAsync(Constants.RegulatoryManagerRole))
                .DistinctBy(u => u.Id).ToList();
            ViewData["Trainer"]  = trainersEditPost;
            ViewData["RemovalReason"] = removalReason;
            return View(trainingToUpdate);
        }

        // GET: Trainings/Delete/5
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var training = await _context.Training
                .Include(s => s.Trainees).ThenInclude(t => t.Trainee)
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == id);
            if (training == null) return NotFound();
            if (training.Status == Training.TrainingStatus.Completed) return Forbid();

            return View(training);
        }

        // POST: Trainings/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var training = await _context.Training.FindAsync(id);
            if (training == null) return NotFound();

            if (training.Status == Training.TrainingStatus.Completed) return Forbid();

            AddAuditLog(training.Id, "Deleted", training.Status.ToString(), null, training.Name);
            training.IsDeleted = true;
            training.DeletedBy = _userManager.GetUserName(User);
            training.DeletedOn = DateTime.UtcNow;
            _context.Training.Update(training);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // GET: Trainings/ExportRegister
        [RecordLanguage]
        [Authorize(Roles = "Administrator,QualityManager,RegulatoryManager,Trainer,AuthorisedPerson")]
        public async Task<IActionResult> ExportRegister()
        {
            var trainings = await _context.Training
                .Where(t => !t.IsDeleted)
                .Include(t => t.CompletedByUser)
                .Include(t => t.Trainees)
                .OrderBy(t => t.TrainingId)
                .ToListAsync();

            using var wb = new XLWorkbook();
            var ws = wb.AddWorksheet(Sheet(R("Training Register")));

            var headers = new[] { R("Training ID"), R("Name"), R("Description"), R("Date Created"), R("Policy"), R("Trainer"), R("Trainees"), R("Status"), R("Completed By"), R("Completed On") };
            for (int i = 0; i < headers.Length; i++)
                ws.Cell(1, i + 1).SetValue(headers[i]);

            var headerRow = ws.Row(1);
            headerRow.Style.Font.Bold = true;
            headerRow.Style.Fill.BackgroundColor = ExcelExportHelper.HeaderFill;
            headerRow.Style.Font.FontColor = XLColor.White;

            int row = 2;
            foreach (var t in trainings)
            {
                ws.Cell(row, 1).SetValue(t.TrainingId);
                ws.Cell(row, 2).SetValue(t.Name);
                ws.Cell(row, 3).SetValue(t.Description);
                ws.Cell(row, 4).SetValue(t.CreatedOn.ToSite().ToString("dd/MM/yyyy HH:mm"));
                ws.Cell(row, 5).SetValue(t.PolicyTitle);
                ws.Cell(row, 6).SetValue(t.TrainerEmail);
                ws.Cell(row, 7).SetValue(t.Trainees?.Count ?? 0);
                ws.Cell(row, 8).SetValue(RE(t.Status));
                ws.Cell(row, 9).SetValue(t.CompletedByUser?.UserName ?? "-");
                ws.Cell(row, 10).SetValue(t.CompletedOn.HasValue ? t.CompletedOn.Value.ToSite().ToString("dd/MM/yyyy HH:mm") : "-");

                if (row % 2 == 0)
                    ws.Row(row).Style.Fill.BackgroundColor = XLColor.FromHtml("#F2F2F2");
                row++;
            }

            ws.Columns().AdjustToContents();
            ws.SheetView.FreezeRows(1);

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;
            return File(stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"TrainingRegister_{SiteTime.Today:yyyyMMdd}.xlsx");
        }

        // GET: Training certificate (trainees) — browser print-to-PDF
        public async Task<IActionResult> ExportTrainingCertificate(int id)
        {
            var training = await _context.Training
                .Include(x => x.CompletedByUser)
                .Include(s => s.Trainees).ThenInclude(t => t.Trainee)
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == id);
            if (training == null) return NotFound();

            var trainee = await _userManager.GetUserAsync(User);
            bool userIsTrainee = training.Trainees.Any(u => u.Trainee.UserName == trainee!.UserName);
            if (!userIsTrainee) return Forbid();

            var ut = training.Trainees
                .Where(t => t.Trainee.UserName == trainee!.UserName)
                .OrderByDescending(t => t.Id)
                .FirstOrDefault();

            // The certificate is the copy fixed when this trainee's training was completed (site language,
            // checksum). Until then there is no certificate.
            IssuedCopyResult copy = ut != null
                ? await _issuedDocs.TrainingCertificateAsync(ut, HttpContext)
                : new IssuedCopyResult(null, true);
            if (copy.Copy != null && !copy.IntegrityOk)
            {
                AddAuditLog(training.Id, "Certificate Integrity Check Failed", null, null,
                    $"Stored copy of the training certificate of {trainee!.UserName} does not match its checksum — not shown.");
                await _context.SaveChangesAsync();
            }

            ViewBag.Training = training;
            return View("TrainingCertificate", copy);
        }

        // GET: Attendance list (managers)
        [Authorize(Roles = "Administrator,QualityManager,RegulatoryManager,Trainer,AuthorisedPerson")]
        public async Task<IActionResult> ExportTrainingAttendance(int id)
        {
            var training = await _context.Training
                .Include(x => x.CompletedByUser)
                .Include(s => s.Trainees).ThenInclude(t => t.Trainee)
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == id);
            if (training == null) return NotFound();

            // A completed training shows the list fixed at completion; an open one shows it live (not final).
            var copy = await _issuedDocs.AttendanceListAsync(training, HttpContext);
            if (copy.Copy != null && !copy.IntegrityOk)
            {
                AddAuditLog(training.Id, "Attendance List Integrity Check Failed", null, null,
                    "Stored copy of the attendance list does not match its checksum — not shown.");
                await _context.SaveChangesAsync();
            }
            ViewBag.LiveHtml = copy.Copy == null ? await _issuedDocs.RenderLiveAttendanceAsync(training, HttpContext) : null;
            ViewBag.Training = training;
            return View("AttendanceList", copy);
        }

        private bool TrainingExists(int id) => _context.Training.Any(e => e.Id == id);

        // POST: Trainings/Cancel
        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "QualityManager,RegulatoryManager,Trainer,AuthorisedPerson"   /* not Administrator: a technical role (1.4.0) */)]
        public async Task<IActionResult> Cancel(int id, string email, string pwd, string reason)
        {
            var training = await _context.Training.FindAsync(id);
            if (training == null) return NotFound();

            if (training.Status != Training.TrainingStatus.Scheduled)
            {
                TempData["WorkflowError"] = this.T("Only Scheduled trainings can be cancelled.");
                return RedirectToAction(nameof(Details), new { id });
            }

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null || !string.Equals(currentUser.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                TempData["WorkflowError"] = this.T("Electronic signature must use your own credentials.");
                return RedirectToAction(nameof(Details), new { id });
            }
            if (string.IsNullOrEmpty(pwd) ||
                _passwordHasher.VerifyHashedPassword(currentUser, currentUser.PasswordHash ?? string.Empty, pwd) != PasswordVerificationResult.Success)
            {
                TempData["WorkflowError"] = this.T("Invalid email or password.");
                return RedirectToAction(nameof(Details), new { id });
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                TempData["WorkflowError"] = this.T("A reason is required to cancel a training.");
                return RedirectToAction(nameof(Details), new { id });
            }

            training.Status = Training.TrainingStatus.Cancelled;
            AddAuditLog(training.Id, "Cancelled", Training.TrainingStatus.Scheduled.ToString(), Training.TrainingStatus.Cancelled.ToString(), reason);
            await _issuedDocs.SyncTrainingAsync(training.Id, currentUser?.UserName, HttpContext, "Training cancelled: " + reason);
            await _context.SaveChangesAsync();

            TempData["Success"] = this.T("Training {0} has been cancelled.", training.TrainingId);
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator")]
        public async Task<IActionResult> AdminReopen(int id, string reason, string email, string pwd)
        {
            var training = await _context.Training.FindAsync(id);
            if (training == null) return NotFound();

            if (training.Status != Training.TrainingStatus.Completed)
            {
                TempData["WorkflowError"] = this.T("This record is not in a state that can be administratively reopened.");
                return RedirectToAction(nameof(Details), new { id });
            }

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null || !string.Equals(currentUser.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                TempData["WorkflowError"] = this.T("Electronic signature must use your own credentials.");
                return RedirectToAction(nameof(Details), new { id });
            }
            if (string.IsNullOrEmpty(pwd) ||
                _passwordHasher.VerifyHashedPassword(currentUser, currentUser.PasswordHash ?? string.Empty, pwd) != PasswordVerificationResult.Success)
            {
                TempData["WorkflowError"] = this.T("Invalid email or password.");
                return RedirectToAction(nameof(Details), new { id });
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                TempData["WorkflowError"] = this.T("A justification reason is required.");
                return RedirectToAction(nameof(Details), new { id });
            }

            training.Status          = Training.TrainingStatus.Scheduled;
            training.CompletedBy     = null;
            training.CompletedOn     = null;
            training.CompletionNotes = null;
            training.RetainUntil     = null;

            AddAuditLog(training.Id, "Administrative Reopen", Training.TrainingStatus.Completed.ToString(), Training.TrainingStatus.Scheduled.ToString(), reason);
            await _issuedDocs.SyncTrainingAsync(training.Id, currentUser.UserName, HttpContext, "Administrative reopen: " + reason);
            await _context.SaveChangesAsync();

            TempData["Success"] = this.T("Training record has been administratively reopened to Scheduled stage.");
            return RedirectToAction(nameof(Details), new { id });
        }

        // GET: Trainings/MyTraining
        public async Task<IActionResult> MyTraining()
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Forbid();

            var rows = await _context.UserTraining
                .Where(ut => ut.TraineeId == currentUser.Id)
                .Include(ut => ut.Training)
                    .ThenInclude(t => t.Trainees)
                .OrderByDescending(ut => ut.Id)
                .ToListAsync();

            // Latest row per training (account for re-attempts)
            var latestRows = rows
                .GroupBy(ut => ut.TrainingId)
                .Select(g => g.OrderByDescending(ut => ut.Id).First())
                .ToList();

            // Load linked documents for training records that have a PolicyId
            var docIds = latestRows
                .Where(r => r.Training?.PolicyId > 0)
                .Select(r => r.Training!.PolicyId)
                .Distinct()
                .ToList();
            var docs = await _context.AppDocument
                .Where(d => docIds.Contains(d.Id))
                .ToDictionaryAsync(d => d.Id, d => d);

            // For docs that are no longer Effective/Approved, resolve the latest Effective version
            // of the same logical DocumentId so the view can link to it instead.
            var nonEffectiveDocs = docs.Values
                .Where(d => d.Status != AppDocument.DocumentStatus.Effective &&
                            d.Status != AppDocument.DocumentStatus.Approved)
                .ToList();
            var latestEffectiveDocs = new Dictionary<int, AppDocument>();
            if (nonEffectiveDocs.Count > 0)
            {
                var logicalIds = nonEffectiveDocs.Select(d => d.DocumentId).Distinct().ToList();
                var effectiveCandidates = await _context.AppDocument
                    .Where(d => logicalIds.Contains(d.DocumentId) &&
                                (d.Status == AppDocument.DocumentStatus.Effective ||
                                 d.Status == AppDocument.DocumentStatus.Approved))
                    .ToListAsync();
                foreach (var obsoleteDoc in nonEffectiveDocs)
                {
                    var latest = effectiveCandidates
                        .Where(d => d.DocumentId == obsoleteDoc.DocumentId)
                        .OrderByDescending(d => d.Version)
                        .FirstOrDefault();
                    if (latest != null)
                        latestEffectiveDocs[obsoleteDoc.Id] = latest;
                }
            }

            ViewBag.LinkedDocs = docs;
            ViewBag.LatestEffectiveDocs = latestEffectiveDocs;

            var outstanding = latestRows.Where(r =>
                r.Status != UserTrainingStatus.Completed &&
                r.Status != UserTrainingStatus.Failed &&
                r.Status != UserTrainingStatus.Cancelled &&
                r.Training?.Status != Training.TrainingStatus.Cancelled).ToList();
            var completed   = latestRows.Where(r => r.Status == UserTrainingStatus.Completed).ToList();

            ViewBag.Outstanding = outstanding;
            ViewBag.Completed   = completed;

            return View(latestRows);
        }

        // POST: Trainings/AcknowledgeReading
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AcknowledgeReading(int userTrainingId, string InputEmail, string InputPassword)
        {
            var row = await _context.UserTraining
                .Include(ut => ut.Training)
                .FirstOrDefaultAsync(ut => ut.Id == userTrainingId);

            if (row == null) return NotFound();

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null || currentUser.Id != row.TraineeId)
            {
                TempData["WorkflowError"] = this.T("You can only acknowledge your own training record.");
                return RedirectToAction(nameof(MyTraining));
            }

            if (row.Status != UserTrainingStatus.Scheduled)
            {
                TempData["WorkflowError"] = this.T("This training record has already been acknowledged.");
                return RedirectToAction(nameof(MyTraining));
            }

            if (row.Training?.Status == Training.TrainingStatus.Cancelled)
            {
                TempData["WorkflowError"] = this.T("This training has been cancelled.");
                return RedirectToAction(nameof(MyTraining));
            }

            if (!string.Equals(currentUser.Email, InputEmail, StringComparison.OrdinalIgnoreCase) ||
                _passwordHasher.VerifyHashedPassword(currentUser, currentUser.PasswordHash ?? string.Empty, InputPassword) != PasswordVerificationResult.Success)
            {
                TempData["WorkflowError"] = this.T("Invalid email or password.");
                return RedirectToAction(nameof(MyTraining));
            }

            var training = row.Training!;
            row.ReadAcknowledgedOn        = DateTime.UtcNow;
            row.ReadAcknowledgedSignature = currentUser.Email;

            if (training.TrainingType == TrainingType.ReadAndAcknowledge)
                row.Status = UserTrainingStatus.Completed;
            else
                row.Status = UserTrainingStatus.PendingTrainerConfirmation;

            _context.UserTraining.Update(row);
            await RecalculateTrainingStatus(training);

            var ackAction = training.TrainingType == TrainingType.ReadAndAcknowledge
                ? "Reading Acknowledged"
                : "Submitted for Competency Assessment";
            AddAuditLog(training.Id, ackAction, "Scheduled",
                row.Status.ToString(),
                $"Trainee: {currentUser.UserName}");

            await _issuedDocs.SyncTrainingAsync(training.Id, currentUser.UserName, HttpContext);
            await _context.SaveChangesAsync();

            // Check if document auto-transitions to Effective
            await _docWorkflow.CheckAndAutoEffective(training.Id, _userManager.GetUserName(User));
            await _context.SaveChangesAsync();

            if (training.TrainingType == TrainingType.ReadAndAcknowledge)
            {
                TempData["Success"] = this.T("Training acknowledged and marked as complete.");
            }
            else
            {
                TempData["Success"] = this.T("Document reading acknowledged.");
                TempData["WorkflowInfo"] = "This training requires a competency assessment. Your reading acknowledgement has been recorded, but this training will only be fully complete once your trainer has confirmed your competency. Please complete the assessment as instructed by your trainer.";
            }
            return RedirectToAction(nameof(MyTraining));
        }

        // POST: Trainings/VerifyCompetency
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "QualityManager,Trainer")]
        public async Task<IActionResult> VerifyCompetency(int userTrainingId, bool passed, string? Notes, string InputEmail, string InputPassword)
        {
            var row = await _context.UserTraining
                .Include(ut => ut.Training)
                .FirstOrDefaultAsync(ut => ut.Id == userTrainingId);

            if (row == null) return NotFound();

            if (row.Status != UserTrainingStatus.PendingTrainerConfirmation)
            {
                TempData["WorkflowError"] = this.T("This trainee is not pending trainer confirmation.");
                return RedirectToAction(nameof(Details), new { id = row.TrainingId });
            }

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null ||
                !string.Equals(currentUser.Email, InputEmail, StringComparison.OrdinalIgnoreCase) ||
                _passwordHasher.VerifyHashedPassword(currentUser, currentUser.PasswordHash ?? string.Empty, InputPassword) != PasswordVerificationResult.Success)
            {
                TempData["WorkflowError"] = this.T("Invalid email or password.");
                return RedirectToAction(nameof(Details), new { id = row.TrainingId });
            }

            // Nobody verifies their own competency (always, whatever the four-eyes setting)
            if (row.TraineeId == currentUser.Id)
            {
                TempData["WorkflowError"] = this.T("You cannot verify your own competency: another Trainer or Quality Manager must do it.");
                return RedirectToAction(nameof(Details), new { id = row.TrainingId });
            }

            var training = row.Training!;

            if (passed)
            {
                row.Status                       = UserTrainingStatus.Completed;
                row.CompetencyVerifiedOn         = DateTime.UtcNow;
                row.CompetencyVerifiedBy         = _userManager.GetUserName(User);
                row.CompetencyVerifiedSignature  = currentUser.Email;
                row.CompetencyNotes              = Notes;
                _context.UserTraining.Update(row);
            }
            else
            {
                // Mark current row as Failed (preserving the record) and create a new Scheduled row
                row.Status                       = UserTrainingStatus.Failed;
                row.CompetencyVerifiedOn         = DateTime.UtcNow;
                row.CompetencyVerifiedBy         = _userManager.GetUserName(User);
                row.CompetencyVerifiedSignature  = currentUser.Email;
                row.CompetencyNotes              = Notes;
                _context.UserTraining.Update(row);

                var newAttempt = new UserTraining
                {
                    TraineeId  = row.TraineeId,
                    TrainingId = row.TrainingId,
                    Status     = UserTrainingStatus.Scheduled,
                    AssignedViaRole = row.AssignedViaRole   // the new attempt belongs to the same role as the failed one
                };
                _context.UserTraining.Add(newAttempt);
            }

            await RecalculateTrainingStatus(training, completedById: currentUser.Id);

            var traineeUser = await _userManager.FindByIdAsync(row.TraineeId.ToString());
            AddAuditLog(training.Id,
                passed ? "Competency Verified — Passed" : "Competency Verified — Failed",
                "PendingTrainerConfirmation",
                passed ? "Completed" : "Scheduled",
                $"Trainee: {traineeUser?.UserName ?? row.TraineeId.ToString()}; Verifier: {_userManager.GetUserName(User)}" +
                (string.IsNullOrEmpty(Notes) ? "" : $"; Notes: {Notes}"));

            await _issuedDocs.SyncTrainingAsync(training.Id, currentUser.UserName, HttpContext);
            await _context.SaveChangesAsync();

            if (passed)
            {
                await _docWorkflow.CheckAndAutoEffective(training.Id, _userManager.GetUserName(User));
                await _context.SaveChangesAsync();
            }

            TempData["Success"] = passed
                ? this.T("Competency verified. Trainee marked as completed.")
                : this.T("Competency failed. A new training attempt has been created for the trainee.");
            return RedirectToAction(nameof(Details), new { id = row.TrainingId });
        }

        // POST: Trainings/UploadAttachment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadAttachment(int userTrainingId, IFormFile file)
        {
            if (User.IsInRole(Constants.ReadOnlyRole)) return Forbid();
            var row = await _context.UserTraining
                .Include(ut => ut.Training)
                .FirstOrDefaultAsync(ut => ut.Id == userTrainingId);
            if (row == null) return NotFound();

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Forbid();

            // Uploading evidence is GMP work: not the Administrator (a technical role)
            bool isManagerOrTrainer = User.IsInRole(Constants.QualityManagerRole)
                                   || User.IsInRole(Constants.TrainerRole)
                                   || User.IsInRole(Constants.AuthorisedPersonRole);
            bool isOwnRecord = currentUser.Id == row.TraineeId;

            if (!isManagerOrTrainer && !isOwnRecord)
                return Forbid();

            var trainingStatus = row.Training.Status;
            if (trainingStatus == Training.TrainingStatus.Completed || trainingStatus == Training.TrainingStatus.Cancelled)
            {
                TempData["WorkflowError"] = this.T("Attachments cannot be added to a completed or cancelled training.");
                TempData["ActiveTab"] = "trainees";
                return RedirectToAction(nameof(Details), new { id = row.TrainingId });
            }

            if (file == null || file.Length == 0)
            {
                TempData["WorkflowError"] = this.T("Please select a file to upload.");
                TempData["ActiveTab"] = "trainees";
                return RedirectToAction(nameof(Details), new { id = row.TrainingId });
            }

            if (!UploadRules.IsAllowed(file.FileName))
            {
                TempData["WorkflowError"] = this.T("File type not allowed. Accepted: {0}.", UploadRules.AcceptedLabel);
                TempData["ActiveTab"] = "trainees";
                return RedirectToAction(nameof(Details), new { id = row.TrainingId });
            }

            // Training attachments are stored in the database, hence the lower limit
            if (file.Length > 10L * 1024 * 1024)
            {
                TempData["WorkflowError"] = this.T("File exceeds the 10 MB limit.");
                TempData["ActiveTab"] = "trainees";
                return RedirectToAction(nameof(Details), new { id = row.TrainingId });
            }

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            var content = ms.ToArray();
            _context.TrainingAttachment.Add(new TrainingAttachment
            {
                UserTrainingId = userTrainingId,
                FileName       = Path.GetFileName(file.FileName),
                Content        = content,
                FileHash       = OpenQMS.Services.FileHashHelper.ComputeSha256(content),
                ContentType    = file.ContentType,
                UploadedBy     = _userManager.GetUserName(User) ?? "Unknown",
                UploadedOn     = DateTime.UtcNow
            });
            AddAuditLog(row.TrainingId, "Attachment uploaded", null, null,
                $"{Path.GetFileName(file.FileName)} (trainee record: {userTrainingId}; uploaded by: {_userManager.GetUserName(User) ?? "Unknown"})");
            await _context.SaveChangesAsync();

            TempData["Success"] = this.T("Attachment uploaded.");
            TempData["ActiveTab"] = "trainees";
            return RedirectToAction(nameof(Details), new { id = row.TrainingId });
        }

        // GET: Trainings/DownloadAttachment/5
        [RecordLanguage]
        public async Task<IActionResult> DownloadAttachment(int id)
        {
            var att = await _context.TrainingAttachment
                .Include(a => a.UserTraining)
                .FirstOrDefaultAsync(a => a.Id == id);
            if (att == null) return NotFound();

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Forbid();

            bool isManagerOrTrainer = User.IsInRole(Constants.AdministratorsRole)
                                   || User.IsInRole(Constants.QualityManagerRole)
                                   || User.IsInRole(Constants.TrainerRole)
                                   || User.IsInRole(Constants.AuthorisedPersonRole);
            bool isOwnRecord = att.UserTraining?.TraineeId == currentUser.Id;

            if (!isManagerOrTrainer && !isOwnRecord) return Forbid();

            if (!OpenQMS.Services.FileIntegrity.Matches(att.Content, att.FileHash))
            {
                AddAuditLog(att.UserTraining!.TrainingId, OpenQMS.Services.FileIntegrity.AuditAction, null, null,
                    $"{OpenQMS.Services.FileIntegrity.AuditNote(att.FileName)} (trainee: {att.UserTraining.TraineeId})");
                await _context.SaveChangesAsync();
                TempData["WorkflowError"] = OpenQMS.Services.FileIntegrity.FailureMessage(att.FileName);
                TempData["ActiveTab"] = "trainees";
                return RedirectToAction(nameof(Details), new { id = att.UserTraining.TrainingId });
            }

            AddAuditLog(att.UserTraining!.TrainingId, "Attachment downloaded", null, null,
                $"{att.FileName} (trainee: {att.UserTraining.TraineeId})");
            await _context.SaveChangesAsync();

            var wmCtx = new WatermarkContext(
                WatermarkKind.Attachment, null, "Training",
                att.UserTraining.TrainingId.ToString(), null,
                _userManager.GetUserName(User) ?? "Unknown", DateTime.UtcNow);
            var watermarked = WatermarkService.Apply(
                att.Content, Path.GetExtension(att.FileName), wmCtx);
            return File(watermarked, att.ContentType, att.FileName);
        }

        // GET: Trainings/Compliance
        [Authorize(Roles = "Administrator,QualityManager,Trainer")]
        public async Task<IActionResult> Compliance(int? documentId, string? userId, string? status, bool overdueOnly = false)
        {
            var isTrainer = User.IsInRole(Constants.TrainerRole)
                         && !User.IsInRole(Constants.QualityManagerRole)
                         && !User.IsInRole(Constants.AdministratorsRole);

            var query = _context.UserTraining
                .Include(ut => ut.Training)
                .Include(ut => ut.Trainee)
                .AsQueryable();

            if (isTrainer)
            {
                var trainerUser = await _userManager.GetUserAsync(User);
                query = query.Where(ut => ut.Training != null && ut.Training.TrainerId == trainerUser!.Id.ToString());
            }

            if (documentId.HasValue)
                query = query.Where(ut => ut.Training != null && ut.Training.PolicyId == documentId.Value);

            if (!string.IsNullOrEmpty(userId) && int.TryParse(userId, out var uid))
                query = query.Where(ut => ut.TraineeId == uid);

            if (!string.IsNullOrEmpty(status) && Enum.TryParse<UserTrainingStatus>(status, out var statusEnum))
                query = query.Where(ut => ut.Status == statusEnum);

            if (overdueOnly)
                query = query.Where(ut => ut.Training != null && ut.Training.DueDate.HasValue
                                        && ut.Training.DueDate.Value.Date < SiteTime.Today
                                        && ut.Status != UserTrainingStatus.Completed
                                        && ut.Status != UserTrainingStatus.Cancelled && ut.Status != UserTrainingStatus.Failed);

            var rows = await query.OrderByDescending(ut => ut.Id).Take(500).ToListAsync();

            // Load documents for filter dropdown
            ViewBag.Documents = await _context.AppDocument
                .Where(d => !d.IsDeleted)
                .OrderBy(d => d.DocumentId)
                .ToListAsync();
            ViewBag.AllUsers     = _userManager.Users.OrderBy(u => u.UserName).ToList();
            ViewBag.DocumentId   = documentId;
            ViewBag.UserId       = userId;
            ViewBag.Status       = status;
            ViewBag.OverdueOnly  = overdueOnly;
            ViewBag.StatusValues = Enum.GetValues<UserTrainingStatus>();

            return View(rows);
        }

        // Recalculate Training aggregate status based on latest UserTraining row per trainee (shared with role changes)
        private Task RecalculateTrainingStatus(Training training, int? completedById = null) =>
            _docWorkflow.RecalculateTrainingStatusAsync(training, completedById);

        private void AddAuditLog(int parentId, string action, string? fromStatus, string? toStatus, string? notes = null)
        {
            _context.MasterDataAuditLog.Add(new MasterDataAuditLog
            {
                EntityType = "Training",
                ParentId = parentId,
                Action = action,
                FromStatus = fromStatus,
                ToStatus = toStatus,
                PerformedBy = User.Identity?.Name ?? "System",
                PerformedOn = DateTime.UtcNow,
                Notes = notes
            });
        }
    }
}
