using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using OpenQMS.Authorization;

namespace OpenQMS.TagHelpers
{
    /// <summary>
    /// GMP screen principle "show only what the person may do": a link (&lt;a asp-action&gt;) or a form that sends a
    /// change (&lt;form asp-action method="post"&gt;) is drawn only if the server would accept it from this user. It
    /// applies the same rules as the server: the [Authorize(Roles=…)] attributes on the target action and its
    /// controller, the Read Only write block (ReadOnlyActionFilter) and the Administrator's no-GMP-work rule
    /// (AdministratorNoGmpWorkFilter). Role checks made inside an action's code are not seen here — those keep
    /// their own conditions in the view. Links: always checked (opt out with mint-always-show). Forms: only those
    /// marked mint-only-if-allowed, because a form can wrap a whole page that others may still read (e.g. Settings).
    /// </summary>
    [HtmlTargetElement("a", Attributes = "asp-action")]
    [HtmlTargetElement("form", Attributes = "asp-action,mint-only-if-allowed")]   // forms: opt-in (a form may wrap a whole page)
    public class AuthorizedLinkTagHelper : TagHelper
    {
        private readonly IActionDescriptorCollectionProvider _actions;
        private static readonly ConcurrentDictionary<(string, string, bool), ControllerActionDescriptor?> Cache = new();

        public AuthorizedLinkTagHelper(IActionDescriptorCollectionProvider actions) => _actions = actions;

        public override int Order => 1000;   // after the anchor / form tag helpers

        [HtmlAttributeName("asp-controller")] public string? Controller { get; set; }
        [HtmlAttributeName("asp-action")] public string? Action { get; set; }
        [HtmlAttributeName("asp-area")] public string? Area { get; set; }
        [HtmlAttributeName("mint-always-show")] public bool AlwaysShow { get; set; }
        [HtmlAttributeName("mint-only-if-allowed")] public bool OnlyIfAllowed { get; set; }

        [ViewContext, HtmlAttributeNotBound] public ViewContext ViewContext { get; set; } = default!;

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            if (AlwaysShow || string.IsNullOrEmpty(Action) || !string.IsNullOrEmpty(Area)) return;
            var user = ViewContext.HttpContext.User;
            if (user?.Identity?.IsAuthenticated != true) return;
            var controller = Controller ?? ViewContext.RouteData.Values["controller"]?.ToString();
            if (string.IsNullOrEmpty(controller)) return;

            var isForm = output.TagName == "form";
            if (isForm)
            {
                var method = context.AllAttributes.TryGetAttribute("method", out var m) ? m.Value?.ToString() : "post";
                if (!string.Equals(method, "post", StringComparison.OrdinalIgnoreCase)) return;   // filters, searches
            }

            var ad = Cache.GetOrAdd((controller.ToLowerInvariant(), Action.ToLowerInvariant(), isForm), _ => Find(controller, Action, isForm));
            if (ad == null) return;   // unknown or ambiguous target: show
            if (Allowed(user, ad, isForm)) return;
            // A link that labels data (a record number, a title) to a page the person cannot open keeps its text and
            // loses the link — hiding it would leave a blank. Buttons, menu items and links to actions are removed.
            var cls = context.AllAttributes.TryGetAttribute("class", out var c) ? c.Value?.ToString() ?? "" : "";
            var navigation = ad.ActionName is "Details";   // a record link (its number stays as text); page links are removed
            if (!isForm && navigation && !cls.Contains("btn") && !cls.Contains("dropdown-item") && !cls.Contains("nav-link"))
            {
                output.TagName = null;   // render the inner content only
                output.Attributes.Clear();
                return;
            }
            output.SuppressOutput();
        }

        private static bool Allowed(System.Security.Claims.ClaimsPrincipal user, ControllerActionDescriptor ad, bool isWrite)
        {
            var meta = ad.EndpointMetadata;
            if (meta.OfType<IAllowAnonymous>().Any()) return true;
            foreach (var a in meta.OfType<AuthorizeAttribute>().Where(a => !string.IsNullOrWhiteSpace(a.Roles)))
                if (!a.Roles!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Any(user.IsInRole))
                    return false;
            if (AdministratorNoGmpWorkFilter.Refuses(user, ad, isWrite)) return false;
            var isFormPage = ad.ActionName.Equals("Create", StringComparison.OrdinalIgnoreCase)
                             || ad.ActionName.Equals("Edit", StringComparison.OrdinalIgnoreCase);
            if ((isWrite || isFormPage) && user.IsInRole(Constants.ReadOnlyRole)
                && !meta.OfType<AllowForReadOnlyAttribute>().Any())
                return false;   // Read Only users cannot save anything (ReadOnlyActionFilter)
            return true;
        }

        /// <summary>The single action a link (GET) or a post form (POST) reaches, or null when unknown/ambiguous.</summary>
        private ControllerActionDescriptor? Find(string controller, string action, bool post)
        {
            var verb = post ? "POST" : "GET";
            var candidates = _actions.ActionDescriptors.Items.OfType<ControllerActionDescriptor>()
                .Where(a => a.ControllerName.Equals(controller, StringComparison.OrdinalIgnoreCase)
                         && a.ActionName.Equals(action, StringComparison.OrdinalIgnoreCase))
                .Where(a => a.ActionConstraints?.OfType<HttpMethodActionConstraint>().All(c => c.HttpMethods.Contains(verb)) ?? true)
                .ToList();
            return candidates.Count == 1 ? candidates[0] : null;
        }
    }
}
