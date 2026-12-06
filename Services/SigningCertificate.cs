using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace OpenQMS.Services
{
    /// <summary>
    /// The certificate that signs approved PDF documents (cert.pfx in the program folder, password in the
    /// CertPassword setting). It is set up once per installation. Checked when MintQMS starts and again
    /// whenever the status is asked for (at most once a minute), so a missing file, a missing or wrong
    /// password, or an expired certificate is reported to the Administrator straight away, not at the
    /// first document approval.
    /// </summary>
    public class SigningCertificate
    {
        public enum State { Ready, ExpiresSoon, NoFile, NoPassword, WrongPassword, Expired }

        public record Status(State State, DateTime? ExpiresOn)
        {
            /// <summary>Documents can be signed (also while the certificate expires soon).</summary>
            public bool CanSign => State is State.Ready or State.ExpiresSoon;
        }

        public const int WarnDays = 60;
        public static string FilePath => Path.Combine(Directory.GetCurrentDirectory(), "cert.pfx");

        private readonly IConfiguration _configuration;
        private readonly object _gate = new();
        private Status? _last;
        private DateTime _checkedAt;

        public SigningCertificate(IConfiguration configuration) => _configuration = configuration;

        public Status Current
        {
            get
            {
                lock (_gate)
                {
                    if (_last == null || DateTime.UtcNow - _checkedAt > TimeSpan.FromMinutes(1))
                    {
                        _last = Check();
                        _checkedAt = DateTime.UtcNow;
                    }
                    return _last;
                }
            }
        }

        private Status Check()
        {
            if (!File.Exists(FilePath)) return new Status(State.NoFile, null);
            var password = _configuration["CertPassword"];
            if (string.IsNullOrEmpty(password)) return new Status(State.NoPassword, null);
            try
            {
                using var cert = X509CertificateLoader.LoadPkcs12FromFile(FilePath, password);
                var expires = cert.NotAfter.ToUniversalTime();
                if (expires <= DateTime.UtcNow) return new Status(State.Expired, expires);
                if (expires <= DateTime.UtcNow.AddDays(WarnDays)) return new Status(State.ExpiresSoon, expires);
                return new Status(State.Ready, expires);
            }
            catch (CryptographicException)
            {
                return new Status(State.WrongPassword, null);
            }
        }

        /// <summary>The plain-words explanation for the Administrator (English key, translated on screen).</summary>
        public static string AdminText(State s) => s switch
        {
            State.NoFile => "MintQMS cannot sign approved documents: the signing certificate (cert.pfx) is missing from the program folder. Approving PDF documents will fail until it is put back. See the setup guide, section 3.4.",
            State.NoPassword => "MintQMS cannot sign approved documents: the password of the signing certificate (CertPassword) is not set. Approving PDF documents will fail until it is set. See the setup guide, sections 3.3 and 3.4.",
            State.WrongPassword => "MintQMS cannot sign approved documents: the signing certificate cannot be opened with the password set in CertPassword (wrong password or damaged file). Approving PDF documents will fail until this is corrected. See the setup guide, section 3.4.",
            State.Expired => "MintQMS cannot sign approved documents: the signing certificate has expired. Approving PDF documents will fail until it is replaced. See the setup guide, section 3.4.",
            State.ExpiresSoon => "The signing certificate for approved documents expires soon. Replace it before then, or approving PDF documents will stop working. See the setup guide, section 3.4.",
            _ => "The signing certificate for approved documents is in place and can be used.",
        };

        /// <summary>What an approver sees when signing is not possible.</summary>
        public const string ApproverText =
            "This document cannot be approved now: MintQMS's document-signing certificate is not set up correctly. Nothing has been changed. Please tell your Administrator.";
    }
}
