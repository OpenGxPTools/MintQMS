using Microsoft.EntityFrameworkCore;
using OpenQMS.Data;
using OpenQMS.Models;
using OpenQMS.Models.Navigation;

namespace OpenQMS.Services;

public class DocumentWorkflowService
{
    private readonly ApplicationDbContext _context;

    public DocumentWorkflowService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task ApplyEffectiveTransition(AppDocument document, string? performedBy, string? commentary)
    {
        var settings = await _context.SystemSettings.FindAsync(1) ?? new SystemSettings();
        document.Status          = AppDocument.DocumentStatus.Effective;
        document.IssuedOn        = DateTime.UtcNow;
        document.IssuedBy        = performedBy;
        document.IssueCommentary = commentary;
        if (document.PeriodicReviewRequired && !document.ReviewDueDate.HasValue)
            document.ReviewDueDate = DateTime.UtcNow.AddMonths(settings.DocumentReviewPeriodMonths);
        _context.AppDocument.Update(document);
        await SupersedePredecessorAsync(document, settings, performedBy);
    }

    /// <summary>
    /// The version a newly Effective version replaces stays Effective until this moment; now it becomes Obsolete
    /// (obsolete date and retention period set, as for a document made obsolete by hand) and its trainings still
    /// open are cancelled: the new version's training replaces them.
    /// </summary>
    private async Task SupersedePredecessorAsync(AppDocument document, SystemSettings settings, string? performedBy)
    {
        // Every older version of this document that is still Approved or Effective (the direct parent, and e.g. an
        // Effective v1 whose Approved v2 was itself revised into this v3): only one version is ever Effective.
        var older = await _context.AppDocument
            .Where(d => d.DocumentId == document.DocumentId && d.Id != document.Id && !d.IsDeleted && d.Version < document.Version
                        && (d.Status == AppDocument.DocumentStatus.Effective || d.Status == AppDocument.DocumentStatus.Approved))
            .ToListAsync();
        foreach (var old in older)
            await SupersedeOneAsync(old, document, settings, performedBy);
    }

    private async Task SupersedeOneAsync(AppDocument old, AppDocument document, SystemSettings settings, string? performedBy)
    {
        var now = DateTime.UtcNow;
        var from = old.Status.ToString();
        old.Status = AppDocument.DocumentStatus.Obsolete;
        old.IsLocked = true;
        old.ObsoletedOn = now;
        old.RetainUntil = now.AddYears(settings.DocumentRetentionYears);
        _context.AppDocument.Update(old);

        var open = await _context.Training.Include(t => t.Trainees)
            .Where(t => t.PolicyId == old.Id && !t.IsDeleted
                        && t.Status != Training.TrainingStatus.Completed && t.Status != Training.TrainingStatus.Cancelled)
            .ToListAsync();
        foreach (var t in open)
        {
            t.Status = Training.TrainingStatus.Cancelled;
            foreach (var ut in t.Trainees.Where(ut => ut.Status != UserTrainingStatus.Completed && ut.Status != UserTrainingStatus.Failed))
                ut.Status = UserTrainingStatus.Cancelled;
            _context.MasterDataAuditLog.Add(new MasterDataAuditLog
            {
                EntityType = "Training", ParentId = t.Id, Action = "Cancelled", ToStatus = "Cancelled",
                PerformedBy = performedBy ?? "System", PerformedOn = now,
                Notes = $"Document {old.DocumentId} v{old.Version:0.00} superseded by v{document.Version:0.00}."
            });
        }
        await WithdrawProposalsAsync(old.Id, performedBy, $"Document {old.DocumentId} v{old.Version:0.00} superseded by v{document.Version:0.00}.");
        _context.DocumentAuditLog.Add(new DocumentAuditLog
        {
            AppDocumentId = old.Id, Action = "Superseded", FromStatus = from, ToStatus = "Obsolete",
            PerformedBy = performedBy ?? "System", PerformedOn = now,
            Notes = $"Replaced by v{document.Version:0.00}, now Effective." + (open.Count > 0 ? $" {open.Count} open training(s) cancelled." : "")
        });
    }

    /// <summary>A version that is no longer in force (superseded or made obsolete): its open proposed trainings are
    /// withdrawn (audit-trailed), so none can be confirmed on it.</summary>
    public async Task WithdrawProposalsAsync(int documentVersionId, string? performedBy, string note)
    {
        var now = DateTime.UtcNow;
        foreach (var p in await _context.TrainingProposal
                     .Where(p => p.AppDocumentId == documentVersionId && p.Status == TrainingProposalStatus.Proposed).ToListAsync())
        {
            p.Status = TrainingProposalStatus.Withdrawn;
            p.DecidedOn = now;
            p.DecisionNote = note;
            _context.MasterDataAuditLog.Add(new MasterDataAuditLog
            {
                EntityType = "TrainingProposal", ParentId = p.Id, Action = "Proposal Withdrawn", FromStatus = "Proposed",
                ToStatus = "Withdrawn", PerformedBy = performedBy ?? "System", PerformedOn = now, Notes = note
            });
        }
    }

    /// <summary>A version made obsolete: every training still open on it is cancelled (also those started from
    /// proposals, which have no approval link) and its proposals withdrawn.</summary>
    public async Task EndOpenTrainingOnAsync(AppDocument version, string? performedBy, string note)
    {
        var now = DateTime.UtcNow;
        var open = await _context.Training.Include(t => t.Trainees)
            .Where(t => t.PolicyId == version.Id && !t.IsDeleted
                        && t.Status != Training.TrainingStatus.Completed && t.Status != Training.TrainingStatus.Cancelled)
            .ToListAsync();
        foreach (var t in open)
        {
            var from = t.Status.ToString();
            t.Status = Training.TrainingStatus.Cancelled;
            foreach (var ut in t.Trainees.Where(ut => ut.Status != UserTrainingStatus.Completed && ut.Status != UserTrainingStatus.Failed))
                ut.Status = UserTrainingStatus.Cancelled;
            _context.MasterDataAuditLog.Add(new MasterDataAuditLog
            {
                EntityType = "Training", ParentId = t.Id, Action = "Cancelled", FromStatus = from, ToStatus = "Cancelled",
                PerformedBy = performedBy ?? "System", PerformedOn = now, Notes = note
            });
        }
        await WithdrawProposalsAsync(version.Id, performedBy, note);
    }

    /// <summary>A revision that will not take over (deleted draft, withdrawn approval): the Effective version it came
    /// from is unlocked so it can be revised again.</summary>
    public async Task ReleasePredecessorAsync(AppDocument revision, string performedBy, string note)
    {
        if (!int.TryParse(revision.GeneratedFrom, out var prevId)) return;
        var old = await _context.AppDocument.FirstOrDefaultAsync(d => d.Id == prevId);
        if (old == null || old.IsDeleted
            || old.Status is not (AppDocument.DocumentStatus.Effective or AppDocument.DocumentStatus.Approved)) return;

        // The revision's approval closed the training requirements of this version; it stays in force, so the lines
        // closed BY THAT APPROVAL are put back in force. Only those: lines closed by an approved requirement change
        // (e.g. a change that removed every role) stay closed — a signed decision is never reversed here. A revision
        // that was never approved closed nothing.
        var lines = await _context.TrainingRoleRequirement.Where(r => r.AppDocumentId == old.Id && r.InForceFrom != null).ToListAsync();
        DateTime? closedAt = null;
        if (revision.ApprovedOn != null)
        {
            // the approval puts the revision's lines in force at the same instant it closes the old version's lines
            closedAt = await _context.TrainingRoleRequirement.Where(r => r.AppDocumentId == revision.Id && r.InForceFrom != null)
                           .Select(r => r.InForceFrom).FirstOrDefaultAsync();
            if (closedAt == null)   // the revision has no lines: match the approval time
            {
                var from = revision.ApprovedOn.Value.AddSeconds(-5); var to = revision.ApprovedOn.Value.AddSeconds(5);
                closedAt = lines.Where(r => r.InForceTo >= from && r.InForceTo <= to).Select(r => r.InForceTo).FirstOrDefault();
            }
        }
        if (closedAt != null && lines.Count > 0 && lines.All(r => r.InForceTo != null))
        {
            var reopened = lines.Where(r => r.InForceTo == closedAt).ToList();
            foreach (var r in reopened) r.InForceTo = null;
            if (reopened.Count > 0)
            _context.DocumentAuditLog.Add(new DocumentAuditLog
            {
                AppDocumentId = old.Id, Action = "Training Requirements In Force", FromStatus = old.Status.ToString(), ToStatus = old.Status.ToString(),
                PerformedBy = performedBy, PerformedOn = DateTime.UtcNow,
                Notes = $"Back in force: the revision v{revision.Version:0.00} will not take over. "
                        + string.Join("; ", reopened.OrderBy(r => r.RoleName).Select(r => $"{r.RoleName}: {r.TrainingType}"))
            });
        }

        if (!old.IsLocked) return;
        old.IsLocked = false;
        _context.AppDocument.Update(old);
        _context.DocumentAuditLog.Add(new DocumentAuditLog
        {
            AppDocumentId = old.Id, Action = "Unlocked", FromStatus = old.Status.ToString(), ToStatus = old.Status.ToString(),
            PerformedBy = performedBy, PerformedOn = DateTime.UtcNow, Notes = note
        });
    }

    public async Task CheckAndAutoEffective(int trainingId, string? performedBy)
    {
        var dtr = await _context.DocumentTrainingRequirement
            .Where(r => r.TrainingId == trainingId)
            .FirstOrDefaultAsync();
        if (dtr == null) return;

        var allLinked = await _context.DocumentTrainingRequirement
            .Where(r => r.DocumentId == dtr.DocumentId)
            .Include(r => r.Training)
            .ToListAsync();

        if (allLinked.All(r => r.Training.Status == Training.TrainingStatus.Completed))
        {
            var document = await _context.AppDocument.FirstOrDefaultAsync(d => d.Id == dtr.DocumentId);
            if (document?.Status == AppDocument.DocumentStatus.Approved)
            {
                await ApplyEffectiveTransition(document, performedBy, null);
                _context.DocumentAuditLog.Add(new DocumentAuditLog
                {
                    AppDocumentId = document.Id,
                    Action        = "Document Issued",
                    FromStatus    = "Approved",
                    ToStatus      = "Effective",
                    PerformedBy   = performedBy ?? "System",
                    PerformedOn   = DateTime.UtcNow,
                    Notes         = "Automatically issued: all training completed."
                });
            }
        }
    }

        // Recalculate Training aggregate status based on latest UserTraining row per trainee
        public async Task RecalculateTrainingStatusAsync(Training training, int? completedById = null)
        {
            var allRows = await _context.UserTraining
                .Where(ut => ut.TrainingId == training.Id)
                .OrderByDescending(ut => ut.Id)
                .ToListAsync();

            // A trainee whose latest row was cancelled (role taken away, account deactivated) no longer counts.
            var latestPerTrainee = allRows
                .GroupBy(ut => ut.TraineeId)
                .Select(g => g.First())
                .Where(r => r.Status != OpenQMS.Models.Navigation.UserTrainingStatus.Cancelled)
                .ToList();

            // Everyone on it was removed (cancelled): nobody was trained, so the training is not completed (and its
            // document does not become Effective by itself); it stays open so trainees can be added.
            if (latestPerTrainee.Count == 0 && allRows.Count > 0)
            {
                _context.Training.Update(training);
                return;
            }
            Training.TrainingStatus newStatus;
            if (latestPerTrainee.Count == 0)
                newStatus = Training.TrainingStatus.Completed;
            else if (latestPerTrainee.All(r => r.Status == OpenQMS.Models.Navigation.UserTrainingStatus.Completed))
                newStatus = Training.TrainingStatus.Completed;
            else if (latestPerTrainee.All(r => r.Status == OpenQMS.Models.Navigation.UserTrainingStatus.Completed
                                            || r.Status == OpenQMS.Models.Navigation.UserTrainingStatus.PendingTrainerConfirmation))
                newStatus = Training.TrainingStatus.PendingTrainerConfirmation;
            else if (latestPerTrainee.All(r => r.Status == OpenQMS.Models.Navigation.UserTrainingStatus.Scheduled))
                newStatus = Training.TrainingStatus.Scheduled;
            else
                newStatus = Training.TrainingStatus.InProgress;

            if (training.Status != Training.TrainingStatus.Cancelled)
            {
                var previousStatus = training.Status;
                training.Status = newStatus;
                // Capture completion metadata when auto-completing so the Overview tab is never blank
                if (newStatus == Training.TrainingStatus.Completed && training.CompletedOn == null)
                {
                    training.CompletedOn = DateTime.UtcNow;
                    training.CompletedBy = completedById; // null = system/auto; trainer id when CA verifier triggers it
                    // the retention clock starts at completion (as for every completed record), and the training's own
                    // audit trail says when and why it completed
                    var settings = await _context.SystemSettings.FindAsync(1) ?? new SystemSettings();
                    training.RetainUntil = training.CompletedOn.Value.AddYears(settings.TrainingRetentionYears);
                    _context.MasterDataAuditLog.Add(new MasterDataAuditLog
                    {
                        EntityType = "Training", ParentId = training.Id, Action = "Completed",
                        FromStatus = previousStatus.ToString(), ToStatus = Training.TrainingStatus.Completed.ToString(),
                        PerformedBy = "System", PerformedOn = training.CompletedOn.Value,
                        Notes = "Every trainee has completed the training."
                    });
                }
            }
            _context.Training.Update(training);
        }
}
