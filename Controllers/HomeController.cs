/*
This file is part of the OpenQMS.net project (https://github.com/C-realize/OpenQMS).
Copyright (C) 2022-2025  C-realize IT Services SRL (https://www.c-realize.com)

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

using OpenQMS.Localization;
using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenQMS.Authorization;
using OpenQMS.Data;
using OpenQMS.Models;
using OpenQMS.Models.LC;
using OpenQMS.Models.RI;
using OpenQMS.Models.ViewModels;
using OpenQMS.Services.Workflow;

namespace OpenQMS.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<AppUser> _userManager;
        private readonly WorkQueueService _workQueue;

        public HomeController(ILogger<HomeController> logger, ApplicationDbContext context, UserManager<AppUser> userManager,
                              WorkQueueService workQueue)
        {
            _logger = logger;
            _context = context;
            _userManager = userManager;
            _workQueue = workQueue;
        }

        public async Task<IActionResult> Index()
        {
            var vm = new HomeViewModel();
            var today = SiteTime.Today;
            var lcWarnDays = (await _context.SystemSettings.FindAsync(1))?.LcExpiryWarningDays ?? 90;
            var cutoff90 = today.AddDays(lcWarnDays);   // LC expiry warning window (System Settings)
            ViewBag.LcExpiryWarningDays = lcWarnDays;

            // ── My work: tasks assigned to me, waiting for my roles, raised by me (workflow rules) ──
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null)
            {
                var open = await _workQueue.OpenItemsAsync();
                vm.MyTasks = WorkQueueService.AssignedTo(open, currentUser);
                vm.WaitingForMyRoles = await _workQueue.WaitingForAsync(open, currentUser);
                vm.ComingUp = await _workQueue.PlannedForAsync(currentUser);
                vm.RaisedByMe = WorkQueueService.RaisedBy(open, currentUser);

                // Trainings I attend are assigned per trainee in the Training module: they are my tasks too.
                vm.MyRecentTrainings = (await _context.UserTraining
                    .Where(ut => ut.TraineeId == currentUser.Id
                              && ut.Training.Status == Training.TrainingStatus.Scheduled)
                    .Include(ut => ut.Training)
                    .OrderBy(ut => ut.Training.DueDate)
                    .ToListAsync())
                    .Select(ut => new HomeActivityItem
                    {
                        Id = ut.Training.Id,
                        RecordId = ut.Training.TrainingId,
                        Title = ut.Training.Name,
                        Status = "Scheduled",
                        BadgeClass = "primary",
                        Date = ut.Training.DueDate ?? ut.Training.CreatedOn
                    }).ToList();
                vm.MyTrainings = vm.MyRecentTrainings.Count;
            }

            // Regulatory items outside the workflow rules stay in "Available Tasks" for Regulatory Managers.
            var isRM = User.IsInRole(Constants.RegulatoryManagerRole);   // the Administrator takes no regulatory work
            vm.IsRegulatoryManager = isRM;

            if (isRM)
            {
                vm.PendingAdverseEvents = (await _context.AdverseEvent
                    .Where(ae => ae.Status == AdverseEvent.AEStatus.PendingApproval)
                    .OrderBy(ae => ae.TGADeadlineDate ?? DateTime.MaxValue)
                    .Take(5).ToListAsync())
                    .Select(ae => new HomeActivityItem
                    {
                        Id = ae.Id, RecordId = ae.AENumber,
                        Title = ae.MedDRAPT ?? this.T("(No preferred term)"),
                        Status = "Needs Approval", BadgeClass = "danger",
                        Date = ae.TGADeadlineDate ?? ae.ReportDate
                    }).ToList();

                vm.PendingSignalReviews = (await _context.PVSignalReview
                    .Where(s => s.Status == PVSignalReview.SignalStatus.Confirmed)
                    .OrderBy(s => s.DetectedOn)
                    .Take(5).ToListAsync())
                    .Select(s => new HomeActivityItem
                    {
                        Id = s.Id, RecordId = $"SIG-{s.Id:D4}", Title = s.MedDRAPT,
                        Status = "Confirmed — Action Required", BadgeClass = "danger",
                        Date = s.DetectedOn
                    }).ToList();

                vm.PendingLCRenewals = (await _context.LicenceCertificationRecords
                    .Where(lc => !lc.IsDeleted && lc.Status == LCStatus.RenewalDue)
                    .OrderBy(lc => lc.ExpiryDate ?? DateTime.MaxValue)
                    .Take(5).ToListAsync())
                    .Select(lc => new HomeActivityItem
                    {
                        Id = lc.Id, RecordId = lc.LCNumber, Title = lc.HolderName,
                        Status = "Renewal Due", BadgeClass = "danger",
                        Date = lc.ExpiryDate ?? lc.NextRenewalDue ?? today
                    }).ToList();
            }

            // ── Quality Events KPIs ───────────────────────────────────────

            vm.OpenCAPAs = _context.Capa != null
                ? await _context.Capa.CountAsync(c => !c.IsDeleted && c.Status != Capa.CapaStatus.Approved)
                : 0;

            vm.OpenDeviations = _context.Deviation != null
                ? await _context.Deviation.CountAsync(d => !d.IsDeleted && d.Status != Deviation.DeviationStatus.Approved)
                : 0;

            vm.OpenComplaints = await _context.Complaint
                .CountAsync(c => !c.IsDeleted && c.Status != Complaint.ComplaintStatus.Closed);

            vm.OpenChanges = _context.Change != null
                ? await _context.Change.CountAsync(c => !c.IsDeleted && c.Status != Change.ChangeStatus.Approved)
                : 0;

            // ── Quality Systems KPIs ──────────────────────────────────────

            vm.ActiveAudits = await _context.Audit
                .CountAsync(a => !a.IsDeleted
                              && a.Status != Audit.AuditStatus.Approved
                              && a.Status != Audit.AuditStatus.Closed);

            vm.OpenRisks = await _context.Risk
                .CountAsync(r => !r.IsDeleted && r.Status != Risk.RiskStatus.Closed);

            vm.ScheduledTrainings = await _context.Training
                .CountAsync(t => !t.IsDeleted && t.Status == Training.TrainingStatus.Scheduled);

            vm.DocumentsForReview = await _context.AppDocument
                .CountAsync(d => !d.IsDeleted
                              && (d.Status == AppDocument.DocumentStatus.Draft
                               || d.Status == AppDocument.DocumentStatus.UnderReview));

            vm.DocsReviewOverdue = await _context.AppDocument
                .CountAsync(d => !d.IsDeleted && !d.IsLocked
                              && d.Status == AppDocument.DocumentStatus.Approved
                              && d.ReviewDueDate.HasValue
                              && d.ReviewDueDate.Value.Date < today);

            vm.DocsReviewDueSoon = await _context.AppDocument
                .CountAsync(d => !d.IsDeleted && !d.IsLocked
                              && d.Status == AppDocument.DocumentStatus.Approved
                              && d.ReviewDueDate.HasValue
                              && d.ReviewDueDate.Value.Date >= today
                              && d.ReviewDueDate.Value.Date <= today.AddDays(30));

            // ── Supporting Documents KPIs ─────────────────────────────────
            var soonDate = today.AddDays(30);

            vm.SupportingDocsExpired =
                await _context.ProductDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date < today)
              + await _context.MaterialDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date < today)
              + await _context.ProcessDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date < today)
              + await _context.AssetDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date < today)
              + await _context.ServiceDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date < today)
              + await _context.CustomerDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date < today)
              + await _context.SupplierDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date < today);

            vm.SupportingDocsExpiringSoon =
                await _context.ProductDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date >= today && d.ExpiryDate.Value.Date <= soonDate)
              + await _context.MaterialDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date >= today && d.ExpiryDate.Value.Date <= soonDate)
              + await _context.ProcessDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date >= today && d.ExpiryDate.Value.Date <= soonDate)
              + await _context.AssetDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date >= today && d.ExpiryDate.Value.Date <= soonDate)
              + await _context.ServiceDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date >= today && d.ExpiryDate.Value.Date <= soonDate)
              + await _context.CustomerDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date >= today && d.ExpiryDate.Value.Date <= soonDate)
              + await _context.SupplierDocument.CountAsync(d => d.ExpiryDate.HasValue && d.ExpiryDate.Value.Date >= today && d.ExpiryDate.Value.Date <= soonDate);

            // ── Regulatory KPIs ───────────────────────────────────────────

            vm.OpenAdverseEvents = await _context.AdverseEvent
                .CountAsync(ae => ae.Status != AdverseEvent.AEStatus.Closed
                               && ae.Status != AdverseEvent.AEStatus.Voided
                               && ae.Status != AdverseEvent.AEStatus.Approved);

            vm.LCRenewalsDue = await _context.LicenceCertificationRecords
                .CountAsync(lc => !lc.IsDeleted &&
                            (lc.Status == LCStatus.RenewalDue ||
                             (lc.ExpiryDate.HasValue && lc.ExpiryDate <= cutoff90 &&
                              lc.Status != LCStatus.Expired &&
                              lc.Status != LCStatus.Suspended &&
                              lc.Status != LCStatus.Withdrawn &&
                              lc.Status != LCStatus.NotApplicable)));

            vm.ActiveRIApplications = await _context.RegulatoryApplications
                .CountAsync(r => !r.IsDeleted &&
                            r.Status != RIApplicationStatus.Approved &&
                            r.Status != RIApplicationStatus.Rejected &&
                            r.Status != RIApplicationStatus.Withdrawn &&
                            r.Status != RIApplicationStatus.Suspended);

            vm.OpenSignalReviews = await _context.PVSignalReview
                .CountAsync(s => s.Status == PVSignalReview.SignalStatus.Open
                              || s.Status == PVSignalReview.SignalStatus.UnderReview
                              || s.Status == PVSignalReview.SignalStatus.Confirmed);

            // ── Global Active Items ───────────────────────────────────────

            if (_context.Capa != null)
            {
                vm.RecentCAPAs = (await _context.Capa
                    .Where(c => !c.IsDeleted && c.Status != Capa.CapaStatus.Approved)
                    .OrderBy(c => c.TargetCompletionDate == null).ThenBy(c => c.TargetCompletionDate).ThenByDescending(c => c.DeterminedOn)
                    .Take(5).ToListAsync())
                    .Select(c => new HomeActivityItem
                    {
                        Id = c.Id, RecordId = c.CapaId, Title = c.Title,
                        Status = c.Status switch
                        {
                            Capa.CapaStatus.PendingAssessment => "Pending Assessment",
                            Capa.CapaStatus.PendingApproval   => "Pending Approval",
                            _ => EnumHelper.Display(c.Status)
                        },
                        BadgeClass = c.Status switch
                        {
                            Capa.CapaStatus.Determination  => "secondary",
                            Capa.CapaStatus.Assessment     => "info",
                            Capa.CapaStatus.Accepted       => "primary",
                            Capa.CapaStatus.Implementation => "primary",
                            _ => "secondary"
                        },
                        Date = c.DeterminedOn,
                        DueDate = c.TargetCompletionDate
                    }).ToList();
            }

            if (_context.Deviation != null)
            {
                vm.RecentDeviations = (await _context.Deviation
                    .Where(d => !d.IsDeleted && d.Status != Deviation.DeviationStatus.Approved)
                    .OrderBy(d => d.TargetResolutionDate == null).ThenBy(d => d.TargetResolutionDate).ThenByDescending(d => d.IdentifiedOn)
                    .Take(5).ToListAsync())
                    .Select(d => new HomeActivityItem
                    {
                        Id = d.Id, RecordId = d.DeviationId, Title = d.Title,
                        Status = d.Status switch
                        {
                            Deviation.DeviationStatus.PendingAcceptance => "Pending Acceptance",
                            _ => EnumHelper.Display(d.Status)
                        },
                        BadgeClass = d.Status switch
                        {
                            Deviation.DeviationStatus.Identification    => "secondary",
                            Deviation.DeviationStatus.Evaluation        => "info",
                            Deviation.DeviationStatus.PendingAcceptance => "warning",
                            Deviation.DeviationStatus.Accepted          => "primary",
                            Deviation.DeviationStatus.Resolution        => "primary",
                            _ => "secondary"
                        },
                        Date = d.IdentifiedOn,
                        DueDate = d.TargetResolutionDate
                    }).ToList();
            }

            vm.RecentComplaints = (await _context.Complaint
                .Where(c => !c.IsDeleted && c.Status != Complaint.ComplaintStatus.Closed)
                .OrderBy(c => c.TargetResolutionDate == null).ThenBy(c => c.TargetResolutionDate).ThenByDescending(c => c.ReceivedOn)
                .Take(5).ToListAsync())
                .Select(c => new HomeActivityItem
                {
                    Id = c.Id, RecordId = c.ComplaintId, Title = c.Title,
                    Status = c.Status switch
                    {
                        Complaint.ComplaintStatus.PendingAcceptance => "Pending Acceptance",
                        _ => EnumHelper.Display(c.Status)
                    },
                    BadgeClass = c.Status switch
                    {
                        Complaint.ComplaintStatus.Received          => "secondary",
                        Complaint.ComplaintStatus.Evaluation        => "info",
                        Complaint.ComplaintStatus.PendingAcceptance => "warning",
                        Complaint.ComplaintStatus.Resolution        => "primary",
                        _ => "secondary"
                    },
                    Date = c.ReceivedOn,
                    DueDate = c.TargetResolutionDate
                }).ToList();

            vm.RecentRisks = (await _context.Risk
                .Where(r => !r.IsDeleted && r.Status != Risk.RiskStatus.Closed)
                .OrderBy(r => r.TargetCompletionDate == null).ThenBy(r => r.TargetCompletionDate).ThenByDescending(r => r.IdentifiedOn)
                .Take(5).ToListAsync())
                .Select(r => new HomeActivityItem
                {
                    Id = r.Id, RecordId = r.RiskId, Title = r.Title,
                    Status = r.Status switch
                    {
                        Risk.RiskStatus.PendingAssessment => "Pending Assessment",
                        Risk.RiskStatus.PendingReview     => "Pending Review",
                        _                                  => EnumHelper.Display(r.Status)
                    },
                    BadgeClass = r.Status switch
                    {
                        Risk.RiskStatus.Identification    => "secondary",
                        Risk.RiskStatus.Assessment        => "info",
                        Risk.RiskStatus.PendingAssessment => "warning",
                        Risk.RiskStatus.Mitigation        => "primary",
                        Risk.RiskStatus.PendingReview     => "warning",
                        Risk.RiskStatus.Review            => "warning",
                        _                                  => "secondary"
                    },
                    Date = r.IdentifiedOn,
                    DueDate = r.TargetCompletionDate
                }).ToList();

            vm.RecentAudits = (await _context.Audit
                .Where(a => !a.IsDeleted
                         && a.Status != Audit.AuditStatus.Approved
                         && a.Status != Audit.AuditStatus.Closed)
                .OrderByDescending(a => a.ScheduledOn)
                .Take(5).ToListAsync())
                .Select(a => new HomeActivityItem
                {
                    Id = a.Id, RecordId = a.AuditId, Title = a.Title,
                    Status = a.Status switch
                    {
                        Audit.AuditStatus.InProgress  => "In Progress",
                        Audit.AuditStatus.ReportDraft => "Report Draft",
                        Audit.AuditStatus.UnderReview => "Under Review",
                        _ => EnumHelper.Display(a.Status)
                    },
                    BadgeClass = a.Status switch
                    {
                        Audit.AuditStatus.Scheduled   => "secondary",
                        Audit.AuditStatus.InProgress  => "primary",
                        Audit.AuditStatus.ReportDraft => "info",
                        Audit.AuditStatus.UnderReview => "info",
                        _ => "secondary"
                    },
                    Date = a.ScheduledOn
                }).ToList();

            // Drafts and documents under review: everyone sees their own; Quality Managers, Authorised Persons and the
            // Administrator see all (the same rule as the Document Register) — no link to a document the person cannot open
            var seesAllDocs = User.IsInRole(Constants.QualityManagerRole) || User.IsInRole(Constants.AuthorisedPersonRole)
                              || User.IsInRole(Constants.AdministratorsRole);
            var myName = User.Identity?.Name;
            vm.RecentDocuments = (await _context.AppDocument
                .Where(d => !d.IsDeleted
                         && (d.Status == AppDocument.DocumentStatus.Draft
                          || d.Status == AppDocument.DocumentStatus.UnderReview)
                         && (seesAllDocs || d.AuthoredBy == myName))
                .OrderByDescending(d => d.AuthoredOn)
                .Take(5).ToListAsync())
                .Select(d => new HomeActivityItem
                {
                    Id = d.Id, RecordId = d.DocumentId, Title = d.Title,
                    Status = EnumHelper.Display(d.Status),
                    BadgeClass = d.Status switch
                    {
                        AppDocument.DocumentStatus.Draft       => "secondary",
                        AppDocument.DocumentStatus.UnderReview => "info",
                        _ => "secondary"
                    },
                    Date = d.AuthoredOn
                }).ToList();

            // Scheduled trainings: people who see every training (as in the Training Register) see all; others see the
            // ones they are a trainee in (they can open only those)
            var seesAllTrainings = User.IsInRole(Constants.AdministratorsRole) || User.IsInRole(Constants.QualityManagerRole)
                                   || User.IsInRole(Constants.RegulatoryManagerRole) || User.IsInRole(Constants.TrainerRole)
                                   || User.IsInRole(Constants.AuthorisedPersonRole) || User.IsInRole(Constants.AuditorRole);
            var myId = currentUser?.Id;
            vm.RecentTrainings = (await _context.Training
                .Where(t => !t.IsDeleted && t.Status == Training.TrainingStatus.Scheduled
                         && (seesAllTrainings || t.Trainees.Any(ut => ut.TraineeId == myId && ut.Status != OpenQMS.Models.Navigation.UserTrainingStatus.Cancelled)))
                .OrderBy(t => t.DueDate)
                .Take(5).ToListAsync())
                .Select(t => new HomeActivityItem
                {
                    Id = t.Id, RecordId = t.TrainingId, Title = t.Name,
                    Status = "Scheduled", BadgeClass = "primary",
                    Date = t.DueDate ?? t.CreatedOn
                }).ToList();

            // ── Regulatory Active Items ───────────────────────────────────

            vm.RecentAdverseEvents = (await _context.AdverseEvent
                .Where(ae => ae.Status != AdverseEvent.AEStatus.Closed
                          && ae.Status != AdverseEvent.AEStatus.Voided
                          && ae.Status != AdverseEvent.AEStatus.Approved)
                .OrderBy(ae => ae.TGADeadlineDate ?? DateTime.MaxValue)
                .Take(5).ToListAsync())
                .Select(ae => new HomeActivityItem
                {
                    Id = ae.Id, RecordId = ae.AENumber,
                    Title = ae.MedDRAPT ?? this.T("(No preferred term)"),
                    Status = ae.Status switch
                    {
                        AdverseEvent.AEStatus.UnderMedicalReview => "Under Medical Review",
                        AdverseEvent.AEStatus.PendingApproval    => "Pending Approval",
                        _ => EnumHelper.Display(ae.Status)
                    },
                    BadgeClass = ae.Status switch
                    {
                        AdverseEvent.AEStatus.Draft              => "secondary",
                        AdverseEvent.AEStatus.UnderMedicalReview => "info",
                        AdverseEvent.AEStatus.PendingApproval    => "warning",
                        _ => "secondary"
                    },
                    Date = ae.TGADeadlineDate ?? ae.ReportDate
                }).ToList();

            vm.LCExpiringSoon = (await _context.LicenceCertificationRecords
                .Where(lc => !lc.IsDeleted &&
                            (lc.Status == LCStatus.RenewalDue ||
                             (lc.ExpiryDate.HasValue && lc.ExpiryDate <= cutoff90 &&
                              lc.Status != LCStatus.Expired &&
                              lc.Status != LCStatus.Suspended &&
                              lc.Status != LCStatus.Withdrawn &&
                              lc.Status != LCStatus.NotApplicable)))
                .OrderBy(lc => lc.ExpiryDate ?? DateTime.MaxValue)
                .Take(5).ToListAsync())
                .Select(lc => new HomeActivityItem
                {
                    Id = lc.Id, RecordId = lc.LCNumber,
                    Title = lc.HolderName,
                    Status = lc.Status switch
                    {
                        LCStatus.RenewalDue        => "Renewal Due",
                        LCStatus.ConditionsApplied => "Active",
                        LCStatus.IssuedActive      => "Active",
                        _ => EnumHelper.Display(lc.Status)
                    },
                    BadgeClass = lc.Status switch
                    {
                        LCStatus.RenewalDue        => "warning",
                        LCStatus.ConditionsApplied => "success",
                        _ => "warning"
                    },
                    Date = lc.ExpiryDate ?? lc.NextRenewalDue ?? today
                }).ToList();

            vm.RecentRIApplications = (await _context.RegulatoryApplications
                .Where(r => !r.IsDeleted &&
                            r.Status != RIApplicationStatus.Approved &&
                            r.Status != RIApplicationStatus.Rejected &&
                            r.Status != RIApplicationStatus.Withdrawn &&
                            r.Status != RIApplicationStatus.Suspended)
                .OrderBy(r => r.TargetDecisionDate ?? DateTime.MaxValue)
                .Take(5).ToListAsync())
                .Select(r => new HomeActivityItem
                {
                    Id = r.Id, RecordId = r.RINumber,
                    Title = r.ProductName,
                    Status = r.Status switch
                    {
                        RIApplicationStatus.UnderReview       => "Under Review",
                        RIApplicationStatus.ClockStop         => "Clock Stop",
                        RIApplicationStatus.ConditionsActive  => "Conditions Active",
                        RIApplicationStatus.VariationRequired => "Variation Required",
                        RIApplicationStatus.RenewalDue        => "Renewal Due",
                        _ => EnumHelper.Display(r.Status)
                    },
                    BadgeClass = r.Status switch
                    {
                        RIApplicationStatus.Strategy          => "secondary",
                        RIApplicationStatus.Preparation       => "secondary",
                        RIApplicationStatus.Submitted         => "info",
                        RIApplicationStatus.UnderReview       => "info",
                        RIApplicationStatus.ClockStop         => "hold",
                        RIApplicationStatus.ConditionsActive  => "success",
                        RIApplicationStatus.VariationRequired => "warning",
                        RIApplicationStatus.RenewalDue        => "warning",
                        _ => "secondary"
                    },
                    Date = r.TargetDecisionDate ?? r.SubmissionDate ?? r.CreatedAt
                }).ToList();

            vm.RecentSignalReviews = (await _context.PVSignalReview
                .Where(s => s.Status == PVSignalReview.SignalStatus.Open
                         || s.Status == PVSignalReview.SignalStatus.UnderReview
                         || s.Status == PVSignalReview.SignalStatus.Confirmed)
                .OrderByDescending(s => s.DetectedOn)
                .Take(5).ToListAsync())
                .Select(s => new HomeActivityItem
                {
                    Id = s.Id,
                    RecordId = $"SIG-{s.Id:D4}",
                    Title = s.MedDRAPT,
                    Status = s.Status switch
                    {
                        PVSignalReview.SignalStatus.UnderReview => "Under Review",
                        _ => EnumHelper.Display(s.Status)
                    },
                    BadgeClass = s.Status switch
                    {
                        PVSignalReview.SignalStatus.Open        => "secondary",
                        PVSignalReview.SignalStatus.UnderReview => "info",
                        PVSignalReview.SignalStatus.Confirmed   => "danger",
                        _ => "secondary"
                    },
                    Date = s.DetectedOn
                }).ToList();

            return View(vm);
        }

        // Public (linked from the login page footer): licence, disclaimer and source-code offer (AGPLv3 s.13)
        [AllowAnonymous]
        public IActionResult About()
        {
            return View();
        }

        public async Task<ActionResult> Dashboard()
        {
            IQueryable<AuthoredOnGroup> data =
                from document in _context.AppDocument
                group document by document.AuthoredOn.Date into dateGroup
                select new AuthoredOnGroup()
                {
                    AuthoredOn = dateGroup.Key,
                    DocumentCount = dateGroup.Count()
                };

            return View(await data.AsNoTracking().ToListAsync());
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
