using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenQMS.Authorization;
using OpenQMS.Data;
using OpenQMS.Models;
using OpenQMS.Services.Trainings;

namespace OpenQMS.ViewComponents
{
    /// <summary>Home: how many proposed trainings and training requirement changes wait for a decision (Quality Managers, Authorised Persons, Trainers).</summary>
    public class TrainingProposalsNoticeViewComponent : ViewComponent
    {
        private readonly ApplicationDbContext _db;
        private readonly TrainingRequirementService _svc;

        public TrainingProposalsNoticeViewComponent(ApplicationDbContext db, TrainingRequirementService svc)
        {
            _db = db;
            _svc = svc;
        }

        private static DateTime _lastSync = DateTime.MinValue;

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var u = HttpContext.User;
            if (!(u.IsInRole(Constants.QualityManagerRole) || u.IsInRole(Constants.AuthorisedPersonRole) || u.IsInRole(Constants.TrainerRole)))
                return Content(string.Empty);
            // The events that change proposals (approval, requirement change, role change, deactivation) and opening
            // "Trainings to confirm" run the check themselves; Home is only a safety net, at most every 10 minutes —
            // the full check over every document and person must not run on each Home visit.
            if (DateTime.UtcNow - _lastSync > TimeSpan.FromMinutes(10))
            {
                _lastSync = DateTime.UtcNow;
                await _svc.SyncProposalsAsync(u.Identity?.Name ?? "System");
            }
            var n = await _db.TrainingProposal.CountAsync(p => p.Status == TrainingProposalStatus.Proposed);
            var changes = (await _svc.PendingChangesAsync()).Count;
            return n == 0 && changes == 0 ? Content(string.Empty) : View((Proposals: n, Changes: changes));
        }
    }
}
