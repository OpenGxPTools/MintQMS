using System.Security.Claims;

namespace OpenQMS.Authorization
{
    /// <summary>
    /// The Administrator is a technical role: it runs the system (users, roles, settings) and reads, but does no GMP
    /// work — no creating, editing, submitting or deciding on GMP records (1.4.0). It keeps only Delete, Reopen and
    /// disposal, done at the Quality Manager's written request. A person who also holds a GMP role does GMP work
    /// through that role.
    /// </summary>
    public static class GmpRoles
    {
        /// <summary>True when the user holds at least one role other than Administrator (ReadOnly is blocked from
        /// writing separately, by ReadOnlyActionFilter).</summary>
        public static bool DoesGmpWork(ClaimsPrincipal user) =>
            user?.Identity?.IsAuthenticated == true
            && user.Claims.Any(c => c.Type == ClaimTypes.Role && c.Value != Constants.AdministratorsRole);

        /// <summary>True when the user holds a role other than Read Only (and other than Administrator) — someone who
        /// may change records.</summary>
        public static bool DoesGmpWorkBeyondReadOnly(ClaimsPrincipal user) =>
            user?.Identity?.IsAuthenticated == true
            && user.Claims.Any(c => c.Type == ClaimTypes.Role && c.Value != Constants.AdministratorsRole && c.Value != Constants.ReadOnlyRole);
    }
}
