#!/usr/bin/env python3
"""Search boxes (1.8.0). Server-side pick lists: each offers exactly the records its rule allows (no longer capped at
the latest 100/50), every typed word must match (any order, any case, number or title), 20 a page, only for the roles
of the screen; unknown lists refused. Edit screens keep every current link, also to a record that may no longer be
picked (closed, obsolete): nothing is dropped unless removed on purpose. The 1.7.0 document box matches word by word.
Every page loads the shared search box with its texts."""
import json, re, sys, uuid
from e2e_lib import *
from workflow_lib import new_record

P = "sb" + uuid.uuid4().hex[:5]
QM, OPS, RO = (f"{P}.{n}@e2e.local" for n in ("qm", "ops", "ro"))
ensure_user(QM, ["QualityManager"], "Sam", "Search")
ensure_user(OPS, ["OperationsUser"], "Ola", "Search")
ensure_user(RO, ["ReadOnly"], "Rae", "Search")
qm = login(QM)


def everything(sess, url, q=""):
    """All pages of a server list for a search."""
    out, page = [], 1
    while True:
        r = get(sess, f"{url}{'&' if '?' in url else '?'}q={q}&page={page}")
        if r.status_code != 200:
            return r.status_code
        j = r.json()
        check_page = len(j["results"]) <= 20
        if not check_page:
            return "page too long"
        out += j["results"]
        if not j["pagination"]["more"]:
            return out
        page += 1


# data: more than 100 open deviations, so the old cap would show
dev_ids = [new_record("Deviation", "DeviationId", f"{P}-DEV", {"Status": 2, "Title": f"{P} pump seal leak {i}", "IsDeleted": 0,
                      "IdentifiedOn": f"2026-01-{(i % 28) + 1:02d} 00:00:00"}) for i in range(105)]
closed_dev = new_record("Deviation", "DeviationId", f"{P}-DEVX", {"Status": 0, "Title": f"{P} deviation not accepted", "IsDeleted": 0})   # not eligible
odd = new_record("Deviation", "DeviationId", f"{P}-ODD", {"Status": 2, "Title": f"{P} Granulator Blade Crack", "IsDeleted": 0})

# ── rules: exactly the eligible records, all of them ──
RULES = {   # the screens' rules (status numbers of the models' enums)
    "/Capas/PickList?list=capa-deviations": "select Id from Deviation where IsDeleted=0 and Status in (2,3,4)",       # Accepted, Resolution, Approved
    "/Capas/PickList?list=capa-complaints": "select Id from Complaint where IsDeleted=0 and Status in (5,3,4)",       # Accepted, Resolution, Closed
    "/Capas/PickList?list=capa-audits": "select Id from Audit where IsDeleted=0 and Status in (1,2,3,4)",             # InProgress … Approved
    "/Changes/PickList?list=change-capas": "select Id from Capa where IsDeleted=0 and Status=4",                     # Approved
    "/Maintenances/PickList?list=maintenance-deviations": "select Id from Deviation where IsDeleted=0 and Status in (2,3,4)",
    "/Maintenances/PickList?list=maintenance-capas": "select Id from Capa where IsDeleted=0 and Status in (1,2,6,3,4)",  # Assessment … Approved
    "/AppDocuments/PickEffective": "select Id from AppDocument where IsDeleted=0 and Status=5",                       # Effective
}
for url, sql in RULES.items():
    got = everything(qm, url)
    want = sorted(r["Id"] for r in q(sql))
    check(f"{url.split('?')[-1].split('/')[-1]}: offers exactly the eligible records ({len(want)})",
          isinstance(got, list) and sorted(int(x["id"]) for x in got) == want, (len(got) if isinstance(got, list) else got, len(want)))
devs = everything(qm, "/Capas/PickList?list=capa-deviations")
check("no cap: more than 100 open deviations offered to CAPA", isinstance(devs, list) and len(devs) > 100, isinstance(devs, list) and len(devs))
check("a deviation not yet accepted is not offered", isinstance(devs, list) and str(closed_dev) not in {x["id"] for x in devs})
lab = [x["text"] for x in devs if x["id"] == str(odd)]
dnum = q1("select DeviationId from Deviation where Id=?", (odd,))["DeviationId"]
check("label as before: 'number - title'", lab == [f"{dnum} - {P} Granulator Blade Crack"], lab)

# ── every word, any order, any case, number or title ──
def ids(url, q):
    r = everything(qm, url, q)
    return {x["id"] for x in r} if isinstance(r, list) else r
U = "/Capas/PickList?list=capa-deviations"
check("words in another order", str(odd) in ids(U, "crack granulator"))
check("any case", str(odd) in ids(U, "GRANULATOR blade"))
check("number and title words together", str(odd) in ids(U, f"{dnum.lower()} blade"))
check("a word that is not there: no match", ids(U, "granulator turbine") == set())
check("each word must match (not any word)", str(odd) not in ids(U, f"{P} pump"))
first = get(qm, f"{U}&q={P}&page=1").json()
check("20 a page, more flagged", len(first["results"]) == 20 and first["pagination"]["more"])
page6 = get(qm, f"{U}&q={P}&page=6").json()
check("last page: the rest, no more", len(page6["results"]) == len(ids(U, P)) - 100 and not page6["pagination"]["more"], len(page6["results"]))

# ── who may use them ──
check("Operations User may use the CAPA list (can raise CAPAs)", get(login(OPS), U).status_code == 200)
r = get(login(RO), U, allow_redirects=False)
check("Read-only user refused", r.status_code in (302, 403), r.status_code)
check("unknown list refused", get(qm, "/Capas/PickList?list=secret-things").status_code == 404)
check("a list of another screen refused", get(qm, "/Capas/PickList?list=change-capas").status_code == 404)

# ── edit screens keep every current link ──
capa = new_record("Capa", "CapaId", f"{P}-CAPA", {"Status": 0, "Title": f"{P} capa", "IsDeleted": 0, "IsLocked": 0})
exec_sql("insert into CapaDeviation (CapaId, DeviationId) values (?, ?)", (capa, closed_dev))
exec_sql("insert into CapaDeviation (CapaId, DeviationId) values (?, ?)", (capa, dev_ids[0]))
ed = get(qm, f"/Capas/Edit/{capa}").text
m = re.search(r"var selDeviations\s*=\s*(\[.*?\]);", ed, re.S)
chosen = {x["id"] for x in json.loads(m.group(1))} if m else set()
check("CAPA edit: a linked deviation that may no longer be picked is still shown (kept on save)", {str(closed_dev), str(dev_ids[0])} <= chosen, chosen)
check("CAPA edit: the deviation box loads from the server (no list in the page)",
      'data-source="/Capas/PickList?list=capa-deviations"' in ed and ed.count(f"{P} pump seal leak") <= 1)
gone_prod = new_record("Product", "ProductId", f"{P}-PRD", {"Status": 2, "Name": f"{P} obsolete product", "IsDeleted": 0})
dev = new_record("Deviation", "DeviationId", f"{P}-DEVE", {"Status": 0, "Title": f"{P} draft deviation", "IsDeleted": 0,
                 "IdentifiedBy": QM})
exec_sql("insert into DeviationProduct (DeviationId, ProductId) values (?, ?)", (dev, gone_prod))
ed = get(qm, f"/Deviations/Edit/{dev}").text
m = re.search(r"var selProducts\s*=\s*(\[.*?\]);", ed, re.S)
check("Deviation edit: a linked product now obsolete is still shown", m and str(gone_prod) in {x["id"] for x in json.loads(m.group(1))},
      m and m.group(1)[:200])
check("Deviation edit: the product list itself unchanged (approved only, in the page)",
      f"{P} obsolete product</option>" not in ed)

# ── 1.7.0 document box: word by word ──
doc = q1("select Id, DocumentId, Title from AppDocument where IsDeleted=0 and Title like '% %' order by Id desc")
if doc:
    w = doc["Title"].split()
    hits = {x["id"] for x in get(qm, f"/AppDocuments/MentionDocuments?q={w[-1]} {w[0]}&page=1").json()["results"]}
    check("Where-mentioned box: title words in another order", str(doc["Id"]) in hits or any(
        q1("select DocumentId from AppDocument where Id=?", (int(h),))["DocumentId"] == doc["DocumentId"] for h in hits))

# ── every page has the shared search box, with texts in the page language ──
home = get(qm, "/").text
check("layout loads the search box and its texts", "/js/search-box.js" in home and "MQ_SEARCH_TEXTS" in home and "select2.min.js" in home)
check("no page loads its own copy of the search library",
      get(qm, "/LicencesCertifications/Create").text.count("select2.min.js") <= 1)

sys.exit(summary())
