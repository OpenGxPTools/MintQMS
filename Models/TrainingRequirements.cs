using System.ComponentModel.DataAnnotations;

namespace OpenQMS.Models
{
    /// <summary>
    /// One line of a document version's training requirements: people holding <see cref="RoleName"/> must be
    /// trained on the document, the first time with <see cref="TrainingType"/> (the full training for that role).
    /// A Draft version's lines have no <see cref="InForceFrom"/>; the approval signature puts them in force, and a
    /// later approved change closes them (<see cref="InForceTo"/>) and adds the new lines, so the history shows
    /// which requirement applied on which date.
    /// </summary>
    public class TrainingRoleRequirement
    {
        public int Id { get; set; }
        public int AppDocumentId { get; set; }
        public AppDocument? Document { get; set; }
        [MaxLength(256)]
        public string RoleName { get; set; } = string.Empty;
        public TrainingType TrainingType { get; set; } = TrainingType.ReadAndAcknowledge;
        public DateTime? InForceFrom { get; set; }
        public DateTime? InForceTo { get; set; }
        public int? ChangeId { get; set; }
        public DateTime CreatedOn { get; set; }
        public string CreatedBy { get; set; } = string.Empty;
    }

    public enum TrainingRequirementChangeStatus
    {
        Pending,
        Approved,
        Rejected,
        Withdrawn
    }

    /// <summary>
    /// A change to the training requirements of an Approved or Effective document, prepared by a Trainer, Quality
    /// Manager or Authorised Person and approved or rejected with an electronic signature by a Quality Manager or
    /// Authorised Person (no four-eyes rule; a Trainer prepares but never approves). The lines change only when it is approved.
    /// </summary>
    public class TrainingRequirementChange
    {
        public int Id { get; set; }
        public int AppDocumentId { get; set; }
        public AppDocument? Document { get; set; }
        /// <summary>The proposed lines, JSON: [{"RoleName":"…","TrainingType":1}, …].</summary>
        public string ProposedJson { get; set; } = "[]";
        public string Reason { get; set; } = string.Empty;
        public TrainingRequirementChangeStatus Status { get; set; } = TrainingRequirementChangeStatus.Pending;
        public int PreparedById { get; set; }
        public AppUser? PreparedBy { get; set; }
        public DateTime PreparedOn { get; set; }
        public int? DecidedById { get; set; }
        public AppUser? DecidedBy { get; set; }
        public DateTime? DecidedOn { get; set; }
        public string? DecisionNote { get; set; }
    }

    public enum TrainingProposalReason
    {
        [Display(Name = "Role requires this document")] RoleRequirement,
        [Display(Name = "Retraining")]                  Retrain
    }

    public enum TrainingProposalStatus
    {
        Proposed,
        Confirmed,
        Declined,
        Withdrawn
    }

    /// <summary>
    /// A training MintQMS proposes for one person on one document version (the person holds a role the document's
    /// requirements list and has no training on this version), or a retraining someone asked for. It starts only
    /// when a Quality Manager or Authorised Person confirms it with an electronic signature.
    /// </summary>
    public class TrainingProposal
    {
        public int Id { get; set; }
        public int AppDocumentId { get; set; }
        public AppDocument? Document { get; set; }
        public int TraineeId { get; set; }
        public AppUser? Trainee { get; set; }
        [MaxLength(256)]
        public string? RoleName { get; set; }
        public TrainingProposalReason Reason { get; set; } = TrainingProposalReason.RoleRequirement;
        public TrainingType TrainingType { get; set; } = TrainingType.ReadAndAcknowledge;
        public string? TrainerId { get; set; }
        public DateTime? DueDate { get; set; }
        public string? Note { get; set; }
        /// <summary>Record that led to a retraining (e.g. a deviation or CAPA number), free text.</summary>
        [MaxLength(64)]
        public string? LinkedRecord { get; set; }
        public TrainingProposalStatus Status { get; set; } = TrainingProposalStatus.Proposed;
        public DateTime CreatedOn { get; set; }
        /// <summary>Who raised it (a Retrain) — null when MintQMS proposed it.</summary>
        public int? RaisedById { get; set; }
        /// <summary>Who last prepared it (changed type, trainer, due date or note).</summary>
        public int? PreparedById { get; set; }
        public DateTime? PreparedOn { get; set; }
        public int? DecidedById { get; set; }
        public AppUser? DecidedBy { get; set; }
        public DateTime? DecidedOn { get; set; }
        public string? DecisionNote { get; set; }
        public int? TrainingId { get; set; }
        public Training? Training { get; set; }
    }

    /// <summary>A person's training state on one document (the Training Matrix cell).</summary>
    public enum MatrixCell
    {
        [Display(Name = "Not required")]          NotRequired,
        [Display(Name = "No training arranged")]  NotAssigned,
        [Display(Name = "Waiting for confirmation")] Proposed,
        [Display(Name = "In progress")]           InProgress,
        [Display(Name = "Waiting for trainer")]   WaitingForTrainer,   // read; the trainer has not yet confirmed competency
        [Display(Name = "Overdue")]               Overdue,
        [Display(Name = "Competency assessment needed")] FullTrainingMissing,   // read the current version; the role's Competency Assessment not done
        [Display(Name = "Trained")]               Trained
    }
}
