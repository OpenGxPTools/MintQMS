#!/usr/bin/env python3
"""Where is this document mentioned? (1.7.0): the text of every stored file — document versions and the attachments of
every module — is read once and searched for a document NUMBER. Checks: each readable type found (PDF, .docx, .xlsx,
.pptx, .odt, .ods, .odp, .csv), with a number split over Word runs, a PDF line break, lower case and an en dash;
whole numbers only (SOP-0010, XSOP-001, SOP-001-F01 are not mentions); one row per file; the document's own versions,
deleted documents and deleted attachments left out; obsolete versions of other documents hidden unless asked for;
event records vs records in use (ended records, earlier approval cycles); master-data links listed; images, archives,
damaged files, files without text and an archive bomb listed as not searched (uploads unaffected); access: a record the
person may not open shows number, type and status only, and every link shown opens; Excel holds every row; the note in
the Obsolete window; a new version's references to withdrawn and not-yet-in-force documents; a number too short to
search. Needs E2E_APP_ROOT (files are planted in the app's wwwroot/uploads)."""
import hashlib, io, os, re, sqlite3, time, uuid, zipfile, zlib
from bs4 import BeautifulSoup
from e2e_lib import *

APP_ROOT = os.environ.get("E2E_APP_ROOT") or sys.exit("E2E_APP_ROOT is required")
run = uuid.uuid4().hex[:6].upper()
P = "mt" + run.lower()
NUM = f"MT{run}-SOP-001"                     # the document searched for
QM, OU = f"{P}.qm@e2e.local", f"{P}.ou@e2e.local"
ensure_user(QM, ["QualityManager"], "Mia", "Manager")
ensure_user(OU, ["OperationsUser"], "Otto", "Operator")
NOW = "2026-09-01 00:00:00"

# ── files of every type ────────────────────────────────────────────────────────────────────────────────

def pdf(lines):
    """A one-page PDF with the given text lines (Helvetica); no lines = a page without text (like a scan)."""
    content = "BT /F1 12 Tf 72 720 Td 14 TL " + " ".join(f"({l}) Tj T*" for l in lines) + " ET" if lines else "0 0 1 rg 72 72 100 100 re f"
    objs = ["<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            f"<< /Length {len(content)} >>\nstream\n{content}\nendstream", "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"]
    out, offs = b"%PDF-1.4\n", []
    for i, o in enumerate(objs, 1):
        offs.append(len(out)); out += f"{i} 0 obj\n{o}\nendobj\n".encode("latin-1")
    xref = len(out)
    out += f"xref\n0 {len(objs)+1}\n0000000000 65535 f \n".encode() + b"".join(f"{o:010d} 00000 n \n".encode() for o in offs)
    out += f"trailer\n<< /Size {len(objs)+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n".encode()
    return out


def zipped(parts):
    b = io.BytesIO()
    with zipfile.ZipFile(b, "w", zipfile.ZIP_DEFLATED) as z:
        for name, data in parts.items():
            z.writestr(name, data)
    return b.getvalue()


W = 'xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"'
def docx(runs):          # runs: list of paragraphs, each a list of run texts (a number may be split over runs)
    body = "".join("<w:p>" + "".join(f"<w:r><w:t>{t}</w:t></w:r>" for t in p) + "</w:p>" for p in runs)
    return zipped({"[Content_Types].xml": "<Types/>", "word/document.xml": f"<w:document {W}><w:body>{body}</w:body></w:document>"})
def xlsx(cells):
    si = "".join(f"<si><t>{c}</t></si>" for c in cells)
    return zipped({"[Content_Types].xml": "<Types/>", "xl/sharedStrings.xml": f'<sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">{si}</sst>'})
def pptx(text):
    return zipped({"[Content_Types].xml": "<Types/>", "ppt/slides/slide1.xml":
                   f'<p:sld xmlns:p="p" xmlns:a="a"><p:txBody><a:p><a:r><a:t>{text}</a:t></a:r></a:p></p:txBody></p:sld>'})
def odf(text):
    return zipped({"mimetype": "application/vnd.oasis.opendocument.text", "content.xml":
                   f'<office:document-content xmlns:office="o" xmlns:text="t"><office:body><text:p>See <text:span>{text}</text:span></text:p></office:body></office:document-content>'})
def bomb():
    b = io.BytesIO()
    with zipfile.ZipFile(b, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("[Content_Types].xml", "<Types/>")
        z.writestr("word/document.xml", f"<w:document {W}><w:body><w:p><w:r><w:t>{NUM}</w:t></w:r></w:p>" + " " * (110 * 1024 * 1024) + "</w:body></w:document>")
    return b.getvalue()

# ── planting records, documents and attachments ─────────────────────────────────────────────────────────

def cols(table):
    return [c for c in sqlite3.connect(DB).execute(f'pragma table_info("{table}")')]


def raw_insert(table, values):
    con = sqlite3.connect(DB)
    row = dict(values)
    for _, name, ctype, notnull, default, pk in con.execute(f'pragma table_info("{table}")').fetchall():
        if pk or name in row or not notnull or default is not None:
            continue
        t = (ctype or "").upper()
        row[name] = 0 if ("INT" in t or "REAL" in t or "NUM" in t) else b"" if "BLOB" in t else \
            NOW if re.search(r"(On|Date|At|Time|Since|Until|Due)$|Date", name) else "1.0" if name.endswith("Version") else f"e2e-{run}-{name}"[:40]
    cur = con.execute(f'insert into "{table}" ({", ".join(chr(34)+k+chr(34) for k in row)}) values ({", ".join("?" * len(row))})', list(row.values()))
    con.commit(); rid = cur.lastrowid; con.close()
    return rid


def plant(table, parent_col, parent_id, name, content, path_col="FilePath", deleted=0):
    rel = f"/uploads/e2e-mentions/{run}/{uuid.uuid4().hex[:6]}-{name}"
    full = os.path.join(APP_ROOT, "wwwroot", rel.lstrip("/"))
    os.makedirs(os.path.dirname(full), exist_ok=True)
    open(full, "wb").write(content)
    vals = {parent_col: parent_id, "FileName": name, path_col: rel, "FileHash": hashlib.sha256(content).hexdigest()}
    if "IsDeleted" in [c[1] for c in cols(table)]:
        vals["IsDeleted"] = deleted
    return raw_insert(table, vals)


def document(number, version, status, content, ext=".docx", approved=True, title=None):
    exec_sql("""insert into AppDocument (DocumentId, Title, Description, Version, FileType, FileExtension, AuthoredBy, AuthoredOn,
                IsLocked, IsDeleted, Status, TrainingRequired, PeriodicReviewRequired, IsExternal, RetentionExtended, Content,
                Category, DocType, ApprovedBy, ApprovedOn)
                values (?,?,'e2e',?,'application/octet-stream',?,?,datetime('now'),0,0,?,0,0,0,0,?,0,2,?,?)""",
             (number, title or f"{P} {number}", version, ext, QM, status, content, QM if approved else None, NOW if approved else None))
    return q1("select Id from AppDocument where DocumentId=? and Version=?", (number, version))["Id"]


def parent(table, **vals):
    if "IsDeleted" in [c[1] for c in cols(table)]:
        vals.setdefault("IsDeleted", 0)
    return raw_insert(table, vals)


# the document searched for (v1 superseded, v2 in force) — its own versions mention its number and are left out
target1 = document(NUM, 1.0, 3, docx([[f"This is {NUM} version 1"]]))
target = document(NUM, 2.0, 5, docx([[f"This is {NUM} version 2"]]))

# other documents
d_word = document(f"{P}-WI-1", 1.0, 5, docx([["Follow ", f"MT{run}-SOP-", "001", " for cleaning."], [f"Again {NUM} twice."]]))   # split runs, mentioned twice
d_pdf = document(f"{P}-WI-2", 1.0, 0, pdf([f"Reference: MT{run}-SOP-", "001 (line break)"]), ".pdf", approved=False)              # draft, PDF line break
d_obs = document(f"{P}-WI-3", 1.0, 3, odf(NUM), ".odt")                                                                       # obsolete version
d_near = document(f"{P}-WI-4", 1.0, 5, docx([[f"MT{run}-SOP-0010 and XMT{run}-SOP-001 and MT{run}-SOP-001-F01 only"]]))     # near misses
d_case = document(f"{P}-WI-5", 1.0, 5, docx([[f"lower case mt{run.lower()}–sop–001 with en dashes"]]))
d_del = document(f"{P}-WI-6", 1.0, 5, docx([[NUM]]))
exec_sql("update AppDocument set IsDeleted=1 where Id=?", (d_del,))

# records with attachments of every readable type
dev = parent("Deviation", DeviationId=f"DEV-{run}", Title=f"{P} deviation", Status=0)
a_dev = plant("DeviationAttachment", "DeviationId", dev, "note.xlsx", xlsx(["Investigation", f"See {NUM}"]))
a_dev_del = plant("DeviationAttachment", "DeviationId", dev, "deleted.csv", f"x,{NUM}\n".encode(), deleted=1)
aud = parent("Audit", AuditId=f"AUD-{run}", Title=f"{P} audit (secret title)", Status=0)
a_aud = plant("AuditAttachment", "AuditId", aud, "audit-report.pptx", pptx(f"Finding against {NUM}"))
prod = parent("Product", ProductId=f"PRD-{run}", Name=f"{P} tablet", Status=1, Version=1.0)
a_prod = plant("ProductDocument", "ProductId", prod, "spec.ods", odf(NUM))
prod_old = parent("Product", ProductId=f"PRD-{run}-OLD", Name=f"{P} old tablet", Status=2, Version=1.0)
a_prod_old = plant("ProductDocument", "ProductId", prod_old, "old-spec.odp", odf(NUM))
sup = parent("Supplier", SupplierCode=f"SUP-{run}", LegalName=f"{P} supplier", Status=7)          # Cancelled
a_sup = plant("SupplierDocument", "SupplierId", sup, "qa.csv", f"agreement,{NUM}\n".encode())
ri = parent("RegulatoryApplications", RINumber=f"RI-{run}", ProductName=f"{P} product", Status=6, RenewalCycle=1)
a_ri_old = plant("RIDocuments", "RegulatoryApplicationId", ri, "dossier-cycle0.pdf", pdf([f"Module 3 cites {NUM}"]))
exec_sql("update RIDocuments set ApprovalCycle=0 where Id=?", (a_ri_old,))
a_ri_new = plant("RIDocuments", "RegulatoryApplicationId", ri, "dossier-cycle1.pdf", pdf([f"Module 3 cites {NUM}"]))
exec_sql("update RIDocuments set ApprovalCycle=1 where Id=?", (a_ri_new,))

# files that cannot be searched
nots = {
    "image.png": b"\x89PNG\r\n\x1a\n" + os.urandom(64), "archive.zip": zipped({"a.txt": NUM}),
    "broken.pdf": b"%PDF-1.4 this is not a pdf " + NUM.encode(), "scan.pdf": pdf([]), "bomb.docx": bomb(),
}
nots_ids = {n: plant("DeviationAttachment", "DeviationId", dev, n, c) for n, c in nots.items()}

# master-data link (1.6.0) to v1
exec_sql("insert into ProductLinkedDocument (ProductId, AppDocumentId, LinkedVersion) values (?, ?, ?)", (prod, target1, "1.00"))


def report(s, doc_id, obsolete=False):
    """The report, once every file is read (the page reads what is pending first, within a few seconds)."""
    for _ in range(60):
        r = get(s, f"/AppDocuments/Mentions/{doc_id}" + ("?obsolete=true" if obsolete else ""))
        soup = BeautifulSoup(r.text, "html.parser")
        if r.status_code == 200 and soup.select_one("#mentionsProgress") is None:
            return soup
        time.sleep(2)
    return soup


def rows(soup, table):
    t = soup.select_one(f"#{table}")
    return t.select("tbody tr") if t else []


qm = login(QM)
soup = report(qm, target)
check("report opens for a Quality Manager", soup.select_one("#mentionsSummary") is not None)
check("disclaimer shown", soup.select_one("#mentionsDisclaimer") is not None)

docs = {int(tr["data-id"]) for tr in rows(soup, "mentionDocs")}
check("Word file found (number split over runs)", d_word in docs, docs)
check("PDF found (number over a line break), draft included", d_pdf in docs)
check("lower case and en dashes found", d_case in docs)
check("near misses are not mentions (SOP-0010, XSOP-001, SOP-001-F01)", d_near not in docs)
check("the document's own versions are left out", target not in docs and target1 not in docs)
check("deleted document left out", d_del not in docs)
check("obsolete version of another document hidden by default", d_obs not in docs)
check("…and counted as hidden", soup.select_one("#hiddenObsolete") is not None)
check("one row per file (mentioned twice)", [int(tr["data-id"]) for tr in rows(soup, "mentionDocs")].count(d_word) == 1)
status_pdf = [tr for tr in rows(soup, "mentionDocs") if int(tr["data-id"]) == d_pdf]
check("status shown (draft)", status_pdf and status_pdf[0].select("td")[3].get_text(strip=True) != "")

soup_obs = report(qm, target, obsolete=True)
check("Include obsolete versions lists it", d_obs in {int(tr["data-id"]) for tr in rows(soup_obs, "mentionDocs")})

atts = {(tr["data-controller"], int(tr["data-id"])): tr for tr in rows(soup, "mentionAtts")}
def kind(ctrl, rid):
    tr = atts.get((ctrl, rid)); return tr["data-kind"] if tr else None
check(".xlsx in a deviation found, an event", kind("Deviations", dev) == "Event", list(atts))
check(".pptx in an audit found", ("Audits", aud) in atts)
check(".ods in an approved product: in use", kind("Products", prod) == "InUse")
check(".odp in an obsolete product: event (ended)", kind("Products", prod_old) == "Event")
check(".csv in a cancelled supplier: event (ended)", kind("Suppliers", sup) == "Event")
ri_rows = [tr for tr in rows(soup, "mentionAtts") if tr["data-controller"] == "RegulatoryIntelligence" and int(tr["data-id"]) == ri]
check("regulatory dossier: current cycle in use, earlier cycle event", sorted(tr["data-kind"] for tr in ri_rows) == ["Event", "InUse"], [tr["data-kind"] for tr in ri_rows])
dev_rows = [tr for tr in rows(soup, "mentionAtts") if tr["data-controller"] == "Deviations"]
check("deleted attachment and unreadable files not listed (only the .xlsx)", len(dev_rows) == 1, len(dev_rows))
links = rows(soup, "mentionLinks")
check("master-data link listed", any(tr["data-controller"] == "Products" and int(tr["data-id"]) == prod for tr in links))
ns = soup.select_one("#countNotSearched")
check("files not searched counted", ns is not None and re.search(r"\d+", ns.get_text()) and int(re.search(r"\d+", ns.get_text()).group()) >= len(nots))
idx = {r["SourceId"]: r["Status"] for r in q("select SourceId, Status from FileTextIndex where Source='DeviationAttachment'")}
check("image and archive: not searched (type)", idx.get(nots_ids["image.png"]) == 2 and idx.get(nots_ids["archive.zip"]) == 2)
check("damaged PDF: could not be read", idx.get(nots_ids["broken.pdf"]) == 4)
check("PDF without text: no text", idx.get(nots_ids["scan.pdf"]) == 1)
check("archive bomb stopped: could not be read", idx.get(nots_ids["bomb.docx"]) == 4)

# Excel: every row and the not-searched list
r = get(qm, f"/AppDocuments/ExportMentions/{target}")
z = zipfile.ZipFile(io.BytesIO(r.content)); xml = "".join(z.read(n).decode("utf-8", "ignore") for n in z.namelist() if n.endswith(".xml"))
check("Excel export", r.status_code == 200 and f"DEV-{run}" in xml and f"{P}-WI-1" in xml and f"PRD-{run}" in xml and "bomb.docx" in xml)

# access: an Operations User may not open audits — number, type and status only; every link shown opens
ou = login(OU)
soup_ou = report(ou, target)
aud_tr = [tr for tr in rows(soup_ou, "mentionAtts") if tr["data-controller"] == "Audits"]
check("no access: audit listed", len(aud_tr) == 1)
check("no access: number not a link, no title, no file", aud_tr and aud_tr[0]["data-may-open"] == "false" and aud_tr[0].select_one("a") is None
      and "secret title" not in aud_tr[0].get_text() and "audit-report.pptx" not in aud_tr[0].get_text())
dead = []
for a in soup_ou.select("a.mention-link"):
    rr = get(ou, a["href"], allow_redirects=False)
    if rr.status_code != 200: dead.append((a["href"], rr.status_code))
check("every link shown to the Operations User opens", not dead, dead)
# who to ask about a record the person may not open: the assigned person, else the record's named person, else the
# Quality Managers (deactivated people skipped); never the title
def contact(soup, table, controller, rid):
    tr = [t for t in rows(soup, table) if t.get("data-controller", "AppDocuments") == controller and int(t["data-id"]) == rid]
    c = tr[0].select_one(".mention-contact") if tr else None
    return c.get_text(" ", strip=True) if c else None
check("contact: draft -> its author", "Mia Manager" in (contact(soup_ou, "mentionDocs", "AppDocuments", d_pdf) or ""), contact(soup_ou, "mentionDocs", "AppDocuments", d_pdf))
c0 = contact(soup_ou, "mentionAtts", "Audits", aud) or ""
check("contact: nobody named -> the Quality Managers", "Quality Manager" in c0 and "Mia Manager" in c0, c0)
ASG = f"{P}.asg@e2e.local"; ensure_user(ASG, ["QualityUser"], "Ada", "Assignee")
asg = q1("select Id from AspNetUsers where NormalizedEmail=?", (ASG.upper(),))["Id"]
exec_sql("""insert into TaskAssignments (Module, RecordId, Stage, AssignedToUserId, AssignedBy, AssignedOn, StartedOn, IsCurrent)
            values ('Audits', ?, 0, ?, 'e2e', datetime('now'), datetime('now'), 1)""", (aud, asg))
c1 = contact(report(ou, target), "mentionAtts", "Audits", aud) or ""
check("contact: assigned person named", "Ada Assignee" in c1 and "Quality Manager" not in c1 and "secret title" not in c1, c1)
note_ou = BeautifulSoup(get(ou, f"/AppDocuments/MentionsNote/{target}").text, "html.parser")
check("contact: also in the Obsolete note", any("Ada Assignee" in li.get_text() for li in note_ou.select("#mentionsNote li")))
exec_sql("update AspNetUsers set LockoutEnd='9999-12-31 00:00:00+00:00' where Id=?", (asg,))
c2 = contact(report(ou, target), "mentionAtts", "Audits", aud) or ""
check("contact: deactivated person skipped", "Ada Assignee" not in c2 and "Quality Manager" in c2, c2)
exec_sql("update TaskAssignments set IsCurrent=0 where Module='Audits' and RecordId=?", (aud,))
check("draft of another author: number only", any(int(tr["data-id"]) == d_pdf and tr["data-may-open"] == "false" and tr.select_one("a") is None
                                                  for tr in rows(soup_ou, "mentionDocs")))
# the document box searches as you type (number or title, any case), a page at a time, within what the person may see
def pick(sess, q, page=1):
    return get(sess, f"/AppDocuments/MentionDocuments?q={requests.utils.quote(q)}&page={page}").json()
tnum, ttitle = (lambda r: (r["DocumentId"], r["Title"]))(q1("select DocumentId, Title from AppDocument where Id=?", (target,)))
pnum = q1("select DocumentId from AppDocument where Id=?", (d_pdf,))["DocumentId"]
hits = pick(qm, tnum.lower())["results"]
check("box: number found, any case", any(h["text"].startswith(tnum + " ") for h in hits), hits[:3])
check("box: one entry per number", sum(h["text"].startswith(tnum + " ") for h in hits) == 1)
check("box: title found", any(h["text"].startswith(tnum + " ") for h in pick(qm, ttitle[2:12].upper())["results"]))
check("box: nothing found is an empty list", pick(qm, "zz-no-such-document-zz")["results"] == [])
first = pick(qm, "")
check("box: at most 20 a page, more flagged", len(first["results"]) <= 20 and first["pagination"]["more"] == (len({r["DocumentId"] for r in q("select DocumentId from AppDocument where IsDeleted=0")}) > 20))
for i in range(22): document(f"{P}-PG-{i:02d}", 1.0, 5, docx([["page test"]]))
p1, p2 = pick(qm, f"{P}-PG-"), pick(qm, f"{P}-PG-", 2)
check("box: 22 matches = 20 on page 1 (more) + 2 on page 2", len(p1["results"]) == 20 and p1["pagination"]["more"]
      and len(p2["results"]) == 2 and not p2["pagination"]["more"] and not ({h["id"] for h in p1["results"]} & {h["id"] for h in p2["results"]}))
check("box: Operations User does not get another author's draft", not any(h["text"].startswith(pnum + " ") for h in pick(ou, pnum)["results"]))
page = BeautifulSoup(get(qm, f"/AppDocuments/Mentions/{target}").text, "html.parser")
opt = page.select_one("#mentionDoc option[selected]")
check("box: chosen document shown, no full list in the page", opt is not None and opt["value"] == str(target) and len(page.select("#mentionDoc option")) == 2)
check("menu entry for everyone", BeautifulSoup(get(ou, "/").text, "html.parser").select_one("#menuDocumentMentions") is not None)

# the note in the Obsolete window: information only, no obsolete versions, disclaimer
note = BeautifulSoup(get(qm, f"/AppDocuments/MentionsNote/{target}").text, "html.parser")
items = note.select("#mentionsNote li")
check("Obsolete note lists mentions", int(note.select_one("#mentionsNote")["data-count"]) >= 5 and len(items) <= 10)
docli = [li for li in items if li.get("data-source") == "doc"]
check("Obsolete note shows each document's title", docli and all(q1("select Title from AppDocument where Id=?", (int(li["data-id"]),))["Title"] in li.get_text() for li in docli))
check("Obsolete note leaves out obsolete versions", not any(li.get("data-source") == "doc" and int(li["data-id"]) == d_obs for li in items))
check("Obsolete note links the full report", note.select_one("#mentionsNoteReport") is not None)
details = BeautifulSoup(get(qm, f"/AppDocuments/Details/{target}").text, "html.parser")
check("document page: button and note host", details.select_one("#mentionsBtn") is not None
      and details.select_one(f".lazy-note[data-url*='MentionsNote/{target}']") is not None)

# a new version's references: withdrawn and not-yet-in-force documents flagged, in force not
w = document(f"{P}-OLD-9", 1.0, 3, docx([["withdrawn"]]))
n = document(f"{P}-NEW-9", 0.01, 0, docx([["draft"]]), approved=False)
e = document(f"{P}-EFF-9", 1.0, 5, docx([["in force"]]))
draft = document(f"{P}-CHK-9", 0.01, 0, docx([[f"Refs: {P.upper()}-OLD-9, {P.upper()}-NEW-9 and {P.upper()}-EFF-9."]]), approved=False)
rc = BeautifulSoup(get(qm, f"/AppDocuments/ReferenceCheck/{draft}").text, "html.parser")
flagged = {li["data-number"] for li in rc.select("#referenceCheck li")}
check("reference check: withdrawn and not-yet-in-force flagged, in force not", flagged == {f"{P}-OLD-9", f"{P}-NEW-9"}, flagged)
scan = document(f"{P}-SCN-9", 0.01, 0, pdf([]), ".pdf", approved=False)
rc2 = BeautifulSoup(get(qm, f"/AppDocuments/ReferenceCheck/{scan}").text, "html.parser")
check("reference check: unreadable file said so", rc2.select_one("#referenceCheck")["data-count"] == "-1")

# a number too short to search
short = document(f"Q{run[:1]}", 1.0, 5, docx([["x"]]))
check("too-short number explained", report(qm, short).select_one("#mentionsTooShort") is not None)

summary()
