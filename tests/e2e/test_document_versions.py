#!/usr/bin/env python3
"""Document versions and the training records that follow them (1.4.0 review findings, 2026-12-05):
only one version is ever Effective (an older Effective version is superseded even when the revision came from an
Approved, not yet Effective, version); a revision withdrawn before it takes over puts the old version's training
requirements back in force; proposals on a version no longer in force are withdrawn; a requirement change waiting
when a new version is started is withdrawn; approving through the old Details route is refused; a training whose
trainees were all removed is not completed and does not make its document Effective."""
import sys, uuid
from e2e_lib import *

P = "dv" + uuid.uuid4().hex[:5]
QM, QM2, OPS = f"{P}.qm@e2e.local", f"{P}.qm2@e2e.local", f"{P}.ops@e2e.local"
ids = {QM: ensure_user(QM, ["QualityManager"], "Vera", "Manager"), QM2: ensure_user(QM2, ["QualityManager"], "Vic", "Manager"),
       OPS: ensure_user(OPS, ["OperationsUser"], "Otis", "Ops")}
exec_sql("update SystemSettings set EnforceFourEyes=0")
qm = login(QM)


def version(number, v, status, training=0, generated_from=None, locked=0):
    exec_sql("""insert into AppDocument (DocumentId, Title, Description, Version, FileType, FileExtension, AuthoredBy, AuthoredOn,
                IsLocked, IsDeleted, Status, TrainingRequired, PeriodicReviewRequired, IsExternal, RetentionExtended, Content,
                Category, DocType, GeneratedFrom, ApprovedBy, ApprovedOn, IssuedOn)
                values (?,?,'e2e',?,'text/plain','.txt',?,datetime('now'),?,0,?,?,0,0,0,?,0,2,?,?,?,?)""",
             (number, f"{P} {number}", v, QM2, locked, status, training, b"x", str(generated_from) if generated_from else None,
              QM if status in (1, 5) else None, *(["2026-01-01"] * 2 if status in (1, 5) else [None, None])))
    return q1("select Id from AppDocument where DocumentId=? and Version=?", (number, v))["Id"]


def line(doc, role, t, open_=True):
    exec_sql("insert into TrainingRoleRequirement (AppDocumentId, RoleName, TrainingType, InForceFrom, InForceTo, CreatedOn, CreatedBy) values (?,?,?,datetime('now','-1 day'),?,datetime('now'),?)",
             (doc, role, t, None if open_ else "2026-01-02", QM))


def approve(doc, groups=None):
    data = {"InputEmail": QM, "InputPassword": PW}
    for i, (name, t, role) in enumerate(groups or []):
        data.update({f"TrainingGroups[{i}].Name": name, f"TrainingGroups[{i}].TrainingType": t, f"TrainingGroups[{i}].SelectedRoles": role})
    return post_form(qm, f"/AppDocuments/Approve/{doc}", f"/AppDocuments/Approve/{doc}", data)


status = lambda d: q1("select Status from AppDocument where Id=?", (d,))["Status"]

# 1. v1 Effective → v2 Approved (training running) → v3 revised from v2, approved without training → v1 and v2 Obsolete
n1 = f"{P}-A"
a1 = version(n1, 1.0, 5, locked=1)
a2 = version(n1, 2.0, 1, generated_from=a1, locked=1)
a3 = version(n1, 2.01, 4, generated_from=a2)
approve(a3)
check("only one Effective version: v3 Effective, v2 and v1 (older Effective) both Obsolete",
      status(a3) == 5 and status(a2) == 3 and status(a1) == 3, (status(a1), status(a2), status(a3)))
check("the older Effective version has a Superseded audit line",
      q1("select 1 from DocumentAuditLog where AppDocumentId=? and Action='Superseded'", (a1,)))

# 2. a revision approved then made obsolete before taking over: v1's requirements back in force
n2 = f"{P}-B"
b1 = version(n2, 1.0, 5, training=1, locked=1)
line(b1, "OperationsUser", 2)
b2 = version(n2, 1.01, 4, training=1, generated_from=b1)
exec_sql("insert into TrainingRoleRequirement (AppDocumentId, RoleName, TrainingType, CreatedOn, CreatedBy) values (?, 'OperationsUser', 2, datetime('now'), ?)", (b2, QM))
approve(b2, [(f"{P} b2", "2", "OperationsUser")])
open_b1 = lambda: q1("select count(*) n from TrainingRoleRequirement where AppDocumentId=? and InForceFrom is not null and InForceTo is null", (b1,))["n"]
check("revision approved: the old version's requirements closed", status(b2) == 1 and open_b1() == 0, (status(b2), open_b1()))
post_form(qm, f"/AppDocuments/ObsoleteDocument/{b2}", f"/AppDocuments/Details/{b2}",
          {"id": b2, "InputEmail": QM, "InputPassword": PW, "ObsoleteReason": "e2e withdrawn revision"})
check("revision made obsolete: the old version's requirements back in force", status(b2) == 3 and open_b1() == 1, (status(b2), open_b1()))
check("revision made obsolete: its open trainings cancelled",
      not q1("select 1 from Training where PolicyId=? and Status not in (1,4)", (b2,)))

# 3. a proposal on a version replaced by a new Effective version is withdrawn
n3 = f"{P}-C"
c1 = version(n3, 1.0, 5, training=1, locked=1)
exec_sql("insert into TrainingProposal (AppDocumentId, TraineeId, RoleName, Reason, TrainingType, Status, CreatedOn) values (?,?,'OperationsUser',0,2,0,datetime('now'))",
         (c1, ids[OPS]))
c2 = version(n3, 1.01, 4, generated_from=c1)
approve(c2)
check("proposal on the superseded version withdrawn",
      q1("select Status from TrainingProposal where AppDocumentId=? and TraineeId=?", (c1, ids[OPS]))["Status"] == 3)

# 4. a requirement change waiting on v1 when v2 is started: withdrawn
n4 = f"{P}-D"
d1 = version(n4, 1.0, 5, training=1)
line(d1, "OperationsUser", 1)
exec_sql("update AppDocument set ReasonForChange='first issue' where Id=?", (d1,))
exec_sql("insert into TrainingRequirementChange (AppDocumentId, ProposedJson, Reason, Status, PreparedById, PreparedOn) values (?, '[]', 'e2e', 0, ?, datetime('now'))",
         (d1, ids[QM2]))
page = get(login(QM2), f"/AppDocuments/Edit/{d1}").text
fields = form_fields(page, "/AppDocuments/Edit") or {}
check("new-version form does not pre-fill the old reason", not fields.get("ReasonForChange"))
post_form(login(QM2), f"/AppDocuments/Edit/{d1}", f"/AppDocuments/Edit/{d1}", dict(fields, ReasonForChange=""))
check("new version without a reason refused", q1("select count(*) n from AppDocument where DocumentId=?", (n4,))["n"] == 1)
fields["ReasonForChange"] = "e2e new version"
post_form(login(QM2), f"/AppDocuments/Edit/{d1}", f"/AppDocuments/Edit/{d1}", fields)
check("new version started", q1("select count(*) n from AppDocument where DocumentId=?", (n4,))["n"] == 2)
_a = q1("select a.FromStatus, a.PerformedBy from DocumentAuditLog a join AppDocument d on d.Id=a.AppDocumentId where d.DocumentId=? and a.Action='New version drafted'", (n4,))
check("audit: new version drafted from Effective (was always logged as Approved)", _a and _a["FromStatus"] == "Effective" and _a["PerformedBy"] == QM2, _a)
check("the waiting requirement change on the old version withdrawn",
      q1("select Status from TrainingRequirementChange where AppDocumentId=?", (d1,))["Status"] == 3)

# 5. approving through the old Details route is refused (sent to the Approve page), nothing changes
n5 = f"{P}-E"
e1 = version(n5, 0.01, 4)
r = post_form(qm, f"/AppDocuments/Details/{e1}", f"/AppDocuments/Details/{e1}",
              {"status": "Approved", "InputEmail": QM, "InputPassword": PW})
check("old approval route: redirected to the Approve page, document unchanged",
      r.status_code in (301, 302) and "/AppDocuments/Approve/" in r.headers.get("Location", "") and status(e1) == 4)

# 6. every trainee removed from an approval training: not Completed, document stays Approved
n6 = f"{P}-F"
f1 = version(n6, 1.0, 1, training=1)
exec_sql("""insert into Training (TrainingId, Name, Description, CreatedOn, PolicyId, PolicyTitle, Status, IsDeleted, RetentionExtended, TrainingType, SourceDocumentVersion)
            values (?,?, 'e2e', datetime('now'), ?, 'x', 0, 0, 0, 1, 1.0)""", (f"{P}-T", f"{P} training", f1))
tf = q1("select Id from Training where TrainingId=?", (f"{P}-T",))["Id"]
exec_sql("insert into DocumentTrainingRequirement (DocumentId, DocumentVersion, TrainingId, CreatedOn, CreatedBy) values (?,1.0,?,datetime('now'),?)", (f1, tf, QM))
exec_sql("insert into UserTraining (TraineeId, TrainingId, Status) values (?,?,0)", (ids[OPS], tf))
post_form(qm, f"/Trainings/Edit/{tf}", f"/Trainings/Edit/{tf}",
          {"Id": tf, "TrainingId": f"{P}-T", "Name": f"{P} training", "Description": "e2e", "TrainerId": "", "removalReason": "e2e nobody needed"})
check("all trainees removed: the trainee row cancelled", q1("select Status from UserTraining where TrainingId=?", (tf,))["Status"] == 5)
check("all trainees removed: training not Completed, document still Approved",
      q1("select Status from Training where Id=?", (tf,))["Status"] != 1 and status(f1) == 1,
      (q1("select Status from Training where Id=?", (tf,))["Status"], status(f1)))

# 6. the reject route only rejects: a posted status other than Rejected is refused, the document unchanged
nR = f"{P}-R"
r1 = version(nR, 1.0, 4)
post_form(qm, f"/AppDocuments/Details/{r1}", f"/AppDocuments/Details/{r1}",
          {"id": r1, "status": "Effective", "RejectionReason": "tampered", "InputEmail": QM, "InputPassword": PW})
check("reject route: a posted status Effective is refused, the document stays Under Review", status(r1) == 4, status(r1))
post_form(qm, f"/AppDocuments/Details/{r1}", f"/AppDocuments/Details/{r1}",
          {"id": r1, "status": "Rejected", "RejectionReason": "not good", "InputEmail": QM, "InputPassword": PW})
check("reject route: a real rejection works", status(r1) == 2, status(r1))

# 7. rejecting a revision of an EFFECTIVE version unlocks that version (it could not be revised again before)
nE = f"{P}-E"
e1 = version(nE, 1.0, 5, locked=1)
e2 = version(nE, 1.01, 4, generated_from=e1)
post_form(qm, f"/AppDocuments/Details/{e2}", f"/AppDocuments/Details/{e2}",
          {"id": e2, "status": "Rejected", "RejectionReason": "rework", "InputEmail": QM, "InputPassword": PW})
check("rejected revision of an Effective version: the version is unlocked again",
      status(e2) == 2 and q1("select IsLocked from AppDocument where Id=?", (e1,))["IsLocked"] == 0,
      (status(e2), q1("select IsLocked from AppDocument where Id=?", (e1,))["IsLocked"]))

# 8. an approved change removed every requirement; a draft revision is then deleted: the removed lines stay closed
nC = f"{P}-C2"
c1 = version(nC, 1.0, 5, training=1, locked=1)
line(c1, "OperationsUser", 1, open_=False)   # closed by an approved requirement change, nothing in force
c2 = version(nC, 1.01, 0, training=1, generated_from=c1)
adm = login(PURE_ADMIN)
post_form(adm, f"/AppDocuments/Delete/{c2}", f"/AppDocuments/Delete/{c2}", {"id": c2})
check("deleting a draft revision: the version it came from is unlocked",
      q1("select IsDeleted from AppDocument where Id=?", (c2,))["IsDeleted"] == 1
      and q1("select IsLocked from AppDocument where Id=?", (c1,))["IsLocked"] == 0)
check("…and requirements removed by an approved change are NOT put back in force",
      q1("select count(*) n from TrainingRoleRequirement where AppDocumentId=? and InForceTo is null", (c1,))["n"] == 0)

# Register: the Source column says In-house / External (never blank); the Excel export has it, and no blank cells
import io, re as _re, zipfile as _zf, html as _h
from bs4 import BeautifulSoup as _BS
_page = get(login(QM2), "/AppDocuments").text
_rows = [tr for tr in _BS(_page, "html.parser").select("table tbody tr") if f"{P}-D" in tr.get_text()]
_src = [tr.find_all("td")[10] for tr in _rows]
check("register: Source column says In-house for a document written in MintQMS",
      _src and all(is_any(td.get_text(strip=True), "In-house") and td.get("data-search") == "false" for td in _src),
      [td.get_text(strip=True) for td in _src])
check("register: column heading is 'Source'", any(f">{w}<" in _page.replace(" ", "") for w in any_language("Source")))
_x = get(login(QM2), "/AppDocuments/ExportRegister")
_z = _zf.ZipFile(io.BytesIO(_x.content))
_sheet = _h.unescape(_z.read("xl/worksheets/sheet1.xml").decode())
_strings = _h.unescape(_z.read("xl/sharedStrings.xml").decode()) if "xl/sharedStrings.xml" in _z.namelist() else ""
check("export: Source column with In-house", has(_strings + _sheet, "Source") and has(_strings + _sheet, "In-house"))
_empty = [c for c in _re.findall(r"<c r=\"([A-Z]+\d+)\"[^>]*/>", _sheet)]
check("export: no blank cells (— where there is no value)", not _empty, _empty[:10])
check("export: Generated From shows the earlier version's number, not an internal id",
      f"{n4} v1.00" in _strings + _sheet)

exec_sql("update SystemSettings set EnforceFourEyes=1")
sys.exit(summary())
