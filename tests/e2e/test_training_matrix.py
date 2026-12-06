#!/usr/bin/env python3
"""Training requirements per document, proposed trainings, retraining and the Training Matrix (1.4.0).

Covers: who may edit a draft's requirements table and when; the approval form pre-filled from the table, the
approval signature putting it in force (and the roles picked in the groups when the table is empty); trainee rows
remember the role they came through; a new person in a required role is proposed (Training → To confirm), prepared
by a Trainer and confirmed or declined by a Quality Manager / Authorised Person with an e-signature (four-eyes:
not whoever raised or prepared it); a declined proposal is not proposed again; a confirmed proposal does not hold
back the document's Effective status; taking a role away cancels only the rows that came through it; changes to a
live document's requirements (prepared, approved / rejected with e-signature, four-eyes, history); "full training
missing"; retraining; the matrix pages and Excel export; the Administrator no longer completes trainings or
verifies competency; a new version starts with a copy of the requirements.
"""
import io, re
from bs4 import BeautifulSoup
from e2e_lib import *

PFX = "tm" + uuid.uuid4().hex[:6]
AP_DESC = 'The person legally responsible for certifying batches for release under the applicable GMP rules (called, for example, Authorised Person or Qualified Person, depending on the country). The only role that certifies or rejects batches and issues release certificates. Also a senior quality approver with the same approval rights as a Quality Manager for quality records (except approving audits), documents, suppliers, reference data and training.'   # role descriptions (Data/SeedData.cs), checked in any language
ADM_DESC = "Technical system role: manages users, their roles and system settings, and can read every module. Does no GMP work: does not create, edit, submit, send back, accept, approve, reject, close or certify records, author documents, or run trainings. Only at the Quality Manager's written request: deletes records, re-opens closed records and disposes of data."
QM1, QM2, AP1, TR = (f"{PFX}.{n}@e2e.local" for n in ("qm1", "qm2", "ap1", "tr"))
OPS1, OPS2, OPS3, OPS4 = (f"{PFX}.{n}@e2e.local" for n in ("ops1", "ops2", "ops3", "ops4"))
QU1, X1, RO, AUD = (f"{PFX}.{n}@e2e.local" for n in ("qu1", "x1", "ro", "aud"))
ids = {
    QM1: ensure_user(QM1, ["QualityManager"], "Quinn", "Manager"), QM2: ensure_user(QM2, ["QualityManager"], "Quentin", "Manager"),
    AP1: ensure_user(AP1, ["AuthorisedPerson"], "Ada", "Person"), TR: ensure_user(TR, ["Trainer"], "Tara", "Trainer"),
    OPS1: ensure_user(OPS1, ["OperationsUser"], "Olga", "One"), OPS2: ensure_user(OPS2, ["OperationsUser"], "Owen", "Two"),
    QU1: ensure_user(QU1, ["QualityUser"], "Una", "Quality"), X1: ensure_user(X1, ["CommercialUser"], "Xavi", "Named"),
    RO: ensure_user(RO, ["ReadOnly"], "Rae", "Only"), AUD: ensure_user(AUD, ["Auditor"], "Abe", "Auditor"),
}
# OPS3 / OPS4 exist without roles; they get OperationsUser later (that is what makes MintQMS propose).
ids[OPS3] = ensure_user(OPS3, [], "Otto", "Three")
ids[OPS4] = ensure_user(OPS4, [], "Omar", "Four")
OPS5, OPS6 = f"{PFX}.ops5@e2e.local", f"{PFX}.ops6@e2e.local"
ids[OPS5] = ensure_user(OPS5, [], "Ola", "Five")
ids[OPS6] = ensure_user(OPS6, [], "Oren", "Six")
exec_sql("update SystemSettings set EnforceFourEyes=1")

_sessions = {}
def as_user(e):
    if e not in _sessions:
        _sessions[e] = login(e)
    return _sessions[e]

def denied(r):
    return r.status_code == 403 or (r.status_code in (301, 302) and "AccessDenied" in r.headers.get("Location", ""))

def alerts(html):
    return " ".join(e.get_text(" ", strip=True) for e in BeautifulSoup(html, "html.parser").select(".alert-danger, .alert-success"))

def follow(s, r):
    return get(s, r.headers["Location"]).text if r.status_code in (301, 302) else r.text

def make_doc(title, status=0, author=QU1, training=1):
    did = f"{PFX}-{title}"
    exec_sql("""insert into AppDocument (DocumentId, Title, Description, Version, FileType, FileExtension, AuthoredBy, AuthoredOn,
                IsLocked, IsDeleted, Status, TrainingRequired, PeriodicReviewRequired, IsExternal, RetentionExtended, Content, FileHash)
                values (?,?,?,0.01,'text/plain','.txt',?,datetime('now'),0,0,?,?,0,0,0,?,?)""",
             (did, f"{PFX} {title}", "e2e", author, status, training, b"e2e", None))
    return q1("select Id from AppDocument where DocumentId=? order by Id desc", (did,))["Id"]

def lines(doc, draft):
    cond = "InForceFrom is null" if draft else "InForceFrom is not null and InForceTo is null"
    return {r["RoleName"]: r["TrainingType"] for r in q(f"select * from TrainingRoleRequirement where AppDocumentId=? and {cond}", (doc,))}

def edit_req(s, doc, req, reason=None):
    data = {f"req[{k}]": v for k, v in req.items()}
    if reason is not None:
        data["reason"] = reason
    return post_form(s, f"/TrainingRequirements/Edit/{doc}", f"/AppDocuments/Details/{doc}", data)

ROLES = [r["Name"] for r in q("select Name from AspNetRoles order by Name")]
def set_roles(email, roles, active=True):
    uid = ids[email]
    data = {"UserId": str(uid), "IsActive": "true" if active else "false", "APQualification": ""}
    for i, r in enumerate(ROLES):
        data[f"Roles[{i}].RoleName"] = r
        data[f"Roles[{i}].IsSelected"] = "true" if r in roles else "false"
    return post_form(as_user(ADMIN), "/AppUsers/ManageRoles", f"/AppUsers/ManageRoles?userId={uid}", data)

def proposals(doc, email, status=None):
    sql = "select * from TrainingProposal where AppDocumentId=? and TraineeId=?" + (" and Status=?" if status is not None else "")
    return q(sql, (doc, ids[email]) + ((status,) if status is not None else ()))

# ── 1. draft table: who may edit ─────────────────────────────────────────────────────────────────────
D1 = make_doc("SOP1")
r = edit_req(as_user(QU1), D1, {"OperationsUser": 2, "QualityUser": 1, "NoSuchRole": 1})
check("draft: the author saves the table", lines(D1, True) == {"OperationsUser": 2, "QualityUser": 1}, lines(D1, True))
check("draft: unknown role ignored", "NoSuchRole" not in lines(D1, True))
check("draft: audit line", q1("select 1 from DocumentAuditLog where AppDocumentId=? and Action='Training Requirements Edited'", (D1,)))
check("draft: a Read-Only user cannot edit", denied(get(as_user(RO), f"/TrainingRequirements/Edit/{D1}", allow_redirects=False)))
check("draft: an Operations user (not the author) cannot edit", denied(get(as_user(OPS1), f"/TrainingRequirements/Edit/{D1}", allow_redirects=False)))
check("draft: a Trainer can open the editor", get(as_user(TR), f"/TrainingRequirements/Edit/{D1}").status_code == 200)
page = get(as_user(QU1), f"/AppDocuments/Details/{D1}").text
check("document page shows the requirements box", 'id="trainingRequirementsBox"' in page)

exec_sql("update AppDocument set Status=4 where Id=?", (D1,))   # Under Review
check("under review: the table is read-only", denied(get(as_user(QU1), f"/TrainingRequirements/Edit/{D1}", allow_redirects=False)))

# ── 2. approval: pre-filled groups, requirements go into force, rows remember their role ────────────
html = get(as_user(QM1), f"/AppDocuments/Approve/{D1}").text
soup = BeautifulSoup(html, "html.parser")
groups = {}
for i in range(4):
    sel = soup.find("select", {"name": f"TrainingGroups[{i}].TrainingType"})
    if not sel:
        break
    opt = sel.find("option", selected=True)
    groups[i] = (opt["value"], sorted(c["value"] for c in soup.find_all("input", {"name": f"TrainingGroups[{i}].SelectedRoles"}) if c.has_attr("checked")))
check("approval form: one group per training type, roles ticked from the table",
      sorted(groups.values()) == [("1", ["QualityUser"]), ("2", ["OperationsUser"])], groups)
check("approval form: says it is pre-filled", 'id="requirementsPrefill"' in html)
data = {"DocumentId": D1, "InputEmail": QM1, "InputPassword": PW}
for i, (t, roles) in groups.items():
    data[f"TrainingGroups[{i}].Name"] = f"{PFX} group {i}"
    data[f"TrainingGroups[{i}].TrainingType"] = t
    data[f"TrainingGroups[{i}].SelectedRoles"] = roles
    if t == "2":
        data[f"TrainingGroups[{i}].TrainerId"] = str(ids[TR])
    else:
        data[f"TrainingGroups[{i}].SelectedUserIds"] = [str(ids[X1])]   # someone picked by name
bad = {k: v for k, v in data.items() if k != "DocumentId"}   # the real form sends no DocumentId
bad["InputPassword"] = "wrong-password"
r = post_form(as_user(QM1), f"/AppDocuments/Approve/{D1}", f"/AppDocuments/Approve/{D1}", bad)
check("approval: after a wrong password the form still posts to this document (not Approve/0)",
      f'action="/AppDocuments/Approve/{D1}"' in r.text, re.findall(r'action="/AppDocuments/Approve/[^"]*"', r.text))
r = post_form(as_user(QM1), f"/AppDocuments/Approve/{D1}", f"/AppDocuments/Approve/{D1}", data)
check("approval signed", q1("select Status from AppDocument where Id=?", (D1,))["Status"] == 1, alerts(follow(as_user(QM1), r)))
check("approval: requirements in force", lines(D1, False) == {"OperationsUser": 2, "QualityUser": 1} and not lines(D1, True), lines(D1, False))
rows = {r["Email"]: r for r in q("""select u.Email, ut.* from UserTraining ut join AspNetUsers u on u.Id=ut.TraineeId
                                     join DocumentTrainingRequirement d on d.TrainingId=ut.TrainingId where d.DocumentId=?""", (D1,))}
check("approval: rows remember the role they came through",
      rows.get(OPS1, {})["AssignedViaRole"] == "OperationsUser" and rows.get(QU1, {})["AssignedViaRole"] == "QualityUser"
      and rows.get(X1) is not None and rows[X1]["AssignedViaRole"] is None, {k: v["AssignedViaRole"] for k, v in rows.items()})
check("approval: nobody in the roles is proposed (all in the cycle)", not q("select 1 from TrainingProposal where AppDocumentId=?", (D1,)))

# ── 3. a new person in a required role is proposed; prepare and confirm ─────────────────────────────
set_roles(OPS3, ["OperationsUser"])
p3 = proposals(D1, OPS3, 0)
check("role added: MintQMS proposes the document's training (full type: Competency)",
      len(p3) == 1 and p3[0]["TrainingType"] == 2 and p3[0]["RoleName"] == "OperationsUser", [dict(x) for x in p3])
home = get(as_user(QM1), "/").text
check("Home tells the Quality Manager", 'id="trainingProposalsNotice"' in home)
check("Home: not shown to an Operations user", 'id="trainingProposalsNotice"' not in get(as_user(OPS1), "/").text)
grp = BeautifulSoup(get(as_user(TR), "/TrainingProposals").text, "html.parser")
line = grp.select_one(f"#proposalGroups tr[data-doc='{D1}']")
check("To confirm: one line per document with how many wait", line is not None and line.select("td")[1].get_text(strip=True).isdigit()
      and int(line.select("td")[1].get_text(strip=True)) >= len(p3), line and line.get_text(" ", strip=True)[:120])
check("To confirm: the grouped list does not load every row", 'data-proposal=' not in str(grp))
lst = get(as_user(TR), f"/TrainingProposals?documentId={D1}").text
check("To confirm: a document's list — a Trainer sees it and Prepare selected, but no confirm buttons",
      f'data-proposal="{p3[0]["Id"]}"' in lst and 'id="confirmBtn"' not in lst and 'id="prepareBtn"' in lst)
check("To confirm: an Operations user cannot open it", denied(get(as_user(OPS1), "/TrainingProposals", allow_redirects=False)))
pid = p3[0]["Id"]
due = (q1("select date('now','+20 days') d")["d"])
post_form(as_user(TR), f"/TrainingProposals/Prepare/{pid}", "/TrainingProposals",
          {"trainingType": 2, "trainerId": str(ids[TR]), "dueDate": due, "note": "e2e prepared"})
p = q1("select * from TrainingProposal where Id=?", (pid,))
check("Trainer prepares: trainer, due date, note, preparer recorded",
      p["TrainerId"] == str(ids[TR]) and str(p["DueDate"]).startswith(due) and p["PreparedById"] == ids[TR], dict(p))
check("a Trainer cannot confirm", denied(post_form(as_user(TR), "/TrainingProposals/Confirm", "/TrainingProposals",
                                                    {"ids": pid, "InputEmail": TR, "InputPassword": PW})))
post_form(as_user(QM1), "/TrainingProposals/Confirm", "/TrainingProposals", {"ids": pid, "InputEmail": QM1, "InputPassword": "wrong"})
check("confirm: wrong password refused", q1("select Status from TrainingProposal where Id=?", (pid,))["Status"] == 0)
post_form(as_user(QM1), "/TrainingProposals/Confirm", "/TrainingProposals", {"ids": pid, "InputEmail": QM1, "InputPassword": PW})
p = q1("select * from TrainingProposal where Id=?", (pid,))
check("confirm: proposal confirmed, training created", p["Status"] == 1 and p["TrainingId"], dict(p))
t3 = q1("select * from Training where Id=?", (p["TrainingId"],))
ut3 = q1("select * from UserTraining where TrainingId=?", (p["TrainingId"],))
check("confirm: the training has the prepared type, trainer and due date; row remembers the role",
      t3["TrainingType"] == 2 and t3["TrainerId"] == str(ids[TR]) and ut3["TraineeId"] == ids[OPS3] and ut3["AssignedViaRole"] == "OperationsUser")
check("confirm: the training does not hold back the document (not linked to its approval)",
      not q1("select 1 from DocumentTrainingRequirement where TrainingId=?", (p["TrainingId"],)))
check("confirm: audited", q1("select 1 from MasterDataAuditLog where EntityType='TrainingProposal' and ParentId=? and Action='Proposal Confirmed'", (pid,)))

# ── 4. no four-eyes: the same person prepares and confirms; decline ─────────────────────────────────
set_roles(OPS4, ["OperationsUser"])
p4 = proposals(D1, OPS4, 0)[0]["Id"]
post_form(as_user(QM1), f"/TrainingProposals/Prepare/{p4}", "/TrainingProposals", {"trainingType": 1, "trainerId": "", "dueDate": "", "note": ""})
post_form(as_user(QM1), "/TrainingProposals/Confirm", "/TrainingProposals", {"ids": p4, "InputEmail": QM1, "InputPassword": PW})
check("no four-eyes: whoever prepared it may confirm it", q1("select Status from TrainingProposal where Id=?", (p4,))["Status"] == 1)
set_roles(OPS5, ["OperationsUser"])
p5 = proposals(D1, OPS5, 0)[0]["Id"]
post_form(as_user(QM2), "/TrainingProposals/Decline", "/TrainingProposals", {"ids": p5, "reason": "", "InputEmail": QM2, "InputPassword": PW})
check("decline: a reason is required", q1("select Status from TrainingProposal where Id=?", (p5,))["Status"] == 0)
post_form(as_user(QM2), "/TrainingProposals/Decline", "/TrainingProposals", {"ids": p5, "reason": "e2e not needed", "InputEmail": QM2, "InputPassword": PW})
check("decline: a Quality Manager declines it with a reason", q1("select Status, DecisionNote from TrainingProposal where Id=?", (p5,))["Status"] == 2)
get(as_user(QM1), "/TrainingProposals")
check("declined: not proposed again for this version", len(proposals(D1, OPS5)) == 1)

# e-mail to Quality Managers / Authorised Persons when assignment e-mails are on
exec_sql("update SystemSettings set SendAssignmentEmails=1, SmtpHost='localhost', SmtpPort=2599, EmailFromAddress='qms@e2e.local', SiteWebAddress='http://localhost:5099'")
before = q1("select max(Id) m from EmailOutbox")["m"] or 0
set_roles(OPS6, ["OperationsUser"])
mails = q("select * from EmailOutbox where Id>? and Kind='TrainingProposed'", (before,))
to = {m["ToAddress"] for m in mails}
check("e-mail: Quality Managers and Authorised Persons told of new proposals", {QM1, QM2, AP1} <= to, to)
check("e-mail: not to Trainers or the trainee", TR not in to and OPS6 not in to, to)
check("e-mail: no names or documents, a link to the list", mails and all("/TrainingProposals" in m["HtmlBody"] and "Oren" not in m["HtmlBody"] and PFX not in m["HtmlBody"] for m in mails))
exec_sql("update SystemSettings set SendAssignmentEmails=0")

# ── 5. taking a role away cancels only what came through it ─────────────────────────────────────────
set_roles(OPS1, [])
r1 = q1("""select ut.* from UserTraining ut join DocumentTrainingRequirement d on d.TrainingId=ut.TrainingId
           where d.DocumentId=? and ut.TraineeId=?""", (D1, ids[OPS1]))
check("role removed: the row that came through it is cancelled", r1["Status"] == 5, r1["Status"])
check("role removed: audit note in the training", q1("select 1 from MasterDataAuditLog where EntityType='Training' and ParentId=? and Action='Trainee Removed'", (r1["TrainingId"],)))
set_roles(X1, [])
rx = q1("""select ut.* from UserTraining ut join DocumentTrainingRequirement d on d.TrainingId=ut.TrainingId
           where d.DocumentId=? and ut.TraineeId=?""", (D1, ids[X1]))
check("role removed: a person picked by name keeps their row", rx["Status"] == 0, rx["Status"])

# ── 6. Administrator out of Complete / Verify; the cycle completes → Effective ──────────────────────
ca_tid = q1("""select t.Id from Training t join DocumentTrainingRequirement d on d.TrainingId=t.Id where d.DocumentId=? and t.TrainingType=2""", (D1,))["Id"]
ra_tid = q1("""select t.Id from Training t join DocumentTrainingRequirement d on d.TrainingId=t.Id where d.DocumentId=? and t.TrainingType=1""", (D1,))["Id"]
# 1.4.0: there is no "Mark as Completed" step any more (a training completes by itself) — for nobody
r_c = post_form(as_user(QM1), f"/Trainings/Complete/{ra_tid}", f"/Trainings/Details/{ra_tid}",
                {"InputEmail": QM1, "InputPassword": PW, "CompletionNotes": "e2e"})
check("no Mark as Completed action (removed: a training completes by itself)", r_c.status_code == 404, r_c.status_code)
check("no Mark as Completed button, even for a Quality Manager", 'data-bs-target="#completeModal"' not in get(as_user(QM1), f"/Trainings/Details/{ra_tid}").text)
tp = get(as_user(PURE_ADMIN), f"/Trainings/Details/{ca_tid}").text
check("Administrator: no Verify buttons", 'data-bs-target="#verifyModal"' not in tp)
def ack(email, tid):
    ut = q1("select Id from UserTraining where TrainingId=? and TraineeId=?", (tid, ids[email]))["Id"]
    post_form(as_user(email), "/Trainings/AcknowledgeReading", "/Trainings/MyTraining",
              {"userTrainingId": ut, "InputEmail": email, "InputPassword": PW})
    return ut
# Other suites' people in these roles were also put in the cycle: mark their rows done so only ours count.
mine = ",".join(str(v) for v in ids.values())
exec_sql(f"update UserTraining set Status=3 where TrainingId in (?,?) and Status not in (3,5) and TraineeId not in ({mine})", (ca_tid, ra_tid))
ack(QU1, ra_tid); ack(X1, ra_tid)
ut_ops2 = ack(OPS2, ca_tid)
check("Administrator cannot verify competency",
      denied(post_form(as_user(PURE_ADMIN), "/Trainings/VerifyCompetency", f"/Trainings/Details/{ca_tid}",
                       {"userTrainingId": ut_ops2, "passed": "true", "Notes": "e2e", "InputEmail": PURE_ADMIN, "InputPassword": PW})))
post_form(as_user(TR), "/Trainings/VerifyCompetency", f"/Trainings/Details/{ca_tid}",
          {"userTrainingId": ut_ops2, "passed": "true", "Notes": "e2e", "InputEmail": TR, "InputPassword": PW})
check("cycle done (OPS1 cancelled, OPS3's proposal training still open) → document Effective",
      q1("select Status from AppDocument where Id=?", (D1,))["Status"] == 5,
      [dict(x) for x in q("select Id, Status from Training where Id in (?,?)", (ca_tid, ra_tid))])

# ── 7. changing a live document's requirements ──────────────────────────────────────────────────────
r = edit_req(as_user(TR), D1, {"OperationsUser": 2, "QualityUser": 2})
check("live: a reason is required", not q1("select 1 from TrainingRequirementChange where AppDocumentId=?", (D1,)))
exec_sql("update SystemSettings set SendAssignmentEmails=1, SmtpHost='localhost', SmtpPort=2599, EmailFromAddress='qms@e2e.local', SiteWebAddress='http://localhost:5099'")
before = q1("select max(Id) m from EmailOutbox")["m"] or 0
edit_req(as_user(TR), D1, {"OperationsUser": 2, "QualityUser": 2}, "e2e QU now needs competency")
c = q1("select * from TrainingRequirementChange where AppDocumentId=? and Status=0", (D1,))
check("live: the Trainer's change waits for approval; lines unchanged", c and lines(D1, False)["QualityUser"] == 1)
mails = q("select * from EmailOutbox where Id>? and Kind='TrainingRequirementChange'", (before,))
to = {m["ToAddress"] for m in mails}
check("change e-mail: Quality Managers and Authorised Persons told", {QM1, QM2, AP1} <= to, to)
check("change e-mail: not to the Trainer who prepared it", TR not in to, to)
check("change e-mail: no document or reason, a link to the list",
      mails and all("/TrainingProposals" in m["HtmlBody"] and PFX not in m["HtmlBody"] and "competency" not in m["HtmlBody"] for m in mails))
exec_sql("update SystemSettings set SendAssignmentEmails=0")
home = get(as_user(QM1), "/").text
check("change: Home bar counts it for a Quality Manager", 'id="noticeChanges"' in home)
lst = get(as_user(QM1), "/TrainingProposals").text
tbl = BeautifulSoup(lst, "html.parser").select_one("#pendingChangesTable")
check("change: listed under Trainings to confirm with document, reason and who prepared it",
      tbl is not None and q1("select DocumentId from AppDocument where Id=?", (D1,))["DocumentId"] in tbl.get_text()
      and "e2e QU now needs competency" in tbl.get_text() and "Tara" in tbl.get_text(), tbl.get_text(" ", strip=True)[:300] if tbl else None)
check("change: a Trainer sees it too (no approve wording)", 'id="pendingChangesTable"' in get(as_user(TR), "/TrainingProposals").text)
check("change: not shown to a Quality User", 'id="noticeChanges"' not in get(as_user(QU1), "/").text)
r = get(as_user(QM1), f"/TrainingRequirements/Edit/{D1}", allow_redirects=False)
check("live: a second change cannot be started meanwhile",
      r.status_code in (301, 302) and f"/AppDocuments/Details/{D1}" in r.headers.get("Location", ""), r.status_code)
check("live: a Trainer cannot approve", denied(post_form(as_user(TR), f"/TrainingRequirements/Decide/{c['Id']}", f"/AppDocuments/Details/{D1}",
                                                          {"approve": "true", "InputEmail": TR, "InputPassword": PW})))
post_form(as_user(QM1), f"/TrainingRequirements/Decide/{c['Id']}", f"/AppDocuments/Details/{D1}", {"approve": "false", "note": "", "InputEmail": QM1, "InputPassword": PW})
check("live: rejecting needs a reason", q1("select Status from TrainingRequirementChange where Id=?", (c["Id"],))["Status"] == 0)
post_form(as_user(QM1), f"/TrainingRequirements/Decide/{c['Id']}", f"/AppDocuments/Details/{D1}", {"approve": "true", "note": "ok", "InputEmail": QM1, "InputPassword": PW})
check("live: approved by a Quality Manager → new lines in force", lines(D1, False) == {"OperationsUser": 2, "QualityUser": 2}, lines(D1, False))
check("live: the old lines are kept as history (closed)",
      q1("select 1 from TrainingRoleRequirement where AppDocumentId=? and RoleName='QualityUser' and TrainingType=1 and InForceTo is not null", (D1,)))
get(as_user(QM1), "/TrainingProposals")   # opening Trainings to confirm brings the proposals up to date
gap = proposals(D1, QU1, 0)
check("live: QU1 had only read it; the role now needs Competency → a Competency Assessment is proposed by itself",
      len(gap) == 1 and gap[0]["TrainingType"] == 2 and "Competency" in (gap[0]["Note"] or ""), [dict(x) for x in gap])
edit_req(as_user(QM1), D1, {"OperationsUser": 2, "QualityUser": 2, "Auditor": 1}, "e2e add auditors")
c2 = q1("select * from TrainingRequirementChange where AppDocumentId=? and Status=0", (D1,))
post_form(as_user(QM1), f"/TrainingRequirements/Decide/{c2['Id']}", f"/AppDocuments/Details/{D1}", {"approve": "true", "InputEmail": QM1, "InputPassword": PW})
check("live, no four-eyes: the Quality Manager who prepared the change approves it", "Auditor" in lines(D1, False), lines(D1, False))
check("role added to the requirements: its people are proposed", len(proposals(D1, AUD, 0)) == 1)
page = get(as_user(QM1), f"/AppDocuments/Details/{D1}").text
check("document page lists the earlier changes", has(page, "Earlier changes ({0})"))

# ── 8. the matrix ───────────────────────────────────────────────────────────────────────────────────
s = as_user(AUD)
mp = get(s, f"/TrainingMatrix?view=people&gapsOnly=false").text
def cell(html, email, doc):
    el = BeautifulSoup(html, "html.parser").find("td", {"data-user": str(ids[email]), "data-doc": str(doc)})
    return el.get("data-cell") if el else None
check("matrix: OPS2 trained", cell(mp, OPS2, D1) == "Trained", cell(mp, OPS2, D1))
check("matrix: QU1 read it, the role now needs Competency, and it is proposed → proposed", cell(mp, QU1, D1) == "Proposed", cell(mp, QU1, D1))
post_form(as_user(QM1), "/TrainingProposals/Decline", "/TrainingProposals",
          {"ids": gap[0]["Id"], "reason": "e2e decline the competency step", "InputEmail": QM1, "InputPassword": PW})
mp3 = get(s, "/TrainingMatrix?view=people&gapsOnly=false").text
check("matrix: the proposal declined → competency assessment needed shows, in red", cell(mp3, QU1, D1) == "FullTrainingMissing"
      and "cell-gap" in (BeautifulSoup(mp3, "html.parser").find("td", {"data-user": str(ids[QU1]), "data-doc": str(D1)}).get("class") or []))
get(as_user(QM1), "/TrainingProposals")
check("a declined competency proposal is not proposed again for this version", len(proposals(D1, QU1, 0)) == 0)
check("matrix: OPS3's confirmed training is in progress", cell(mp, OPS3, D1) == "InProgress", cell(mp, OPS3, D1))
ops3_row = q1("select ut.Id, ut.Status from UserTraining ut join Training t on t.Id=ut.TrainingId where ut.TraineeId=? and t.PolicyId=? and ut.Status in (0,1) order by ut.Id desc", (ids[OPS3], D1))
exec_sql("update UserTraining set Status=2 where Id=?", (ops3_row["Id"],))   # read; waiting for the trainer to confirm competency
mp2 = get(s, f"/TrainingMatrix?view=people&gapsOnly=false").text
check("matrix: read, waiting for the trainer → waiting for trainer", cell(mp2, OPS3, D1) == "WaitingForTrainer", cell(mp2, OPS3, D1))
exec_sql("update UserTraining set Status=? where Id=?", (ops3_row["Status"], ops3_row["Id"]))
check("matrix: the auditor's proposal shows as proposed", cell(mp, AUD, D1) == "Proposed", cell(mp, AUD, D1))
check("matrix: OPS1 (role removed) not required", cell(mp, OPS1, D1) in ("NotRequired", None), cell(mp, OPS1, D1))
rp = get(s, "/TrainingMatrix?view=roles").text
el = BeautifulSoup(rp, "html.parser").find("td", {"data-role": "QualityUser", "data-doc": str(D1)})
check("matrix by role: QualityUser needs Competency", el is not None and el.get_text(strip=True) != "", el)
check("matrix: generated line with time zone", 'id="matrixGenerated"' in rp)
rsoup = BeautifulSoup(rp, "html.parser")
check("matrix by role: every role listed, also those nothing requires", rsoup.select_one("td[data-role='CommercialUser']") is not None)
na = rsoup.select_one(f"td[data-role='CommercialUser'][data-doc='{D1}']")
check("matrix by role: a dash (not a blank) where a role needs nothing", na is not None and na.get_text(strip=True) == "—" and "na" in (na.get("class") or []))
psoup = BeautifulSoup(get(s, f"/TrainingMatrix?view=people&gapsOnly=false").text, "html.parser")
blank = [td for td in psoup.select("#personMatrix td[data-cell]") if td.get_text(strip=True) == ""]
check("matrix by person: no blank cells (a dash where nothing is required)", not blank, len(blank))
hid = BeautifulSoup(get(s, "/TrainingMatrix?view=roles&hideEmpty=true").text, "html.parser")
check("matrix: 'hide roles and people with nothing required' hides a role with no requirements",
      hid.select_one("td[data-role='CommercialUser']") is None and hid.select_one("td[data-role='QualityUser']") is not None)
one = BeautifulSoup(get(s, f"/TrainingMatrix?view=people&documentId={D1}").text, "html.parser")
cols = {td.get("data-doc") for td in one.select("#personMatrix td[data-doc]")}
check("matrix: the document filter shows that one document", cols == {str(D1)}, cols)
dtype = q1("select DocType from AppDocument where Id=?", (D1,))["DocType"]
check("matrix: the document-type filter offers the types in use", one.select_one("#docTypeFilter") is not None)
xr = get(s, f"/TrainingMatrix/Export?documentId={D1}")
import zipfile as _zf, html as _h
_z = _zf.ZipFile(io.BytesIO(xr.content))
_strings = _h.unescape(_z.read("xl/sharedStrings.xml").decode()) if "xl/sharedStrings.xml" in _z.namelist() else ""
_sheet1 = _h.unescape(_z.read("xl/worksheets/sheet1.xml").decode())
check("export by role: every role, dashes where nothing is required", "—" in (_strings + _sheet1) and has(_strings + _sheet1, "Commercial User"))
check("export: the filters line names the document", q1("select DocumentId from AppDocument where Id=?", (D1,))["DocumentId"] in (_strings + _sheet1))
x = get(s, "/TrainingMatrix/Export")
check("matrix: Excel export", x.status_code == 200 and x.content[:2] == b"PK" and "spreadsheet" in x.headers.get("Content-Type", ""))
try:
    import openpyxl
    wb = openpyxl.load_workbook(io.BytesIO(x.content))
    check("export: role, person, detail and info sheets", len(wb.sheetnames) == 4, wb.sheetnames)
except ImportError:
    pass
check("matrix: a Quality User cannot open it", denied(get(as_user(QU1), "/TrainingMatrix", allow_redirects=False)))

# ── 9. retraining ───────────────────────────────────────────────────────────────────────────────────
r = post_form(as_user(TR), "/TrainingProposals/Retrain", f"/TrainingProposals/Retrain?userId={ids[OPS2]}&documentId={D1}",
              {"userId": ids[OPS2], "documentId": D1, "trainingType": 2, "reason": "", "linkedRecord": "", "trainerId": "", "dueDate": ""})
check("retrain: a reason is required", not proposals(D1, OPS2))
post_form(as_user(TR), "/TrainingProposals/Retrain", f"/TrainingProposals/Retrain?userId={ids[OPS2]}&documentId={D1}",
          {"userId": ids[OPS2], "documentId": D1, "trainingType": 2, "reason": "e2e after deviation", "linkedRecord": "DEV-0001",
           "trainerId": str(ids[TR]), "dueDate": ""})
pr = proposals(D1, OPS2, 0)
check("retrain: proposed with reason, linked record and who asked",
      len(pr) == 1 and pr[0]["Reason"] == 1 and pr[0]["LinkedRecord"] == "DEV-0001" and pr[0]["RaisedById"] == ids[TR], [dict(x) for x in pr])
post_form(as_user(TR), "/TrainingProposals/Prepare/%d" % pr[0]["Id"], "/TrainingProposals",
          {"trainingType": 2, "trainerId": str(ids[TR]), "dueDate": "", "note": "e2e after deviation"})
post_form(as_user(AP1), "/TrainingProposals/Confirm", "/TrainingProposals", {"ids": pr[0]["Id"], "InputEmail": AP1, "InputPassword": PW})
check("retrain: an Authorised Person confirms it", q1("select Status from TrainingProposal where Id=?", (pr[0]["Id"],))["Status"] == 1)
qm_raised = post_form(as_user(QM1), "/TrainingProposals/Retrain", f"/TrainingProposals/Retrain?userId={ids[QU1]}&documentId={D1}",
                      {"userId": ids[QU1], "documentId": D1, "trainingType": 2, "reason": "e2e full training", "linkedRecord": "", "trainerId": str(ids[TR]), "dueDate": ""})
pq = proposals(D1, QU1, 0)[0]["Id"]
post_form(as_user(QM1), "/TrainingProposals/Confirm", "/TrainingProposals", {"ids": pq, "InputEmail": QM1, "InputPassword": PW})
check("retrain, no four-eyes: the Quality Manager who asked confirms it", q1("select Status from TrainingProposal where Id=?", (pq,))["Status"] == 1)

# Prepare selected: several proposals of one document prepared together, then the list returns to that document
set_roles(OPS6, ["OperationsUser", "QualityUser"])
get(as_user(QM1), "/TrainingProposals")
many = [r["Id"] for r in q("select Id from TrainingProposal where Status=0 and TraineeId=?", (ids[OPS6],))]
due2 = q1("select date('now','+40 days') d")["d"]
r = post_form(as_user(TR), "/TrainingProposals/PrepareSelected", "/TrainingProposals",
              {"ids": many, "bulkType": "", "bulkTrainerId": str(ids[TR]), "bulkDueDate": due2, "bulkNote": "", "returnDocumentId": str(D1)})
prep = q(f"select TrainerId, DueDate, PreparedById from TrainingProposal where Id in ({','.join('?'*len(many))})", tuple(many)) if many else []
check("Prepare selected: trainer and due date set on every ticked proposal, type kept",
      many and all(x["TrainerId"] == str(ids[TR]) and str(x["DueDate"]).startswith(due2) and x["PreparedById"] == ids[TR] for x in prep), [dict(x) for x in prep])
check("Prepare selected: back to the document's list", r.status_code in (301, 302) and f"documentId={D1}" in r.headers.get("Location", ""), r.headers.get("Location"))
check("Prepare selected: audit line per proposal",
      many and q1(f"select count(*) n from MasterDataAuditLog where EntityType='TrainingProposal' and Action='Proposal Prepared' and ParentId in ({','.join('?'*len(many))})", tuple(many))["n"] >= len(many))

# ── trainees in the Training Register; own roles on the Profile page ────────────────────────────────
reg = BeautifulSoup(get(as_user(QM1), "/Trainings").text, "html.parser")
cells = " | ".join(td.get_text(" ", strip=True) for td in reg.select("td.trainees"))
check("register: a Trainees column names the people in each training", "Olga One" in cells and "Una Quality" in cells, cells[:300])
gone = q1("select u.FirstName || ' ' || u.LastName n from UserTraining ut join AspNetUsers u on u.Id=ut.TraineeId where ut.Status=5 and u.Email like ?", (f"{PFX}.%",))
check("register: a cancelled trainee is shown, marked cancelled", gone and any(f"{gone['n']} ({w})" in cells for w in any_language("Cancelled")), gone and gone["n"])
own = BeautifulSoup(get(as_user(OPS2), "/Trainings").text, "html.parser")
check("register: a person who sees only their own trainings sees no other names", not any(td.get_text(strip=True) for td in own.select("td.trainees")))
prof = BeautifulSoup(get(as_user(TR), "/Identity/Account/Manage").text, "html.parser").select_one("#myRoles")
names = [x.get_text(strip=True) for x in prof.select("li strong")] if prof else []
check("profile: My roles lists the person's roles (and only those)", len(names) == 1 and is_any(names[0], "Trainer"), names)
ed = BeautifulSoup(get(as_user(TR), f"/TrainingRequirements/Edit/{D1}").text, "html.parser")
ap = ed.select_one("#roleDesc-AuthorisedPerson")
check("requirements editor: an ⓘ description per role (Authorised Person, country-neutral)",
      ap is not None and any(w[:60] in ap.get_text() for w in any_language(AP_DESC)) and "PIC/S" not in ap.get_text(), ap and ap.get_text()[:120])
adm = ed.select_one("#roleDesc-Administrator")
check("requirements editor: the Administrator is described as doing no GMP work", adm is not None and any(w[:60] in adm.get_text() for w in any_language(ADM_DESC)))
check("requirements editor: no Roles-page link for a Trainer (cannot open it)", ed.select_one("#roleHelp a") is None)
qm_ed = get(as_user(QM1), f"/TrainingRequirements/Edit/{D1}")
check("requirements editor: Roles-page link for a Quality Manager",
      BeautifulSoup(qm_ed.text, "html.parser").select_one("#roleHelp a[href*='AppRoles']") is not None, (qm_ed.status_code, qm_ed.url))
NOROLE = f"{PFX}.norole@e2e.local"; ensure_user(NOROLE, [], "Nora", "Norole")
prof = BeautifulSoup(get(as_user(NOROLE), "/Identity/Account/Manage").text, "html.parser").select_one("#myRoles")
check("profile: a person with no role is told so", prof is not None and has(prof.get_text(), "You have no role yet. Ask your Administrator if you need one."))

# ── Edit Training: document fixed; removing cancels with a reason; completed cannot be removed; roles shown ──
D_OTHER = make_doc("OTHERDOC", status=5)
exec_sql("""insert into Training (TrainingId, Name, Description, CreatedOn, PolicyId, PolicyTitle, TrainerId, TrainerEmail, Status,
            IsDeleted, RetentionExtended, TrainingType, SourceDocumentVersion) values (?,?,'',datetime('now'),?,'x',?,?,0,0,0,1,1.00)""",
         (f"{PFX}-ED", f"{PFX} edit check", D1, str(ids[TR]), TR))
TED = q1("select Id from Training where TrainingId=?", (f"{PFX}-ED",))["Id"]
exec_sql("insert into UserTraining (TraineeId, TrainingId, Status, ReadAcknowledgedOn) values (?,?,3,datetime('now'))", (ids[OPS2], TED))
exec_sql("insert into UserTraining (TraineeId, TrainingId, Status) values (?,?,0)", (ids[QU1], TED))
edit_page = get(as_user(TR), f"/Trainings/Edit/{TED}").text
soup = BeautifulSoup(edit_page, "html.parser")
row_qu = next((tr for tr in soup.select("#traineePicker tbody tr") if f"{PFX}.qu1@" in tr.get_text()), None)
check("edit training: people listed with name and roles", row_qu is not None and "Una Quality" in row_qu.get_text() and has(row_qu.get_text(), "Quality User"),
      row_qu and row_qu.get_text(" ", strip=True)[:150])
check("edit training: the document is shown, not choosable", soup.select_one("select[name=PolicyId]") is None and soup.select_one("#trainingDocument") is not None)
gone_user = f"{PFX}.gone@e2e.local"; ensure_user(gone_user, ["QualityUser"], "Gina", "Gone")
exec_sql("update AspNetUsers set LockoutEnd='9999-12-31' where Email=?", (gone_user,))
check("edit training: deactivated people not offered", gone_user not in get(as_user(TR), f"/Trainings/Edit/{TED}").text)
def edit(sel, reason=None, extra=None):
    d = {"Id": TED, "TrainingId": f"{PFX}-ED", "Name": f"{PFX} edit check", "Description": "e2e", "TrainerId": str(ids[TR]),
         "selectedTrainees": [str(x) for x in sel]}
    if reason is not None: d["removalReason"] = reason
    d.update(extra or {})
    return post_form(as_user(TR), f"/Trainings/Edit/{TED}", f"/Trainings/Edit/{TED}", d)
edit([ids[OPS2], ids[QU1]], extra={"PolicyId": str(D_OTHER)})
check("edit training: a posted document change is ignored", q1("select PolicyId from Training where Id=?", (TED,))["PolicyId"] == D1)
r = edit([ids[OPS2]])
check("edit training: removing needs a reason (nothing changed)", q1("select Status from UserTraining where TrainingId=? and TraineeId=?", (TED, ids[QU1]))["Status"] == 0)
edit([ids[QU1]], reason="e2e wrong person")
check("edit training: a completed trainee cannot be removed", q1("select Status from UserTraining where TrainingId=? and TraineeId=?", (TED, ids[OPS2]))["Status"] == 3)
edit([ids[OPS2], ids[QU1], ids[X1]])
check("edit training: adding a person creates their row and an audit line",
      q1("select Status from UserTraining where TrainingId=? and TraineeId=?", (TED, ids[X1]))["Status"] == 0
      and q1("select 1 from MasterDataAuditLog where EntityType='Training' and ParentId=? and Action='Trainee Added'", (TED,)))
edit([ids[OPS2], ids[X1]], reason="e2e wrong person")
row = q1("select Status from UserTraining where TrainingId=? and TraineeId=?", (TED, ids[QU1]))
check("edit training: removing cancels the row (kept, not deleted)", row is not None and row["Status"] == 5, row and dict(row))
check("edit training: removal in the audit trail with the reason",
      q1("select 1 from MasterDataAuditLog where EntityType='Training' and ParentId=? and Action='Trainee Removed' and Notes like '%e2e wrong person%'", (TED,)))
check("edit training: adding a deactivated person is refused",
      (edit([ids[OPS2], ids[X1], q1("select Id from AspNetUsers where Email=?", (gone_user,))["Id"]]) is not None)
      and not q1("select 1 from UserTraining where TrainingId=? and TraineeId=(select Id from AspNetUsers where Email=?)", (TED, gone_user)))
det = BeautifulSoup(get(as_user(TR), f"/Trainings/Details/{TED}").text, "html.parser")
check("training details: each trainee's roles shown", any(has(x.get_text(), "Operations User") for x in det.select(".trainee-roles")))
rt = BeautifulSoup(get(as_user(TR), f"/TrainingProposals/Retrain?userId={ids[OPS2]}&documentId={D1}").text, "html.parser").select_one("#traineeRoles")
check("retrain page: the person's roles shown", rt is not None and has(rt.get_text(), "Operations User"), rt and rt.get_text())
edit([ids[OPS2]], reason="e2e only the completed one left")
check("edit training: removing the last open trainee completes the training", q1("select Status from Training where Id=?", (TED,))["Status"] == 1)
exec_sql("update Training set Status=4 where Id=?", (TED,))
check("edit training: a cancelled training cannot be edited", denied(get(as_user(TR), f"/Trainings/Edit/{TED}", allow_redirects=False)))

# ── 10. empty table: the approval groups become the requirements; new version copies them ───────────
D2 = make_doc("SOP2", status=4)
html = get(as_user(QM1), f"/AppDocuments/Approve/{D2}").text
check("empty table: the approval form says the chosen roles become the requirements", 'id="requirementsFromGroups"' in html)
post_form(as_user(QM1), f"/AppDocuments/Approve/{D2}", f"/AppDocuments/Approve/{D2}",
          {"DocumentId": D2, "InputEmail": QM1, "InputPassword": PW, "TrainingGroups[0].Name": "g", "TrainingGroups[0].TrainingType": 1,
           "TrainingGroups[0].SelectedRoles": ["QualityUser"]})
check("empty table: the roles chosen at approval are now the requirements", lines(D2, False) == {"QualityUser": 1}, lines(D2, False))

def new_version(doc, who=QU1):
    f = form_fields(get(as_user(who), f"/AppDocuments/Edit/{doc}").text, "/AppDocuments/Edit")
    f["ReasonForChange"] = "e2e new version"
    post_form(as_user(who), f"/AppDocuments/Edit/{doc}", f"/AppDocuments/Edit/{doc}", f)
    r = q1("select Id from AppDocument where GeneratedFrom=? and IsDeleted=0 order by Id desc", (str(doc),))
    return r and r["Id"]
nv = new_version(D2)
check("new version: starts with a copy of the requirements (draft)", nv and lines(nv, True) == {"QualityUser": 1}, nv and lines(nv, True))
check("new version: the version it came from is locked", q1("select IsLocked from AppDocument where Id=?", (D2,))["IsLocked"] == 1)
post_form(as_user(ADMIN), f"/AppDocuments/Delete/{nv}", f"/AppDocuments/Delete/{nv}", {"id": nv})
check("draft revision deleted: the version it came from can be revised again",
      q1("select IsDeleted from AppDocument where Id=?", (nv,))["IsDeleted"] == 1 and q1("select IsLocked from AppDocument where Id=?", (D2,))["IsLocked"] == 0)

# ── 11. the old version stays Effective until the new one takes over ───────────────────────────────
D1b = new_version(D1)
check("live version being revised: its requirements are changed on the new version",
      denied(get(as_user(QM1), f"/TrainingRequirements/Edit/{D1}", allow_redirects=False)))
exec_sql("update AppDocument set Status=4 where Id=?", (D1b,))
html = get(as_user(QM2), f"/AppDocuments/Approve/{D1b}").text
soup = BeautifulSoup(html, "html.parser")
data = {"DocumentId": D1b, "InputEmail": QM2, "InputPassword": PW}
for i in range(4):
    sel = soup.find("select", {"name": f"TrainingGroups[{i}].TrainingType"})
    if not sel: break
    data[f"TrainingGroups[{i}].Name"] = f"{PFX} v2 group {i}"
    data[f"TrainingGroups[{i}].TrainingType"] = "1"   # minor change: Read & Acknowledge for everyone
    data[f"TrainingGroups[{i}].SelectedRoles"] = [c["value"] for c in soup.find_all("input", {"name": f"TrainingGroups[{i}].SelectedRoles"}) if c.has_attr("checked")]
post_form(as_user(QM2), f"/AppDocuments/Approve/{D1b}", f"/AppDocuments/Approve/{D1b}", data)
st = {r["Id"]: r for r in q("select Id, Status, IsLocked, ObsoletedOn, RetainUntil from AppDocument where Id in (?,?)", (D1, D1b))}
check("new version approved, training running: the old version is still Effective", st[D1b]["Status"] == 1 and st[D1]["Status"] == 5, {k: dict(v) for k, v in st.items()})
lib = get(as_user(OPS2), "/AppDocuments/Library").text
check("Library still shows the old version", f"/AppDocuments/Details/{D1}" in lib or f"{PFX}-SOP1" in lib)
check("requirements of the old version closed, the new version's in force",
      not lines(D1, False) and lines(D1b, False) == {"OperationsUser": 2, "QualityUser": 2, "Auditor": 1}, (lines(D1, False), lines(D1b, False)))
mp = get(as_user(AUD), "/TrainingMatrix?gapsOnly=false").text
cols = BeautifulSoup(mp, "html.parser").find_all("td", {"data-user": str(ids[OPS2])})
check("matrix: only the newest version is a column", {c["data-doc"] for c in cols} >= {str(D1b)} and str(D1) not in {c["data-doc"] for c in cols})
check("Administrator cannot issue a document manually",
      denied(post_form(as_user(PURE_ADMIN), f"/AppDocuments/IssueDocument/{D1b}", f"/AppDocuments/Details/{D1b}",
                       {"InputEmail": PURE_ADMIN, "InputPassword": PW, "Commentary": "e2e"})))
check("Administrator cannot make a document obsolete",
      denied(post_form(as_user(PURE_ADMIN), f"/AppDocuments/ObsoleteDocument/{D1b}", f"/AppDocuments/Details/{D1b}",
                       {"id": D1b, "InputEmail": PURE_ADMIN, "InputPassword": PW, "ObsoleteReason": "e2e"})))
dp = get(as_user(PURE_ADMIN), f"/AppDocuments/Details/{D1b}").text
check("Administrator: no Issue / Obsolete buttons", 'data-bs-target="#issueModal"' not in dp and 'data-bs-target="#obsoleteModal"' not in dp)
check("Quality Manager: sees the Issue button", 'data-bs-target="#issueModal"' in get(as_user(QM1), f"/AppDocuments/Details/{D1b}").text)
open_old = q("select Id from Training where PolicyId=? and Status not in (1,4)", (D1,))
post_form(as_user(QM1), f"/AppDocuments/IssueDocument/{D1b}", f"/AppDocuments/Details/{D1b}",
          {"InputEmail": QM1, "InputPassword": PW, "Commentary": "e2e manual issue"})
st = {r["Id"]: r for r in q("select Id, Status, IsLocked, ObsoletedOn, RetainUntil from AppDocument where Id in (?,?)", (D1, D1b))}
check("manual issue by a Quality Manager: new version Effective, old one Obsolete now",
      st[D1b]["Status"] == 5 and st[D1]["Status"] == 3, {k: dict(v) for k, v in st.items()})
check("superseded version: obsolete date and retention set, locked",
      st[D1]["ObsoletedOn"] and st[D1]["RetainUntil"] and st[D1]["IsLocked"] == 1)
check("superseded version: audit line", q1("select 1 from DocumentAuditLog where AppDocumentId=? and Action='Superseded'", (D1,)))
check("superseded version: its open trainings cancelled", open_old and all(
      q1("select Status from Training where Id=?", (t["Id"],))["Status"] == 4 for t in open_old), [dict(t) for t in open_old])
# ── 2026-12-06 review findings ─────────────────────────────────────────────────────────────────────────────────────
D_REV = make_doc("REVIEW", status=5)
exec_sql("insert into TrainingRoleRequirement (AppDocumentId, RoleName, TrainingType, InForceFrom, CreatedOn, CreatedBy) values (?, 'Trainer', 1, datetime('now','-1 day'), datetime('now'), ?)", (D_REV, QM1))
REV1, REV2 = f"{PFX}.rev1@e2e.local", f"{PFX}.rev2@e2e.local"
ids[REV1] = ensure_user(REV1, [], "Rex", "Failed"); ids[REV2] = ensure_user(REV2, [], "Ria", "Declined")

# (a) removing a role keeps a FAILED competency attempt as evidence; the new attempt (same role) is cancelled
set_roles(REV1, ["OperationsUser"])
exec_sql("""insert into Training (TrainingId, Name, Description, CreatedOn, PolicyId, PolicyTitle, TrainerId, TrainerEmail, Status,
            IsDeleted, RetentionExtended, TrainingType, SourceDocumentVersion) values (?,?,'',datetime('now'),?,'x',?,?,0,0,0,2,1.00)""",
         (f"{PFX}-FAIL", f"{PFX} failed attempt", D_REV, str(ids[TR]), TR))
TFAIL = q1("select Id from Training where TrainingId=?", (f"{PFX}-FAIL",))["Id"]
exec_sql("insert into UserTraining (TraineeId, TrainingId, Status, AssignedViaRole) values (?,?,4,'OperationsUser')", (ids[REV1], TFAIL))
exec_sql("insert into UserTraining (TraineeId, TrainingId, Status, AssignedViaRole) values (?,?,0,'OperationsUser')", (ids[REV1], TFAIL))
set_roles(REV1, [])
st = sorted(r["Status"] for r in q("select Status from UserTraining where TraineeId=? and TrainingId=?", (ids[REV1], TFAIL)))
check("role removed: the failed attempt stays Failed (evidence), the new attempt is cancelled", st == [4, 5], st)

# (b) a declined RETRAINING request does not stop the proposal the person's role requires
exec_sql("""insert into TrainingProposal (AppDocumentId, TraineeId, Reason, TrainingType, Status, CreatedOn, DecidedOn)
            values (?,?,1,1,2,datetime('now'),datetime('now'))""", (D_REV, ids[REV2]))
set_roles(REV2, ["Trainer"])
check("declined retraining does not block the role's proposal",
      any(p["Reason"] == 0 and p["Status"] == 0 for p in proposals(D_REV, REV2)), [dict(p) for p in proposals(D_REV, REV2)])

# (c) an approved change that removes every role withdraws the open role proposals
exec_sql("update TrainingRoleRequirement set InForceTo=datetime('now') where AppDocumentId=? and InForceTo is null", (D_REV,))
get(as_user(QM1), "/TrainingProposals")
check("no requirement left: the open role proposal is withdrawn",
      all(p["Status"] == 3 for p in proposals(D_REV, REV2) if p["Reason"] == 0), [dict(p) for p in proposals(D_REV, REV2)])

# (d) nobody verifies their own competency; when someone else does, the training completes automatically with its
#     retention date and a "Completed" line in its audit trail
exec_sql("""insert into Training (TrainingId, Name, Description, CreatedOn, PolicyId, PolicyTitle, TrainerId, TrainerEmail, Status,
            IsDeleted, RetentionExtended, TrainingType, SourceDocumentVersion) values (?,?,'',datetime('now'),?,'x',?,?,0,0,0,2,1.00)""",
         (f"{PFX}-SELF", f"{PFX} self check", D_REV, str(ids[QM1]), QM1))
TSELF = q1("select Id from Training where TrainingId=?", (f"{PFX}-SELF",))["Id"]
exec_sql("insert into UserTraining (TraineeId, TrainingId, Status, ReadAcknowledgedOn) values (?,?,2,datetime('now'))", (ids[TR], TSELF))
UTS = q1("select Id from UserTraining where TrainingId=?", (TSELF,))["Id"]
def verify(who):
    return post_form(as_user(who), "/Trainings/VerifyCompetency", f"/Trainings/Details/{TSELF}",
                     {"userTrainingId": UTS, "passed": "true", "Notes": "ok", "InputEmail": who, "InputPassword": PW})
verify(TR)
check("a Trainer cannot verify their own competency", q1("select Status from UserTraining where Id=?", (UTS,))["Status"] == 2)
own_page = BeautifulSoup(get(as_user(TR), f"/Trainings/Details/{TSELF}").text, "html.parser")
check("…and is not offered Pass / Fail on their own row", own_page.select_one(f'[data-bs-target="#verifyModal"][data-ut-id="{UTS}"]') is None)
verify(QM1)
t = q1("select Status, RetainUntil from Training where Id=?", (TSELF,))
check("another Quality Manager verifies: the training completes by itself", t["Status"] == 1, dict(t))
check("…with its retention date set (it was missing on automatic completion)", t["RetainUntil"] is not None)
check("…and a 'Completed' line in its audit trail",
      q1("select 1 from MasterDataAuditLog where EntityType='Training' and ParentId=? and Action='Completed'", (TSELF,)))

# (e) nobody confirms or declines their own proposed training
exec_sql("insert into TrainingProposal (AppDocumentId, TraineeId, Reason, TrainingType, Status, CreatedOn) values (?,?,1,1,0,datetime('now'))",
         (D_REV, ids[QM1]))
PSELF = q1("select Id from TrainingProposal where AppDocumentId=? and TraineeId=? and Status=0", (D_REV, ids[QM1]))["Id"]
post_form(as_user(QM1), "/TrainingProposals/Confirm", "/TrainingProposals", {"ids": PSELF, "InputEmail": QM1, "InputPassword": PW})
check("a Quality Manager cannot confirm their own training", q1("select Status from TrainingProposal where Id=?", (PSELF,))["Status"] == 0)
post_form(as_user(QM1), "/TrainingProposals/Decline", "/TrainingProposals", {"ids": PSELF, "reason": "x", "InputEmail": QM1, "InputPassword": PW})
check("…nor decline it", q1("select Status from TrainingProposal where Id=?", (PSELF,))["Status"] == 0)
post_form(as_user(AP1), "/TrainingProposals/Confirm", "/TrainingProposals", {"ids": PSELF, "InputEmail": AP1, "InputPassword": PW})
check("an Authorised Person confirms it", q1("select Status from TrainingProposal where Id=?", (PSELF,))["Status"] == 1)

sys.exit(summary())
