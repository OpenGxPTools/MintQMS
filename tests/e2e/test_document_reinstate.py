#!/usr/bin/env python3
"""Reinstating a withdrawn document (1.6.0): a Quality Manager or Authorised Person brings a document that was made
obsolete by hand (not replaced by a newer version) back as a NEW draft version under the same number, from its latest
approved version — reason and electronic signature, then the normal review and approval; the obsolete version stays
obsolete. Never from a superseded version, never twice in parallel, never from unapproved text. Withdrawing a
document retires a rejected revision left waiting for rework (it could otherwise bring the document back without a
signed reinstatement); such a revision of an already withdrawn document cannot be edited."""
import sys, uuid
from bs4 import BeautifulSoup
from e2e_lib import *

P = "ri" + uuid.uuid4().hex[:5]
QM, QM2, QU, AP = (f"{P}.{n}@e2e.local" for n in ("qm", "qm2", "qu", "ap"))
ids = {QM: ensure_user(QM, ["QualityManager"], "Rita", "Manager"), QM2: ensure_user(QM2, ["QualityManager"], "Rex", "Manager"),
       QU: ensure_user(QU, ["QualityUser"], "Quin", "User"), AP: ensure_user(AP, ["AuthorisedPerson"], "Ada", "Person")}
exec_sql("update SystemSettings set EnforceFourEyes=0")
qm = login(QM)


def version(number, v, status, training=0, generated_from=None, locked=0, approved=None):
    approved = status in (1, 3, 5) if approved is None else approved
    exec_sql("""insert into AppDocument (DocumentId, Title, Description, Version, FileType, FileExtension, AuthoredBy, AuthoredOn,
                IsLocked, IsDeleted, Status, TrainingRequired, PeriodicReviewRequired, IsExternal, RetentionExtended, Content,
                Category, DocType, GeneratedFrom, ApprovedBy, ApprovedOn, IssuedOn)
                values (?,?,'e2e',?,'text/plain','.txt',?,datetime('now'),?,0,?,?,0,0,0,?,0,2,?,?,?,?)""",
             (number, f"{P} {number}", v, QM2, locked, status, training, f"text of {number} v{v}".encode(),
              str(generated_from) if generated_from else None,
              QM2 if approved else None, *(["2026-01-01"] * 2 if approved else [None, None])))
    return q1("select Id from AppDocument where DocumentId=? and Version=?", (number, v))["Id"]


status = lambda d: q1("select Status from AppDocument where Id=?", (d,))["Status"]
row = lambda d: q1("select * from AppDocument where Id=?", (d,))


def has_button(s, d):
    return BeautifulSoup(get(s, f"/AppDocuments/Details/{d}").text, "html.parser").select_one("#reinstateBtn") is not None


def obsolete(d, who=QM):
    return post_form(login(who) if who != QM else qm, f"/AppDocuments/ObsoleteDocument/{d}", f"/AppDocuments/Details/{d}",
                     {"id": d, "InputEmail": who, "InputPassword": PW, "ObsoleteReason": "e2e withdrawn"})


def reinstate(d, who=QM, reason="needed again for the new line", pw=None):
    s = qm if who == QM else login(who)
    return post_form(s, f"/AppDocuments/ReinstateDocument/{d}", f"/AppDocuments/Details/{d}",
                     {"id": d, "InputEmail": who, "InputPassword": pw or PW, "ReinstateReason": reason})


def drafts(number):
    return q("select * from AppDocument where DocumentId=? and IsDeleted=0 and Status=0", (number,))


def denied(r):
    return r.status_code == 403 or (r.status_code in (301, 302) and "AccessDenied" in r.headers.get("Location", ""))


# ── A: v1 superseded by v2, v2 withdrawn by hand (training requirement in force) ──
nA = f"{P}-A"
a1 = version(nA, 1.0, 3, locked=1)                                  # superseded
a2 = version(nA, 2.0, 5, training=1, generated_from=a1)             # Effective
exec_sql("insert into TrainingRoleRequirement (AppDocumentId, RoleName, TrainingType, InForceFrom, CreatedOn, CreatedBy) values (?, 'OperationsUser', 2, datetime('now','-5 day'), datetime('now'), ?)", (a2, QM))
check("an Effective document shows no Reinstate", not has_button(qm, a2))
obsolete(a2)
check("withdrawn: v2 Obsolete", status(a2) == 3)
check("withdrawn latest version: Reinstate offered to a Quality Manager", has_button(qm, a2))
check("…and to an Authorised Person", has_button(login(AP), a2))
check("…not to a Quality User", not has_button(login(QU), a2))
check("a superseded older version (v1) never offers Reinstate", not has_button(qm, a1))

r = reinstate(a1)
check("reinstating the superseded v1 is refused", not drafts(nA), r.status_code)
check("a Quality User may not reinstate", denied(reinstate(a2, QU)) and not drafts(nA))
check("the Administrator may not reinstate (no GMP work)", denied(reinstate(a2, PURE_ADMIN)) and not drafts(nA))
reinstate(a2, reason="   ")
check("a reason is required", not drafts(nA))
reinstate(a2, pw="wrong-password")
check("a wrong signature is refused", not drafts(nA))

r = reinstate(a2)
d = drafts(nA)
check("reinstated: one new draft under the same number", len(d) == 1, [x["Version"] for x in d])
new = d[0] if d else {}
check("…version after every earlier one (2.01), based on v2", d and abs(float(new["Version"]) - 2.01) < 1e-9
      and new["GeneratedFrom"] == str(a2), d and (new["Version"], new["GeneratedFrom"]))
check("…the person who reinstated is the author; reason recorded", d and new["AuthoredBy"] == QM
      and "needed again for the new line" in (new["ReasonForChange"] or ""))
check("…content copied from v2", d and bytes(new["Content"]) == bytes(row(a2)["Content"]))
check("…training requirements of v2 copied as draft lines",
      d and q1("select count(*) n from TrainingRoleRequirement where AppDocumentId=? and InForceFrom is null and RoleName='OperationsUser'", (new["Id"],))["n"] == 1)
check("v2 stays Obsolete and locked", status(a2) == 3 and row(a2)["IsLocked"] == 1)
check("audit: 'Reinstatement Started' on v2 with the reason",
      q1("select 1 from DocumentAuditLog where AppDocumentId=? and Action='Reinstatement Started' and Notes like '%needed again%'", (a2,)))
check("audit: 'New version drafted' from Obsolete on the draft",
      d and q1("select 1 from DocumentAuditLog where AppDocumentId=? and Action='New version drafted' and FromStatus='Obsolete'", (new["Id"],)))
check("while the draft exists: no Reinstate on v2", not has_button(qm, a2))
reinstate(a2, reason="second attempt")
check("…and a second reinstatement is refused", len(drafts(nA)) == 1)

# the draft deleted (it was never approved): reinstatement possible again
if d:
    post_form(login(PURE_ADMIN), f"/AppDocuments/Delete/{new['Id']}", f"/AppDocuments/Details/{new['Id']}", {"id": new["Id"]})
    check("draft deleted: v2 still Obsolete, Reinstate offered again",
          row(new["Id"])["IsDeleted"] == 1 and status(a2) == 3 and has_button(qm, a2), (row(new["Id"])["IsDeleted"], status(a2)))
    reinstate(a2, reason="again after the deleted draft")
    d2 = drafts(nA)
    check("…new draft numbered after the deleted one (2.02)", len(d2) == 1 and abs(float(d2[0]["Version"]) - 2.02) < 1e-9,
          [x["Version"] for x in d2])

# ── B: the reinstated draft goes through review and approval as usual ──
nB = f"{P}-B"
b1 = version(nB, 1.0, 5)
obsolete(b1)
reinstate(b1, reason="customer asked again")
bd = drafts(nB)[0]["Id"]
post_form(qm, f"/AppDocuments/SubmitForReview/{bd}", f"/AppDocuments/Details/{bd}", {"id": bd, "InputEmail": QM, "InputPassword": PW})
check("reinstated draft submitted for review", status(bd) == 4, status(bd))
qm2 = login(QM2)
post_form(qm2, f"/AppDocuments/Approve/{bd}", f"/AppDocuments/Approve/{bd}", {"InputEmail": QM2, "InputPassword": PW})
check("approved: the document is in force again as v2.00, the withdrawn v1 stays Obsolete",
      status(bd) == 5 and abs(float(row(bd)["Version"]) - 2.0) < 1e-9 and status(b1) == 3, (status(bd), row(bd)["Version"], status(b1)))
check("no Reinstate on the old version once the document is in force again", not has_button(qm, b1))

# ── C: a revision approved, then withdrawn while v1 stays Effective — the number is still in force ──
nC = f"{P}-C"
c1 = version(nC, 1.0, 5, locked=1)
c2 = version(nC, 2.0, 1, generated_from=c1)
obsolete(c2)
check("withdrawn approved revision while v1 is Effective: v1 stays Effective, no Reinstate on v2",
      status(c1) == 5 and status(c2) == 3 and not has_button(qm, c2), (status(c1), status(c2)))

# ── D: a rejected revision waiting for rework is retired when the document is withdrawn ──
nD = f"{P}-D"
d1 = version(nD, 1.0, 5)
d2_ = version(nD, 1.01, 2, generated_from=d1, approved=False)       # Rejected
obsolete(d1)
check("withdrawn: the rejected revision is retired (Obsolete, locked, audit 'Retired')",
      status(d2_) == 3 and row(d2_)["IsLocked"] == 1
      and q1("select 1 from DocumentAuditLog where AppDocumentId=? and Action='Retired'", (d2_,)), (status(d2_), row(d2_)["IsLocked"]))
check("Reinstate offered on the latest APPROVED version (v1), not on the retired unapproved revision",
      has_button(qm, d1) and not has_button(qm, d2_))
reinstate(d1, reason="back")
dd = drafts(nD)
check("…new draft numbered after the retired revision (1.02), content from v1",
      len(dd) == 1 and abs(float(dd[0]["Version"]) - 1.02) < 1e-9 and bytes(dd[0]["Content"]) == bytes(row(d1)["Content"]),
      [x["Version"] for x in dd])

# a rejected revision of a document whose approved revision was withdrawn while v1 stays in force is NOT retired
nE = f"{P}-E"
e1 = version(nE, 1.0, 5)
e2 = version(nE, 1.01, 2, generated_from=e1, approved=False)        # Rejected, can still be reworked
e3 = version(nE, 2.0, 1, generated_from=e1)                          # another revision, approved
obsolete(e3)
check("withdrawing an approved revision while v1 is in force leaves its rejected revision alone",
      status(e1) == 5 and status(e2) == 2, (status(e1), status(e2)))

# ── F: older data — a rejected revision of a document already withdrawn cannot be reworked ──
nF = f"{P}-F"
f1 = version(nF, 1.0, 3, locked=1)
f2 = version(nF, 1.01, 2, generated_from=f1, approved=False)
r = get(qm2, f"/AppDocuments/Edit/{f2}", allow_redirects=False)
check("rejected revision of a withdrawn document: Edit refused (sent back to the record)",
      r.status_code in (301, 302) and f"/AppDocuments/Details/{f2}" in r.headers.get("Location", ""), (r.status_code, r.headers.get("Location")))
r = post_form(qm2, f"/AppDocuments/Edit/{f2}", f"/AppDocuments/Details/{f2}",
              {"Id": f2, "DocumentId": nF, "Title": "changed", "Description": "x", "Version": "1.01", "FileType": "text/plain",
               "FileExtension": ".txt", "AuthoredBy": QM2, "AuthoredOn": "2026-01-01", "Status": "2", "ReasonForChange": "rework"})
check("…and saving it is refused", denied(r) and status(f2) == 2 and row(f2)["Title"] != "changed", (r.status_code, status(f2)))
check("…and Reinstate is not offered while that revision is open", not has_button(qm, f1))

# ── G: a rejected brand-new document (no earlier version) can still be reworked as before ──
nG = f"{P}-G"
g1 = version(nG, 0.01, 2, approved=False)
exec_sql("update AppDocument set AuthoredBy=? where Id=?", (QM, g1))
r = get(qm, f"/AppDocuments/Edit/{g1}", allow_redirects=False)
check("a rejected new document still opens for rework", r.status_code == 200, r.status_code)

sys.exit(summary())
