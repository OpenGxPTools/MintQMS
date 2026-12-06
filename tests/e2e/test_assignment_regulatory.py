"""Task assignment in Batch Release, adverse events and periodic reports (PSUR) — 1.3.0.

Through the pages, for each module: the Responsibilities panel is shown; the people offered for a step are those
whose role can sign it (Batch Release certification: Authorised Persons only — never the Administrator); assigning
writes the record's own audit trail; planning a later step and then moving the record starts it (the planned
person becomes responsible, with the due date counted from the start); the signature dialogs of the record carry
the "Assign the next step to" list (also for forms whose address ends with the record number); the record shows in
the home work lists of its assignee, in its register's "Assigned to" column and in the Task Assignments report.
"""
import json
from workflow_lib import *
from walk_lib import find_form, step

QM = "ar-qm@e2e.local"
AP = "ar-ap@e2e.local"
RM = "ar-rm@e2e.local"
RU = "ar-ru@e2e.local"
ids = {e: ensure_user(e, [r], "Ar", r) for e, r in ((QM, "QualityManager"), (AP, "AuthorisedPerson"),
                                                    (RM, "RegulatoryManager"), (RU, "RegulatoryUser"))}
pure_admin_id = q1("select Id from AspNetUsers where NormalizedEmail=?", (PURE_ADMIN.upper(),))["Id"]


def soup_of(s, path):
    return BeautifulSoup(get(s, path).text, "html.parser")


def panel(s, ctrl, rid):
    soup = soup_of(s, f"/{ctrl}/Details/{rid}")
    sel = soup.select_one("#assign-user")
    people = {int(o["value"]) for o in sel.select("option") if o.get("value")} if sel else set()
    nxt = soup.select_one("#assign-next-data")
    return soup.select_one("#assignment-panel"), people, (json.loads(nxt.get_text()) if nxt else None)


def assign(s, ctrl, rid, uid):
    return post_form(s, "/TaskAssignments/Assign", f"/{ctrl}/Details/{rid}", {"module": ctrl, "recordId": rid, "userId": uid})


def plan(s, ctrl, rid, lines):
    data = {"module": ctrl, "recordId": rid}
    for i, (stage, uid, days) in enumerate(lines):
        data[f"steps[{i}].Stage"] = stage
        data[f"steps[{i}].UserId"] = uid
        data[f"steps[{i}].DueDays"] = days
    return post_form(s, "/TaskAssignments/Plan", f"/{ctrl}/Details/{rid}", data)


def current(ctrl, rid):
    return {t["Stage"]: dict(t) for t in q("select * from TaskAssignments where Module=? and RecordId=? and IsCurrent=1", (ctrl, rid))}


four_eyes(False)
exec_sql("update SystemSettings set EnforceFourEyesPV=0")
s = login()

# ── Batch Release ───────────────────────────────────────────────────────────────────────────────────
url, f = find_form(get(s, "/Release/Create").text, "/Release/Create")
f.pop("__types", None)
f.update({"ReleaseType": "1", "ProductName": f"AR Product {run}", "ProductType": "0", "BatchNumber": f"AR-{run}",
          "ManufacturingDate": "2026-08-01", "ExpiryDate": "2028-08-01", "ManufacturingSite": "AR Site",
          "ReleasingCompany": "AR Co", "ManufacturingSiteGmpRef": "GMP-1", "PackSize": "10 x 10"})
r = s.post(BASE + url, data=f, allow_redirects=False)
rel = int(r.headers["Location"].rstrip("/").split("/")[-1])
for i in q("select Id from ReleaseChecklistItems where ReleaseRecordId=?", (rel,)):
    exec_sql("update ReleaseChecklistItems set Status=2 where Id=?", (i["Id"],))
exec_sql("update ReleaseRecords set Status=2 where Id=?", (rel,))          # Under Review
p, people, nxt = panel(s, "Release", rel)
check("Release: Responsibilities panel shown", p is not None)
check("Release: Review offered to the quality roles and the AP (QM, AP — not the Administrator)",
      ids[QM] in people and ids[AP] in people and pure_admin_id not in people, people)
check("Release: the signature dialog to the AP carries the next-step list (Certify: AP only)",
      nxt and "/Release/SubmitToAP" in nxt["actions"] and {x["id"] for x in nxt["actions"]["/Release/SubmitToAP"]} >= {ids[AP]}
      and ids[QM] not in {x["id"] for x in nxt["actions"]["/Release/SubmitToAP"]}
      and pure_admin_id not in {x["id"] for x in nxt["actions"]["/Release/SubmitToAP"]}, nxt and nxt["actions"].get("/Release/SubmitToAP"))
assign(s, "Release", rel, ids[QM])
check("Release: assigned to the QM", current("Release", rel).get(2, {}).get("AssignedToUserId") == ids[QM], current("Release", rel))
check("Release: assignment in the release audit trail",
      q1("select count(*) n from ReleaseAuditEntries where ReleaseRecordId=? and Action='Task Assigned'", (rel,))["n"] == 1)
plan(s, "Release", rel, [(2, ids[QM], ""), (4, ids[AP], 3)])
check("Release: Certify planned for the AP", current("Release", rel).get(4, {}).get("AssignedToUserId") == ids[AP]
      and not current("Release", rel)[4]["StartedOn"], current("Release", rel).get(4))
sq = login(QM)
step(sq, f"/Release/Details/{rel}", "/Release/SubmitToAP", signer=QM)
c = current("Release", rel)
check("Release: Submit to AP starts the planned Certify for the AP (due date set)",
      q1("select Status from ReleaseRecords where Id=?", (rel,))["Status"] == 4 and c.get(4, {}).get("StartedOn")
      and c[4].get("DueDate") and 2 not in c, c)
sa = login(AP)
home = get(sa, "/").text
check("Release: in the AP's My Tasks", f"/Release/Details/{rel}" in home)
reg = soup_of(sa, "/Release")
check("Release: register shows Assigned to", has(reg.get_text(), "Assigned to") and "Ar AuthorisedPerson" in reg.get_text())

# ── Adverse events ──────────────────────────────────────────────────────────────────────────────────
num = f"AE-AR-{run}"
exec_sql("""insert into AdverseEvent (AENumber, ReportDate, ReportType, ReportSource, Status, IsSerious, SeriousnessCriteria,
            IsFatalOrLifeThreatening, IsLocked, AEDescription, MedicalNarrative, SignalDetected, CreatedBy, CreatedOn, TGADeadlineDate)
            values (?, ?, 0, 0, 1, 0, 0, 0, 0, 'E2E secret description', 'E2E narrative', 0, ?, ?, ?)""", (num, NOW, ADMIN, NOW, FUTURE))
ae = q1("select Id from AdverseEvent where AENumber=?", (num,))["Id"]
s = login()
p, people, nxt = panel(s, "Pharmacovigilance", ae)
check("AE: Responsibilities panel shown", p is not None)
check("AE: Evaluate offered to the regulatory roles", ids[RM] in people and ids[RU] in people and ids[QM] not in people, people)
check("AE: the Complete Evaluation form (address with the record number) is matched",
      nxt and "/Pharmacovigilance/CompleteEvaluation" in nxt["actions"], nxt and list(nxt["actions"]))
assign(s, "Pharmacovigilance", ae, ids[RU])
check("AE: assignment in the AE audit trail",
      q1("select count(*) n from AEAuditLog where AdverseEventId=? and Action='Task Assigned'", (ae,))["n"] == 1)
plan(s, "Pharmacovigilance", ae, [(1, ids[RU], ""), (2, ids[RM], 2)])
su = login(RU)
home = get(su, "/").text
check("AE: in the assignee's My Tasks, without the case description", f"/Pharmacovigilance/Details/{ae}" in home and "E2E secret description" not in home)
post_form(su, f"/Pharmacovigilance/CompleteEvaluation/{ae}", f"/Pharmacovigilance/Details/{ae}", {"email": RU, "pwd": PW})
c = current("Pharmacovigilance", ae)
check("AE: Complete Evaluation starts the planned Approve for the RM", c.get(2, {}).get("AssignedToUserId") == ids[RM] and c[2].get("StartedOn"), c)
reg = soup_of(login(RM), "/Pharmacovigilance")
check("AE: register shows Assigned to and an Assigned to me filter", "Ar RegulatoryManager" in reg.get_text() and reg.select_one("#filterMine") is not None)

# ── Periodic reports ────────────────────────────────────────────────────────────────────────────────
pid = new_record("PVPeriodicReport", "Title", "PSUR-AR", {"Status": 0, "CreatedBy": ADMIN, "CreatedOn": NOW, "DueDate": FUTURE})
s = login()
p, people, nxt = panel(s, "PVPeriodicReports", pid)
check("PSUR: Responsibilities panel shown", p is not None and ids[RM] in people, people)
plan(s, "PVPeriodicReports", pid, [(0, ids[RU], ""), (1, ids[QM], 5)])
post_form(login(RU), "/PVPeriodicReports/Transition", f"/PVPeriodicReports/Details/{pid}", {"id": pid, "newStatus": "UnderReview"})
c = current("PVPeriodicReports", pid)
check("PSUR: sending it for review starts the planned review for the QM", c.get(1, {}).get("AssignedToUserId") == ids[QM] and c[1].get("StartedOn"), c)
rep = get(login(QM), "/Reports/TaskAssignments").text
check("Task Assignments report lists Batch Release, adverse events and PSUR",
      f"/Release/Details/{rel}" in rep and f"/Pharmacovigilance/Details/{ae}" in rep and f"/PVPeriodicReports/Details/{pid}" in rep)

# ── signals are not part of task assignment (they keep their own "Assigned To" field) ───────────────
sid = new_record("PVSignalReview", "MedDRAPT", "SIG-AR", {"Status": 0, "DetectedBy": ADMIN, "DetectedOn": NOW, "CreatedOn": NOW, "TriggerCount": 3})
check("signals: no Responsibilities panel", soup_of(login(), f"/PVSignalReview/Details/{sid}").select_one("#assignment-panel") is None)

four_eyes(True)
exec_sql("update SystemSettings set EnforceFourEyesPV=1")
sys.exit(summary())
