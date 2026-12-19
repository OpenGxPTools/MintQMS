#!/usr/bin/env python3
"""Master-data links to documents (1.6.0): a Product/Material/... keeps the document version it was approved with —
MintQMS never moves the link by itself. Its page shows where each linked version stands (in force, superseded by
which version, withdrawn); editing the record never drops a link silently (only documents in force can be newly
linked); Reports → Document Links Review lists the records to review; the Approve page and the Obsolete dialog say
which records link to the document (information only). The register, its Excel export and the document page say
whether an Obsolete version was withdrawn or superseded."""
import io, json, re, sys, uuid, zipfile, html as _h
from bs4 import BeautifulSoup
from e2e_lib import *
from workflow_lib import new_record
from walk_lib import step

P = "dl" + uuid.uuid4().hex[:5]
QM, QM2, QU, OPS = (f"{P}.{n}@e2e.local" for n in ("qm", "qm2", "qu", "ops"))
ids = {QM: ensure_user(QM, ["QualityManager"], "Lena", "Links"), QM2: ensure_user(QM2, ["QualityManager"], "Leo", "Links"),
       QU: ensure_user(QU, ["QualityUser"], "Lou", "Links"), OPS: ensure_user(OPS, ["OperationsUser"], "Lin", "Links")}
exec_sql("update SystemSettings set EnforceFourEyes=0")
qm, qm2 = login(QM), login(QM2)


def version(number, v, status, generated_from=None, locked=0):
    approved = status in (1, 3, 5)
    exec_sql("""insert into AppDocument (DocumentId, Title, Description, Version, FileType, FileExtension, AuthoredBy, AuthoredOn,
                IsLocked, IsDeleted, Status, TrainingRequired, PeriodicReviewRequired, IsExternal, RetentionExtended, Content,
                Category, DocType, GeneratedFrom, ApprovedBy, ApprovedOn, IssuedOn)
                values (?,?,'e2e',?,'text/plain','.txt',?,datetime('now'),?,0,?,0,0,0,0,?,0,2,?,?,?,?)""",
             (number, f"{P} {number} title", v, QM2, locked, status, b"x", str(generated_from) if generated_from else None,
              QM2 if approved else None, *(["2026-01-01"] * 2 if approved else [None, None])))
    return q1("select Id from AppDocument where DocumentId=? and Version=?", (number, v))["Id"]


status = lambda d: q1("select Status from AppDocument where Id=?", (d,))["Status"]
links_of = lambda pid: sorted(r["AppDocumentId"] for r in q("select AppDocumentId from ProductLinkedDocument where ProductId=?", (pid,)))

A1 = version(f"{P}-A", 1.0, 5)
B1 = version(f"{P}-B", 1.0, 5)
C1 = version(f"{P}-C", 1.0, 5)
D1 = version(f"{P}-D", 1.0, 5)

prod = new_record("Product", "ProductId", f"{P}-PRD", {"Status": 0, "Name": f"{P} Linked Product", "IsDeleted": 0, "IsLocked": 0})
mat = new_record("Material", "MaterialId", f"{P}-MAT", {"Status": 1, "Name": f"{P} Linked Material", "IsDeleted": 0})
gone = new_record("Product", "ProductId", f"{P}-OLD", {"Status": 2, "Name": f"{P} Obsolete Product", "IsDeleted": 0})   # Obsolete record
for d in (A1, B1, C1):
    exec_sql("insert into ProductLinkedDocument (ProductId, AppDocumentId, LinkedVersion) values (?,?,1.0)", (prod, d))
exec_sql("insert into MaterialLinkedDocument (MaterialId, AppDocumentId, LinkedVersion) values (?,?,1.0)", (mat, A1))
exec_sql("insert into ProductLinkedDocument (ProductId, AppDocumentId, LinkedVersion) values (?,?,1.0)", (gone, B1))
prod_no = q1("select ProductId from Product where Id=?", (prod,))["ProductId"]

# ── notes at approval and obsolescence (information only) ──
A2 = version(f"{P}-A", 1.01, 4, generated_from=A1)
exec_sql("update AppDocument set IsLocked=1 where Id=?", (A1,))
ap = BeautifulSoup(get(qm2, f"/AppDocuments/Approve/{A2}").text, "html.parser")
note = ap.select_one("#docLinkNote-approve")
check("Approve page: note lists the records linking the older version (product and material)",
      note is not None and {li["data-record"] for li in note.select("li")} == {str(prod), str(mat)},
      note and note.get_text(" ", strip=True)[:200])
post_form(qm2, f"/AppDocuments/Approve/{A2}", f"/AppDocuments/Approve/{A2}", {"InputEmail": QM2, "InputPassword": PW})
check("new version approved and in force; the old one superseded", status(A2) == 5 and status(A1) == 3, (status(A2), status(A1)))
check("the links were NOT moved: product and material still link v1",
      A1 in links_of(prod) and q1("select 1 from MaterialLinkedDocument where MaterialId=? and AppDocumentId=?", (mat, A1)))

dt = BeautifulSoup(get(qm, f"/AppDocuments/Details/{B1}").text, "html.parser")
note = dt.select_one("#obsoleteModal #docLinkNote-obsolete")
check("Obsolete dialog: note lists the records linking the document (not the obsolete record)",
      note is not None and {li["data-record"] for li in note.select("li")} == {str(prod)}, note and note.get_text(" ", strip=True)[:200])
post_form(qm, f"/AppDocuments/ObsoleteDocument/{B1}", f"/AppDocuments/Details/{B1}",
          {"id": B1, "InputEmail": QM, "InputPassword": PW, "ObsoleteReason": "e2e withdrawn"})
check("B withdrawn", status(B1) == 3)
check("no note on a document nothing links to",
      BeautifulSoup(get(qm, f"/AppDocuments/Details/{D1}").text, "html.parser").select_one("#docLinkNote-obsolete") is None)

# ── the record page shows where each linked version stands ──
pd = BeautifulSoup(get(qm, f"/Products/Details/{prod}").text, "html.parser")
st = {li["data-doc"]: li for li in pd.select(".linked-docs li")}
check("product page: A v1 superseded, with the version in force (v2.00)",
      st.get(str(A1)) is not None and st[str(A1)]["data-state"] == "Superseded" and "2.00" in st[str(A1)].get_text(),
      st.get(str(A1)) and st[str(A1)].get_text(" ", strip=True))
check("product page: B withdrawn", st.get(str(B1)) is not None and st[str(B1)]["data-state"] == "Withdrawn")
check("product page: C in force", st.get(str(C1)) is not None and st[str(C1)]["data-state"] == "Current")
check("product page: a note on how to update the link", pd.select_one(".linked-docs-note") is not None)

# ── register, export and document page: withdrawn vs superseded ──
reg = BeautifulSoup(get(qm, "/AppDocuments").text, "html.parser")
def reg_status(doc_number, v):
    for tr in reg.select("table tbody tr"):
        t = tr.get_text(" ", strip=True)
        if doc_number in t and f"{v}" in t:
            return tr
    return None
txt = reg.get_text(" ", strip=True)
check("register: superseded and withdrawn told apart",
      has(txt, "Obsolete (superseded)") and has(txt, "Obsolete (withdrawn)"))
cells = [td for td in reg.select("td[data-search]") if any_language("Obsolete") and td.get_text(strip=True) != td["data-search"]]
check("register: the Obsolete filter still matches both (data-search = status)", len(cells) >= 2, len(cells))
check("document page: badge says withdrawn",
      has(BeautifulSoup(get(qm, f"/AppDocuments/Details/{B1}").text, "html.parser").select_one("#docStatus").get_text(), "Obsolete (withdrawn)"))
check("document page: badge says superseded",
      has(BeautifulSoup(get(qm, f"/AppDocuments/Details/{A1}").text, "html.parser").select_one("#docStatus").get_text(), "Obsolete (superseded)"))
x = get(qm, "/AppDocuments/ExportRegister")
xt = _h.unescape("".join(zipfile.ZipFile(io.BytesIO(x.content)).read(n).decode() for n in zipfile.ZipFile(io.BytesIO(x.content)).namelist() if n.endswith(".xml")))
check("register Excel: withdrawn and superseded", x.status_code == 200 and has(xt, "Obsolete (withdrawn)") and has(xt, "Obsolete (superseded)"))

# ── editing the record keeps old links; only documents in force can be added ──
ed = get(qm, f"/Products/Edit/{prod}").text
m = re.search(r"var selRelatedDocs = (\[.*?\]);", ed, re.S)
pre = {int(x["id"]) for x in json.loads(m.group(1))} if m else set()
check("edit screen: the old links are preselected (not lost)", pre == {A1, B1, C1}, pre)
check("edit screen: their state shown in brackets", m and "[" in m.group(1) and "2.00" in m.group(1), m and m.group(1)[:300])
check("edit screen: hint on updating a link", 'id="relatedDocHint"' in ed)

def save(doc_ids):
    r, f = step(qm, f"/Products/Edit/{prod}", "/Products/Edit", signer=QM, extra={"selectedRelatedDocs": [str(d) for d in doc_ids]})
    return r

r = save([A1, B1, C1])
check("saving unchanged keeps all three links (superseded and withdrawn included)", links_of(prod) == sorted([A1, B1, C1]),
      (r is not None and r.status_code, links_of(prod)))
check("an unchanged save writes no link audit line",
      not q1("select 1 from MasterDataAuditLog where EntityType='Product' and ParentId=? and Action='Related Documents Changed'", (prod,)))
post_form(qm, f"/AppDocuments/ObsoleteDocument/{D1}", f"/AppDocuments/Details/{D1}",
          {"id": D1, "InputEmail": QM, "InputPassword": PW, "ObsoleteReason": "e2e"})
save([A2, C1, D1])
check("updating: A v1 swapped for v2 in force, B removed on purpose, withdrawn D NOT newly linked",
      links_of(prod) == sorted([A2, C1]), links_of(prod))
au = q1("select Notes from MasterDataAuditLog where ParentId=? and Action='Related Documents Changed' order by Id desc", (prod,))
check("the link change is in the record's audit trail (added A v2.00, removed A v1.00 and B)",
      au is not None and f"{P}-A v2.00" in au["Notes"] and f"{P}-A v1.00" in au["Notes"] and f"{P}-B v1.00" in au["Notes"], au and au["Notes"])

# ── a new revision of an approved record keeps its links, also to versions no longer in force (1.8.0 fix:
#    before, only Customers did; the other screens silently dropped a superseded or withdrawn version) ──
for mod, table, uniq, linkt, col in [("Products", "Product", "ProductId", "ProductLinkedDocument", "ProductId"),
                                     ("Materials", "Material", "MaterialId", "MaterialLinkedDocument", "MaterialId"),
                                     ("Processes", "Process", "ProcessId", "ProcessLinkedDocument", "ProcessId"),
                                     ("Assets", "Asset", "AssetId", "AssetLinkedDocument", "AssetId"),
                                     ("Services", "Service", "ServiceId", "ServiceLinkedDocument", "ServiceId"),
                                     ("Customers", "Customer", "CustomerId", "CustomerLinkedDocument", "CustomerId")]:
    rec = new_record(table, uniq, f"{P}-R{table[:3].upper()}", {"Status": 1, "IsDeleted": 0, "IsLocked": 0,
                     ("LegalName" if table == "Customer" else "Name"): f"{P} revised {table}"})
    for d in (A1, C1):
        exec_sql(f"insert into {linkt} ({col}, AppDocumentId, LinkedVersion) values (?,?,1.0)", (rec, d))
    step(qm, f"/{mod}/Edit/{rec}", f"/{mod}/Edit", signer=QM, extra={"selectedRelatedDocs": [str(A1), str(C1)]})
    rev = q1(f"select Id from {table} where GeneratedFrom=? order by Id desc", (str(rec),))
    got = sorted(r["AppDocumentId"] for r in q(f"select AppDocumentId from {linkt} where {col}=?", (rev["Id"],))) if rev else None
    check(f"{mod}: new revision keeps both links (superseded A v1 and C in force)", got == sorted([A1, C1]), (rev, got))

# ── review report ──
rep = BeautifulSoup(get(qm, "/Reports/DocumentLinks").text, "html.parser")
rows = {(tr["data-module"], tr["data-record"], tr["data-doc"]): tr["data-state"] for tr in rep.select("#linksTable tbody tr")}
check("report: the material still on superseded A v1 is listed", rows.get(("Materials", str(mat), str(A1))) == "Superseded", rows)
check("report: the updated product is no longer listed", not any(k[0] == "Products" and k[1] == str(prod) for k in rows))
check("report: an obsolete record is left out", not any(k[1] == str(gone) for k in rows if k[0] == "Products"))
check("report: links in force left out by default", all(v != "Current" for v in rows.values()))
allr = BeautifulSoup(get(qm, "/Reports/DocumentLinks?all=true").text, "html.parser")
check("report, every link: the product's current links listed",
      {tr["data-doc"] for tr in allr.select(f"#linksTable tbody tr[data-record='{prod}'][data-module='Products']")} == {str(A2), str(C1)})
xr = get(qm, "/Reports/ExportDocumentLinks")
xrt = _h.unescape("".join(zipfile.ZipFile(io.BytesIO(xr.content)).read(n).decode() for n in zipfile.ZipFile(io.BytesIO(xr.content)).namelist() if n.endswith(".xml")))
mat_no = q1("select MaterialId from Material where Id=?", (mat,))["MaterialId"]
check("report Excel: the material row", xr.status_code == 200 and mat_no in xrt and f"{P}-A" in xrt)
check("report: open to a Quality User", get(login(QU), "/Reports/DocumentLinks").status_code == 200)
r = get(login(OPS), "/Reports/DocumentLinks", allow_redirects=False)
check("report: not for an Operations User", r.status_code in (302, 403), r.status_code)
check("menu: Document Links Review under Reports", 'id="menuDocumentLinks"' in get(qm, "/").text)

sys.exit(summary())
