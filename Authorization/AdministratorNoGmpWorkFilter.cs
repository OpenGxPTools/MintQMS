using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace OpenQMS.Authorization
{
    /// <summary>
    /// The Administrator is a technical role (1.4.0): it does no GMP work. For a person who holds ONLY the
    /// Administrator role this filter refuses every change (POST/PUT/DELETE/PATCH) and every Create/Edit form, except:
    /// its technical areas (users, roles, settings, release-certificate statements, data disposal), Delete and
    /// administrative Reopen (done only at the Quality Manager's written request), exports, its own trainings
    /// (acknowledging reading, uploading its own evidence — the action checks the record is its own), and display
    /// preferences. A person who also holds a GMP role does GMP work through that role. This backs up the role rules on
    /// each action, as ReadOnlyActionFilter does for the Read Only role.
    /// </summary>
    public class AdministratorNoGmpWorkFilter : IActionFilter
    {
        static readonly HashSet<string> TechnicalControllers = new(StringComparer.OrdinalIgnoreCase)
            { "AppUsers", "AppRoles", "LoginAudit", "Settings", "ReleaseCertSettings", "Disposal", "Language", "Home", "Reports" };

        static readonly HashSet<string> AllowedActions = new(StringComparer.OrdinalIgnoreCase)
            { "Delete", "DeleteConfirmed", "AdminReopen" };

        /// <summary>The Administrator's own technical areas (used also to decide which links it is offered).</summary>
        public static bool IsTechnicalController(string controller) => TechnicalControllers.Contains(controller);

        public void OnActionExecuting(ActionExecutingContext context)
        {
            if (context.ActionDescriptor is not ControllerActionDescriptor ad) return;
            var method = context.HttpContext.Request.Method;
            var isWrite = HttpMethods.IsPost(method) || HttpMethods.IsPut(method)
                          || HttpMethods.IsDelete(method) || HttpMethods.IsPatch(method);
            if (Refuses(context.HttpContext.User, ad, isWrite)) context.Result = new ForbidResult();
        }

        /// <summary>True when this filter refuses the action for the user (also used to decide what screens offer).</summary>
        public static bool Refuses(System.Security.Claims.ClaimsPrincipal user, ControllerActionDescriptor ad, bool isWrite)
        {
            if (!user.IsInRole(Constants.AdministratorsRole) || GmpRoles.DoesGmpWork(user)) return false;
            var isForm = ad.ActionName.Equals("Create", StringComparison.OrdinalIgnoreCase)
                         || ad.ActionName.Equals("Edit", StringComparison.OrdinalIgnoreCase);
            if (!isWrite && !isForm) return false;
            if (TechnicalControllers.Contains(ad.ControllerName)) return false;
            if (AllowedActions.Contains(ad.ActionName)) return false;
            if (ad.ActionName.StartsWith("Export", StringComparison.OrdinalIgnoreCase)) return false;
            if (ad.EndpointMetadata.OfType<AllowForReadOnlyAttribute>().Any()) return false;   // display preferences
            if (ad.ControllerName.Equals("Trainings", StringComparison.OrdinalIgnoreCase)
                && (ad.ActionName is "AcknowledgeReading" or "UploadAttachment")) return false;   // its own trainings
            return true;
        }

        public void OnActionExecuted(ActionExecutedContext context) { }
    }
}
