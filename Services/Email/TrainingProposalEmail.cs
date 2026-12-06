using System.Globalization;
using System.Net;
using OpenQMS.Models;
using OpenQMS.Services.Workflow;
using static OpenQMS.Localization.RecordText;

namespace OpenQMS.Services.Email
{
    /// <summary>
    /// The e-mail telling a Quality Manager or Authorised Person that MintQMS proposed new trainings, in the SITE language.
    /// It gives only how many and a link to Training → Trainings to confirm: no names, documents or other content.
    /// Sent only when assignment e-mails are on (System Settings), once per batch of new proposals.
    /// </summary>
    public static class TrainingProposalEmail
    {
        public static EmailOutboxMessage Compose(AppUser to, int count, SystemSettings settings)
        {
            var previous = CultureInfo.CurrentUICulture;
            CultureInfo.CurrentUICulture = new CultureInfo(string.IsNullOrWhiteSpace(settings.SiteLanguage) ? "en" : settings.SiteLanguage);
            try
            {
                string E(string? s) => WebUtility.HtmlEncode(s ?? "");
                var link = string.IsNullOrWhiteSpace(settings.SiteWebAddress)
                    ? null : $"{settings.SiteWebAddress.TrimEnd('/')}/TrainingProposals";
                var subject = R("MintQMS: {0} new training(s) to confirm", count);
                var body =
                    $"<p>{E(TaskAssignmentService.DisplayName(to))},</p>" +
                    $"<p>{E(R("MintQMS has proposed {0} new training(s) from the documents' training requirements. They start only when a Quality Manager or Authorised Person confirms them.", count))}</p>" +
                    (link != null
                        ? $"<p><a href=\"{E(link)}\">{E(R("Open Trainings to confirm"))}</a> — {E(link)}</p>"
                        : $"<p>{E(R("Sign in to MintQMS and open Training → Trainings to confirm."))}</p>") +
                    $"<p style=\"color:#666;font-size:small\">{E(R("This message contains no record content; sign in to see it. Please do not reply."))}</p>";
                return new EmailOutboxMessage
                {
                    ToAddress = to.Email!,
                    Subject = subject.Length > 300 ? subject[..300] : subject,
                    HtmlBody = body,
                    Kind = "TrainingProposed",
                    Module = "Trainings",
                    CreatedOn = DateTime.UtcNow,
                    NextAttemptOn = DateTime.UtcNow,
                };
            }
            finally
            {
                CultureInfo.CurrentUICulture = previous;
            }
        }
    }
}
