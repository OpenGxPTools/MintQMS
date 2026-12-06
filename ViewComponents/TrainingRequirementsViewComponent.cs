using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenQMS.Data;
using OpenQMS.Models;
using OpenQMS.Services.Trainings;

namespace OpenQMS.ViewComponents
{
    /// <summary>
    /// The "Training Requirements" box on a document's page: the role → training type table (draft lines or the
    /// lines in force), the change waiting for approval with its sign buttons, and the history of changes.
    /// Usage: <c>@await Component.InvokeAsync("TrainingRequirements", new { document = Model })</c>
    /// </summary>
    public class TrainingRequirementsViewComponent : ViewComponent
    {
        private readonly ApplicationDbContext _db;
        private readonly TrainingRequirementService _svc;
        private readonly UserManager<AppUser> _users;

        public TrainingRequirementsViewComponent(ApplicationDbContext db, TrainingRequirementService svc, UserManager<AppUser> users)
        {
            _db = db;
            _svc = svc;
            _users = users;
        }

        public sealed class Model
        {
            public AppDocument Document { get; init; } = default!;
            public List<TrainingRoleRequirement> Lines { get; init; } = new();
            public TrainingRequirementChange? Pending { get; init; }
            public List<RequirementLine> PendingLines { get; init; } = new();
            public List<TrainingRequirementChange> Past { get; init; } = new();
            public bool MayEdit { get; init; }
            public bool MayDecide { get; init; }
            public bool MayWithdraw { get; init; }
        }

        public async Task<IViewComponentResult> InvokeAsync(AppDocument document)
        {
            var user = HttpContext.User;
            var me = await _users.GetUserAsync(user);
            var pending = await _svc.PendingChangeAsync(document.Id);
            var approver = user.IsInRole(OpenQMS.Authorization.Constants.QualityManagerRole)
                           || user.IsInRole(OpenQMS.Authorization.Constants.AuthorisedPersonRole);
            return View(new Model
            {
                Document = document,
                Lines = await _svc.LinesAsync(document),
                Pending = pending,
                PendingLines = pending == null ? new() : TrainingRequirementService.Parse(pending.ProposedJson),
                Past = await _db.TrainingRequirementChange.Include(c => c.PreparedBy).Include(c => c.DecidedBy)
                    .Where(c => c.AppDocumentId == document.Id && c.Status != TrainingRequirementChangeStatus.Pending)
                    .OrderByDescending(c => c.Id).ToListAsync(),
                MayEdit = pending == null && TrainingRequirementService.MayEdit(user, me?.UserName, document),
                MayDecide = pending != null && approver,
                MayWithdraw = pending != null && (approver || pending.PreparedById == me?.Id)
            });
        }
    }
}
