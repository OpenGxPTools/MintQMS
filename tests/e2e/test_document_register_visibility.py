#!/usr/bin/env python3
"""Who sees which document versions (1.6.0): one register for everyone — every approved version (in force,
superseded, withdrawn) can be listed and opened by anyone, with its file; the version in force stays listed while a
new version is under review (also for Quality Managers, Authorised Persons and the Administrator); unapproved text
(draft, under review, rejected, a retired rejected revision) only for its author and those three roles. The register,
the document page, the version history and the file links follow the same rule. Seeing a version never allows acting
on it: workflow buttons and actions keep their own role and status checks."""
import uuid, re
from bs4 import BeautifulSoup
from e2e_lib import *

P = "rv" + uuid.uuid4().hex[:5]
QM, QM2, AP, QU, OU = (f"{P}.{n}@e2e.local" for n in ("qm", "qm2", "ap", "qu", "ou"))
for e, r in [(QM, "QualityManager"), (QM2, "QualityManager"), (AP, "AuthorisedPerson"), (QU, "QualityUser"), (OU, "OperationsUser")]:
    ensure_user(e, [r], P, r)


def version(number, v, status, author=QM2, locked=0, approved=None, generated_from=None):
    approved = status in (1, 3, 5) if approved is None else approved
    exec_sql("""insert into AppDocument (DocumentId, Title, Description, Version, FileType, FileExtension, AuthoredBy, AuthoredOn,
                IsLocked, IsDeleted, Status, TrainingRequired, PeriodicReviewRequired, IsExternal, RetentionExtended, Content,
                Category, DocType, GeneratedFrom, ApprovedBy, ApprovedOn, IssuedOn, ObsoletedOn)
                values (?,?,'e2e',?,'text/plain','.txt',?,datetime('now'),?,0,?,0,0,0,0,?,0,2,?,?,?,?,?)""",
             (number, f"{P} {number}", v, author, locked, status, f"text of {number} v{v}".encode(),
              str(generated_from) if generated_from else None,
              QM2 if approved else None, *(["2026-01-01"] * 2 if approved else [None, None]),
              "2026-02-01" if status == 3 else None))
    return q1("select Id from AppDocument where DocumentId=? and Version=?", (number, v))["Id"]


# CHECK-like set: N v1 superseded, v2 in force (locked: v2.01 under review); W withdrawn; R a retired rejected
# revision (Obsolete, never approved); drafts by the Quality User and by another person; a rejected version.
n1 = version(f"{P}-N", 1.0, 3, locked=1)
n2 = version(f"{P}-N", 2.0, 5, locked=1, generated_from=n1)
n3 = version(f"{P}-N", 2.01, 4, generated_from=n2)
w1 = version(f"{P}-W", 1.0, 3)
r1 = version(f"{P}-R", 1.0, 3, approved=False)
dq = version(f"{P}-DQ", 0.01, 0, author=QU)
do = version(f"{P}-DO", 0.01, 0)
rj = version(f"{P}-RJ", 0.01, 2)
APPROVED_ALL = {n1, n2, w1}
UNAPPROVED = {n3, r1, do, rj}
ALL = APPROVED_ALL | UNAPPROVED | {dq}


def register_ids(s):
    html = get(s, "/AppDocuments").text
    return {int(m) for m in re.findall(r'href="/AppDocuments/Details/(\d+)"', html)} & ALL


def opens(s, path):
    r = get(s, path, allow_redirects=False)
    return r.status_code == 200


def history_ids(s, d):
    soup = BeautifulSoup(get(s, f"/AppDocuments/Details/{d}").text, "html.parser")
    pane = soup.select_one("#pane-versions")
    ids = {int(m) for m in re.findall(r"/AppDocuments/(?:Details|ViewFile|DownloadFile)/(\d+)", str(pane))} if pane else set()
    return ids | ({d} if pane and "current" in pane.get_text() else set())


# ── Who sees everything: Quality Manager, Authorised Person, Administrator ──
for who in (QM, AP, PURE_ADMIN):
    s = login(who)
    ids = register_ids(s)
    check(f"{who.split('@')[0]}: register lists every version, drafts included", ids == ALL, sorted(ALL - ids))
    check(f"{who.split('@')[0]}: the version in force (v2) is listed while v2.01 is under review", n2 in ids)
    check(f"{who.split('@')[0]}: version history of v2 lists v1, v2 and v2.01", {n1, n2, n3} <= history_ids(s, n2))

# ── Everyone else: every approved version + own drafts ──
for who in (QU, OU):
    s = login(who)
    ids = register_ids(s)
    mine = {dq} if who == QU else set()
    check(f"{who.split('@')[0]}: register lists every approved version (in force, superseded, withdrawn)", APPROVED_ALL <= ids, sorted(APPROVED_ALL - ids))
    check(f"{who.split('@')[0]}: register lists own drafts only", (ids & ({dq} | UNAPPROVED)) == mine, sorted(ids & UNAPPROVED))
    for d in APPROVED_ALL:
        check(f"{who.split('@')[0]}: opens approved version {d} (page, view, download)",
              opens(s, f"/AppDocuments/Details/{d}") and opens(s, f"/AppDocuments/ViewFile/{d}") and opens(s, f"/AppDocuments/DownloadFile/{d}"))
    for d in UNAPPROVED:
        check(f"{who.split('@')[0]}: unapproved version {d} refused (page, view, download)",
              not opens(s, f"/AppDocuments/Details/{d}") and not opens(s, f"/AppDocuments/ViewFile/{d}") and not opens(s, f"/AppDocuments/DownloadFile/{d}"))
    hist = history_ids(s, n2)
    check(f"{who.split('@')[0]}: version history of v2 lists v1 and v2, not the version under review", {n1, n2} <= hist and n3 not in hist, sorted(hist))
    if who == QU:
        check("the author opens own draft", opens(s, f"/AppDocuments/Details/{dq}"))
    # seeing is not acting: no workflow buttons on approved versions, and the actions are refused
    for d in (n2, w1, n1):
        soup = BeautifulSoup(get(s, f"/AppDocuments/Details/{d}").text, "html.parser")
        found = [b for b in ("#reinstateBtn", "[data-bs-target='#obsoleteModal']", "[data-bs-target='#issueModal']",
                             "[data-bs-target='#reassignAuthorModal']", "a[href*='/AppDocuments/Approve/']") if soup.select_one(b)]
        check(f"{who.split('@')[0]}: no workflow button on version {d}", not found, found)
    r = post_form(s, f"/AppDocuments/ReinstateDocument/{w1}", f"/AppDocuments/Details/{w1}",
                  {"id": w1, "InputEmail": who, "InputPassword": PW, "ReinstateReason": "e2e"})
    check(f"{who.split('@')[0]}: reinstating the withdrawn version is refused", not q("select Id from AppDocument where DocumentId=? and Status=0", (f"{P}-W",)), r.status_code)
    r = post_form(s, f"/AppDocuments/ObsoleteDocument/{n2}", f"/AppDocuments/Details/{n2}",
                  {"id": n2, "InputEmail": who, "InputPassword": PW, "ObsoleteReason": "e2e"})
    check(f"{who.split('@')[0]}: making the version in force obsolete is refused", q1("select Status from AppDocument where Id=?", (n2,))["Status"] == 5, r.status_code)

summary()
