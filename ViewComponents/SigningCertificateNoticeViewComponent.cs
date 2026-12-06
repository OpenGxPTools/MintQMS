using Microsoft.AspNetCore.Mvc;
using OpenQMS.Authorization;
using OpenQMS.Services;

namespace OpenQMS.ViewComponents
{
    /// <summary>Home: tells Administrators when approved documents cannot be signed (or the certificate expires soon).</summary>
    public class SigningCertificateNoticeViewComponent : ViewComponent
    {
        private readonly SigningCertificate _signing;
        public SigningCertificateNoticeViewComponent(SigningCertificate signing) => _signing = signing;

        public IViewComponentResult Invoke()
        {
            if (!HttpContext.User.IsInRole(Constants.AdministratorsRole)) return Content(string.Empty);
            var s = _signing.Current;
            return s.State == SigningCertificate.State.Ready ? Content(string.Empty) : View(s);
        }
    }
}
