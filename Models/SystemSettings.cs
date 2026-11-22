using System.ComponentModel.DataAnnotations;

namespace OpenQMS.Models
{
    public class SystemSettings
    {
        public int Id { get; set; }

        // ── Tier 1: Organisation Profile ─────────────────────────────────
        [Display(Name = "Organisation Name")]
        [MaxLength(200)]
        public string OrganisationName { get; set; } = string.Empty;

        [Display(Name = "Organisation Address")]
        [MaxLength(500)]
        public string OrganisationAddress { get; set; } = string.Empty;

        [Display(Name = "Logo Path")]
        [MaxLength(500)]
        public string? LogoPath { get; set; }

        [Display(Name = "Date Format")]
        [MaxLength(20)]
        public string DateFormat { get; set; } = "dd/MM/yyyy";

        [Display(Name = "Site Time Zone")]
        [MaxLength(64)]
        public string TimeZoneId { get; set; } = SiteTime.DefaultZoneId;

        [Display(Name = "Default Page Size")]
        [Range(5, 200)]
        public int DefaultPageSize { get; set; } = 25;

        // ── Tier 2: Expiry / Due Warning Thresholds ───────────────────────
        [Display(Name = "LC Expiry Warning (days)")]
        [Range(1, 365)]
        public int LcExpiryWarningDays { get; set; } = 90;

        [Display(Name = "Maintenance Due Warning (days)")]
        [Range(1, 365)]
        public int MaintenanceDueWarningDays { get; set; } = 30;

        [Display(Name = "Training Due Warning (days)")]
        [Range(1, 365)]
        public int TrainingDueWarningDays { get; set; } = 30;

        // ── Tier 2: Default Resolution Deadlines ─────────────────────────
        [Display(Name = "Default CAPA Resolution (days)")]
        [Range(1, 365)]
        public int DefaultCapaResolutionDays { get; set; } = 30;

        [Display(Name = "Default Deviation Resolution (days)")]
        [Range(1, 365)]
        public int DefaultDeviationResolutionDays { get; set; } = 30;

        [Display(Name = "Default Complaint Resolution (days)")]
        [Range(1, 365)]
        public int DefaultComplaintResolutionDays { get; set; } = 30;

        [Display(Name = "Critical Complaint Resolution (days)")]
        [Range(1, 90)]
        public int CriticalComplaintResolutionDays { get; set; } = 7;

        // ── Adverse event reporting deadlines (calendar days after Day 0) ──
        // Set to the rules of the authority the site reports to; the defaults are 15 and 7 days.
        [Display(Name = "Serious Adverse Event Reporting Deadline (days)")]
        [Range(1, 90)]
        public int SeriousAEReportingDays { get; set; } = 15;

        [Display(Name = "Fatal / Life-Threatening Adverse Event Reporting Deadline (days)")]
        [Range(1, 90)]
        public int FatalAEReportingDays { get; set; } = 7;

        // ── Interface language ────────────────────────────────────────────
        // The language every screen is shown in, for every user (installed languages: appsettings
        // "Localization:Languages"). Users may pick their own only when AllowUserLanguageChoice is on.
        // Changes are audited like every other setting. Stored records never change language.
        [Display(Name = "Site Language")]
        [MaxLength(10)]
        public string SiteLanguage { get; set; } = "en";

        [Display(Name = "Let Users Choose Their Language")]
        public bool AllowUserLanguageChoice { get; set; } = false;

        // When this installation started keeping fixed copies of issued documents (IssuedRecordCopy).
        // Documents issued before this moment are fixed once, in English, as "frozen on upgrade";
        // anything issued after it is issued in the site language. Set once by the start-up back-fill.
        public DateTime? IssuedCopiesSince { get; set; }

        // ── Security Policy ───────────────────────────────────────────────
        // Four-eyes rule: a review, acceptance, approval, closure or certification must be signed by someone
        // who did not do the work being reviewed (rules: Resources/Workflow/workflow-rules.json). On by default;
        // a very small site may turn it off. Changes are audited like every other setting.
        [Display(Name = "Enforce Four-Eyes Rule")]
        public bool EnforceFourEyes { get; set; } = true;

        // The same rule for pharmacovigilance (adverse-event approval, signal decision, PSUR submission), with its own
        // switch so a site with a one-person PV function can turn it off there while Quality keeps it on.
        [Display(Name = "Enforce Four-Eyes Rule in Pharmacovigilance")]
        public bool EnforceFourEyesPV { get; set; } = true;

        [Display(Name = "Password Expiry (days)")]
        [Range(0, 365)]
        public int PasswordExpiryDays { get; set; } = 90;   // 0 = disabled

        [Display(Name = "Password History Count")]
        [Range(0, 24)]
        public int PasswordHistoryCount { get; set; } = 5;  // 0 = disabled

        [Display(Name = "Idle Session Timeout (minutes)")]
        [Range(0, 480)]
        public int IdleTimeoutMinutes { get; set; } = 15;   // 0 = disabled

        // ── Email Configuration ────────────────────────────────────────────
        [Display(Name = "SMTP Host")]
        [MaxLength(200)]
        public string? SmtpHost { get; set; }

        [Display(Name = "SMTP Port")]
        [Range(1, 65535)]
        public int SmtpPort { get; set; } = 587;

        [Display(Name = "SMTP Username")]
        [MaxLength(200)]
        public string? SmtpUsername { get; set; }

        [Display(Name = "SMTP Password")]
        [MaxLength(500)]
        public string? SmtpPassword { get; set; }

        [Display(Name = "From Address")]
        [MaxLength(200)]
        [EmailAddress]
        public string? EmailFromAddress { get; set; }

        [Display(Name = "From Name")]
        [MaxLength(200)]
        public string? EmailFromName { get; set; }

        /// <summary>The address people use to open MintQMS (e.g. https://qms.example.com), for links in e-mails.</summary>
        [Display(Name = "Site Web Address")]
        [MaxLength(300)]
        public string? SiteWebAddress { get; set; }

        /// <summary>E-mail people when a task is assigned to them. Off until SMTP is set up and tested.</summary>
        [Display(Name = "Send Assignment E-mails")]
        public bool SendAssignmentEmails { get; set; }

        // ── Gap 13: Data Retention Periods ────────────────────────────────────
        [Display(Name = "Retention Hold Cooldown (days)")]
        [Range(1, 365)]
        public int RetentionHoldCooldownDays { get; set; } = 30;

        [Display(Name = "CAPA Retention (years)")]
        [Range(1, 50)]
        public int CapaRetentionYears { get; set; } = 5;

        [Display(Name = "Deviation Retention (years)")]
        [Range(1, 50)]
        public int DeviationRetentionYears { get; set; } = 5;

        [Display(Name = "Change Retention (years)")]
        [Range(1, 50)]
        public int ChangeRetentionYears { get; set; } = 5;

        [Display(Name = "Complaint Retention (years)")]
        [Range(1, 50)]
        public int ComplaintRetentionYears { get; set; } = 5;

        [Display(Name = "Risk Retention (years)")]
        [Range(1, 50)]
        public int RiskRetentionYears { get; set; } = 5;

        [Display(Name = "Audit Retention (years)")]
        [Range(1, 50)]
        public int AuditRetentionYears { get; set; } = 5;

        [Display(Name = "Maintenance Retention (years)")]
        [Range(1, 50)]
        public int MaintenanceRetentionYears { get; set; } = 5;

        [Display(Name = "Training Retention (years)")]
        [Range(1, 50)]
        public int TrainingRetentionYears { get; set; } = 5;

        [Display(Name = "Document Retention (years)")]
        [Range(1, 50)]
        public int DocumentRetentionYears { get; set; } = 5;

        [Display(Name = "Document Periodic Review Period (months)")]
        [Range(1, 120)]
        public int DocumentReviewPeriodMonths { get; set; } = 24;

        [Display(Name = "Regulatory Application Retention (years)")]
        [Range(1, 50)]
        public int RIRetentionYears { get; set; } = 10;

        [Display(Name = "Licence/Certification Retention (years)")]
        [Range(1, 50)]
        public int LCRetentionYears { get; set; } = 10;
    }
}
