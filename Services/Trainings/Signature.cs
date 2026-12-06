using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using OpenQMS.Models;

namespace OpenQMS.Services.Trainings
{
    /// <summary>Electronic signature check used by the training-requirement and proposal actions.</summary>
    public static class Signature
    {
        /// <summary>The signed-in user when the e-mail is theirs and the password is right; otherwise null.</summary>
        public static async Task<AppUser?> VerifyAsync(this Controller c, string? email, string? password)
        {
            var users = c.HttpContext.RequestServices.GetRequiredService<UserManager<AppUser>>();
            var hasher = c.HttpContext.RequestServices.GetRequiredService<IPasswordHasher<AppUser>>();
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password)) return null;
            var signer = await users.FindByEmailAsync(email);
            var me = await users.GetUserAsync(c.User);
            if (signer == null || me == null || signer.Id != me.Id) return null;
            return hasher.VerifyHashedPassword(signer, signer.PasswordHash ?? string.Empty, password) == PasswordVerificationResult.Success
                ? signer : null;
        }
    }
}
