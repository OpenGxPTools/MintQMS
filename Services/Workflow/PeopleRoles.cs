using Microsoft.EntityFrameworkCore;
using OpenQMS.Data;

namespace OpenQMS.Services.Workflow
{
    /// <summary>Each person's role names, for showing beside their name where people are picked or listed.</summary>
    public static class PeopleRoles
    {
        public static async Task<Dictionary<int, List<string>>> OfAllAsync(ApplicationDbContext db) =>
            (await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id select new { ur.UserId, r.Name }).ToListAsync())
            .GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.Select(x => x.Name!).OrderBy(n => n).ToList());
    }
}
