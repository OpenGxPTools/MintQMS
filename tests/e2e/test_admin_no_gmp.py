"""The Administrator is a technical role (1.4.0): it does no GMP work, and no screen offers a button its user is refused.

1. Crawl every page reachable by links as a person who is ONLY Administrator. No link or form may lead to GMP work
   (create, edit, submit, send back, record, upload…). Allowed: reading, exports, users/roles, settings, disposal,
   and Delete / Reopen (done only at the Quality Manager's written request).
2. The Administrator's write requests are refused by the server in every module (not only hidden on screen).
3. Crawl as each other role: no link shown on a page may lead to "refused" (403) — a button that is offered must work.

Run after the other suites (it needs records in every module to reach their pages).
Usage: E2E_DB=... python3 test_admin_no_gmp.py [max_pages_per_role]
"""
import collections, re
from urllib.parse import urljoin, urlparse
from bs4 import BeautifulSoup
from e2e_lib import *

MAX = int(sys.argv[1]) if len(sys.argv) > 1 else 700
SKIP = re.compile(r"/(Logout|Download|Export|Print|Generate|Watermark|Preview|Pdf|Certificate/|ViewFile|"
                  r"Identity/Account/Manage/(DeletePersonalData|Disable|Reset))", re.I)
# What the Administrator may still reach: reading, its technical areas, and Delete / Reopen at the QM's request
ADMIN_OK = re.compile(r"/(AppUsers|AppRoles|LoginAudit|Settings|ReleaseCertSettings|Disposal|Identity/Account|"
                      r"Home|Search)|/(Index|Details|Dashboard|Library|ReviewRegister|Compliance|TrainingMatrix|"
                      r"Delete|DeleteConfirmed|AdminReopen|Export\w*|Download\w*|View\w*|Report\w*|Get\w*)(/|$|\?)|"
                      r"/Trainings/(AcknowledgeReading|UploadAttachment)|/Language/Set",   # its own trainings; display language
                      re.I)
WRITE = re.compile(r"/(Create|Edit|Submit\w*|Send\w*|Return\w*|Start\w*|Complete\w*|Record\w*|Upload\w*|Add\w*|"
                   r"Update\w*|Remove\w*|Link\w*|Unlink\w*|Approve\w*|Reject\w*|Close\w*|Cancel\w*|Suspend\w*|"
                   r"Reactivate\w*|Withdraw\w*|Issue\w*|Initiate\w*|Transition|Evaluation|PendingAcceptance|"
                   r"Retrain|Prepare|Confirm|Decline|Waive\w*|Import\w*|Apply\w*|Reassign\w*|Obsolete|Retire\w*|"
                   r"Acknowledge\w*|Verify\w*|Assign\w*|Plan\w*|Log\w*|InProgress|UnderReview|ReportDraft)(/|$|\?)", re.I)


def crawl(s, max_pages):
    """Yield (page, kind, target, status) for every page opened (page = the page whose link led there) and every
    POST form found; follow GET links breadth-first."""
    seen, queue, per_pattern = set(), collections.deque([("/", "/")]), collections.Counter()
    while queue and len(seen) < max_pages:
        path, parent = queue.popleft()
        if path in seen:
            continue
        seen.add(path)
        r = s.get(BASE + path, allow_redirects=False, timeout=60)
        refused = r.status_code == 403 or (r.status_code == 302 and "AccessDenied" in r.headers.get("Location", ""))
        yield parent, "page", path, 403 if refused else r.status_code
        if r.status_code != 200 or "text/html" not in r.headers.get("Content-Type", ""):
            continue
        soup = BeautifulSoup(r.text, "html.parser")
        for f in soup.find_all("form"):
            act = urlparse(urljoin(BASE + path, f.get("action") or path)).path
            if (f.get("method") or "get").lower() != "post" or re.search(r"/Logout", act, re.I):
                continue
            # a form inside a dialog is offered only if something on the page opens that dialog
            modal = f.find_parent(class_="modal")
            if modal is not None and modal.get("id") and not soup.select(
                    f'[data-bs-target="#{modal["id"]}"], [href="#{modal["id"]}"]'):
                continue
            yield path, "form", act, None
        for a in soup.find_all("a", href=True):
            u = urlparse(urljoin(BASE + path, a["href"]))
            if u.netloc != urlparse(BASE).netloc or not u.path or SKIP.search(u.path):
                continue
            p = u.path + (("?" + u.query) if u.query else "")
            pattern = re.sub(r"\d+", "N", u.path)
            if p not in seen and per_pattern[pattern] < 6:
                per_pattern[pattern] += 1
                queue.append((p, path))
    print(f"  crawled {len(seen)} pages")


def fresh(email):
    return login(email)   # login() clears the one-sign-in-per-person guard first


# ── 1. a person who is only Administrator: no GMP work offered anywhere ──────────────────────────────────────────────
print("== 1. Administrator only: no GMP work on any screen")
offered, refused_links = set(), set()
for page, kind, target, status in crawl(fresh(PURE_ADMIN), MAX):
    if kind == "page" and status == 403:
        refused_links.add(f"{re.sub(r'[0-9]+', 'N', target)}  (on {re.sub(r'[0-9]+', 'N', page)})")
    if kind == "page" and status == 200 and WRITE.search(target) and not ADMIN_OK.search(target):
        offered.add(f"link {re.sub(r'[0-9]+', 'N', target)}")
    if kind == "form" and not ADMIN_OK.search(target):
        offered.add(f"form {re.sub(r'[0-9]+', 'N', target)} (on {re.sub(r'[0-9]+', 'N', page)})")
check("1 no screen offers the Administrator GMP work", not offered, sorted(offered))
check("1 no link shown to the Administrator is refused", not refused_links, sorted(refused_links)[:20])

# ── 2. the server refuses the Administrator's GMP work (not only hidden) ────────────────────────────────────────────
print("== 2. Administrator only: the server refuses GMP work")
s = fresh(PURE_ADMIN)
for path in ["/Deviations/Create", "/Complaints/Create", "/Capas/Create", "/Changes/Create", "/Risks/Create",
             "/Audits/Create", "/Suppliers/Create", "/Products/Create", "/Materials/Create", "/Processes/Create",
             "/Assets/Create", "/Services/Create", "/Customers/Create", "/Release/Create", "/Pharmacovigilance/Create",
             "/RegulatoryIntelligence/Create", "/LicencesCertifications/Create", "/PVLiterature/Create",
             "/PVPeriodicReports/Create", "/Maintenances/Create", "/Trainings/Create", "/AppDocuments/Create"]:
    r = s.get(BASE + path, allow_redirects=False)
    ok = r.status_code == 403 or (r.status_code == 302 and "AccessDenied" in r.headers.get("Location", ""))
    check(f"2 {path} refused", ok, r.status_code)
# the technical work stays open
for path in ["/AppUsers", "/Settings", "/Disposal", "/AppRoles", "/LoginAudit"]:
    check(f"2 {path} still open", s.get(BASE + path, allow_redirects=False).status_code == 200)

# ── 3. every other role: no link shown on a page is refused ─────────────────────────────────────────────────────────
print("== 3. Each role: every link shown works")
for role in ["QualityManager", "QualityUser", "AuthorisedPerson", "RegulatoryManager", "RegulatoryUser", "Auditor",
             "Trainer", "OperationsUser", "CommercialUser", "ReadOnly"]:
    if not q1("select 1 from AspNetRoles where Name=?", (role,)):
        continue
    email = f"links-{role.lower()}@e2e.local"
    ensure_user(email, [role], "Links", role)
    refused = sorted({re.sub(r"[0-9]+", "N", t) + f"  (on {re.sub(r'[0-9]+', 'N', pg)})"
                      for pg, kind, t, st in crawl(fresh(email), MAX // 2) if kind == "page" and st == 403})
    check(f"3 {role}: no link shown is refused", not refused, refused[:15])

sys.exit(summary())
