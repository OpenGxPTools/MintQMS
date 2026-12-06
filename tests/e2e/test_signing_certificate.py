#!/usr/bin/env python3
"""Document-signing certificate (cert.pfx + CertPassword), checked when MintQMS starts.

Without a working certificate (no CertPassword, wrong password, no cert.pfx, expired) the "not working" side is checked: the Administrator sees a
red bar on Home and a status card in Settings; other people see no bar; approving a PDF document is refused with a
plain message and nothing changes; a non-PDF document is still approved (nothing to sign). With a working
certificate the other side is checked: no bar, Settings says OK, a PDF is approved and signed.
"""
import sys, uuid
from bs4 import BeautifulSoup
from e2e_lib import *

CERT_OK = os.environ.get("E2E_CERT_OK") == "1"
PFX = "sc" + uuid.uuid4().hex[:6]
QM, QM2 = f"{PFX}.qm@e2e.local", f"{PFX}.qm2@e2e.local"
ensure_user(QM, ["QualityManager"], "Sig", "Manager")
ensure_user(QM2, ["QualityManager"], "Sig", "Second")
ensure_user(PURE_ADMIN, ["Administrator"], "Pure", "Admin")
admin, qm = login(PURE_ADMIN), login(QM)

home_admin = get(admin, "/").text
home_qm = get(qm, "/").text
settings = get(admin, "/Settings").text
if "E2E_CERT_OK" not in os.environ:      # not told: find out from the Settings card which side to check
    card = settings.split('id="signingCertificateStatus"')[0][-160:]
    CERT_OK = "border-success" in card
    print("certificate in place:", CERT_OK)
if CERT_OK:
    check("certificate works: no bar for the Administrator", 'id="signingCertificateNotice"' not in home_admin)
    check("certificate works: Settings card says it can be used",
          'id="signingCertificateStatus"' in settings and shows(settings, "The signing certificate for approved documents is in place and can be used."))
else:
    check("no certificate password: red bar on the Administrator's Home",
          'id="signingCertificateNotice"' in home_admin and "alert-danger" in home_admin.split('id="signingCertificateNotice"')[0][-80:]
          and shows(home_admin, "MintQMS cannot sign approved documents: the password of the signing certificate (CertPassword) is not set. Approving PDF documents will fail until it is set. See the setup guide, sections 3.3 and 3.4."))
    check("no certificate password: Settings card says so", 'id="signingCertificateStatus"' in settings and "border-danger" in settings.split('id="signingCertificateStatus"')[0][-120:])
check("no bar for a Quality Manager (only the Administrator can fix it)", 'id="signingCertificateNotice"' not in home_qm)


def pdf(text):
    body = f"BT /F1 18 Tf 72 720 Td ({text}) Tj ET".encode()
    objs = [b"<< /Type /Catalog /Pages 2 0 R >>", b"<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            b"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            b"<< /Length %d >>\nstream\n" % len(body) + body + b"\nendstream", b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"]
    out, offs = b"%PDF-1.4\n", []
    for i, o in enumerate(objs, 1):
        offs.append(len(out)); out += b"%d 0 obj\n" % i + o + b"\nendobj\n"
    x = len(out)
    out += b"xref\n0 %d\n0000000000 65535 f \n" % (len(objs) + 1) + b"".join(b"%010d 00000 n \n" % o for o in offs)
    out += b"trailer\n<< /Size %d /Root 1 0 R >>\nstartxref\n%d\n%%%%EOF\n" % (len(objs) + 1, x)
    return out


def doc(ext, content):
    did = f"{PFX}-{ext}"
    exec_sql("""insert into AppDocument (DocumentId, Title, Description, Version, FileType, FileExtension, AuthoredBy, AuthoredOn,
                IsLocked, IsDeleted, Status, TrainingRequired, PeriodicReviewRequired, IsExternal, RetentionExtended, Content)
                values (?,?,'e2e',0.01,?,?,?,datetime('now'),0,0,4,0,0,0,0,?)""",
             (did, f"{PFX} {ext}", "application/pdf" if ext == ".pdf" else "text/plain", ext, QM2, content))
    return q1("select Id from AppDocument where DocumentId=?", (did,))["Id"]


def approve(d):
    return post_form(qm, f"/AppDocuments/Approve/{d}", f"/AppDocuments/Approve/{d}", {"InputEmail": QM, "InputPassword": PW})


d_pdf = doc(".pdf", pdf("signing test"))
r = approve(d_pdf)
row = q1("select Status, length(Content) n from AppDocument where Id=?", (d_pdf,))
if CERT_OK:
    check("certificate works: PDF approved and signed (file grew)", row["Status"] in (1, 5) and row["n"] > 1000, dict(row))
else:
    check("no certificate: PDF approval refused, document unchanged (still Under Review)", row["Status"] == 4, dict(row))
    check("no certificate: plain message for the approver",
          shows(r.text, "This document cannot be approved now: MintQMS's document-signing certificate is not set up correctly. Nothing has been changed. Please tell your Administrator."),
          BeautifulSoup(r.text, "html.parser").select_one(".alert-danger"))
    check("no certificate: no technical wording shown", "user-secrets" not in r.text)
    check("no certificate: the form still posts to this document", f'action="/AppDocuments/Approve/{d_pdf}"' in r.text)

d_txt = doc(".txt", b"plain text")
approve(d_txt)
check("a document that is not a PDF is approved either way (nothing to sign)",
      q1("select Status from AppDocument where Id=?", (d_txt,))["Status"] in (1, 5))

sys.exit(summary())
