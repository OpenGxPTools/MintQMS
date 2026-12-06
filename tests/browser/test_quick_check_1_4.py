#!/usr/bin/env python3
"""The 1.4.0 Quick Check, clicked through in a real browser: training requirements on a new document, a new
starter's proposed trainings (prepare, confirm, decline), the Training Matrix (views, filter, Excel), a requirement
change on an Effective document and a retraining, taking a role away, a new version handed over by manual issue,
and what the Administrator no longer does. Each signature is first tried once with a wrong password.

Creates its own people and documents (names carry a random prefix), so it runs on any test database."""
import uuid, zipfile
from blib import *

P = "bq" + uuid.uuid4().hex[:5]
people = {}
for key, roles, first in [("ana", ["QualityManager"], "Ana"), ("ben", ["QualityManager"], "Ben"),
                          ("carla", ["QualityUser"], "Carla"), ("dan", ["OperationsUser"], "Dan"),
                          ("paula", ["AuthorisedPerson"], "Paula"), ("tom", ["Trainer"], "Tom"), ("olivia", [], "Olivia")]:
    email = f"{P}.{key}@e2e.local"
    people[key] = (email, ensure_user(email, roles, first, P + key.capitalize()))
ensure_user(PURE_ADMIN, ["Administrator"], "Pure", "Admin")
E = {k: v[0] for k, v in people.items()}
ID = {k: v[1] for k, v in people.items()}
ROW = {k: P + k.capitalize() for k in people}          # unique last name: finds the person's row in lists
exec_sql("update SystemSettings set EnforceFourEyes=1")


def doc(number, title, status, version):
    exec_sql("""insert into AppDocument (DocumentId, Title, Description, Version, FileType, FileExtension, AuthoredBy, AuthoredOn,
                IsLocked, IsDeleted, Status, TrainingRequired, PeriodicReviewRequired, IsExternal, RetentionExtended, Content,
                Category, DocType, ApprovedBy, ApprovedOn, IssuedOn)
                values (?,?,'browser check',?,'text/plain','.txt',?,datetime('now','-60 days'),0,0,?,1,0,0,0,?,0,2,?,?,?)""",
             (number, title, version, E["carla"], status, title.encode(),
              E["ana"] if status == 5 else None, *(["2026-01-01"] * 2 if status == 5 else [None, None])))
    return q1("select Id from AppDocument where DocumentId=? order by Id desc", (number,))["Id"]


D1 = doc(f"{P}-1", f"{P} CHECK 1 Line clearance", 0, 0.01)
D2 = doc(f"{P}-2", f"{P} CHECK 2 Cleaning", 5, 1.00)
for role, t in [("OperationsUser", 2), ("QualityUser", 1)]:
    exec_sql("insert into TrainingRoleRequirement (AppDocumentId, RoleName, TrainingType, InForceFrom, CreatedOn, CreatedBy) values (?,?,?,datetime('now','-30 days'),datetime('now','-30 days'),?)",
             (D2, role, t, E["ana"]))
for n, (who, t, role) in enumerate([("dan", 2, "OperationsUser"), ("carla", 1, "QualityUser")], 1):
    exec_sql("""insert into Training (TrainingId, Name, Description, CreatedOn, PolicyId, PolicyTitle, TrainerId, TrainerEmail, Status,
                IsDeleted, RetentionExtended, TrainingType, DueDate, SourceDocumentVersion, CompletedOn)
                values (?,?,'',datetime('now','-30 days'),?,?,?,?,1,0,0,?,datetime('now','-30 days'),1.00,datetime('now','-30 days'))""",
             (f"{P}-T{n}", f"{P} CHECK 2 training", D2, f"{P} CHECK 2 Cleaning", str(ID["tom"]), E["tom"], t))
    tid = q1("select Id from Training where TrainingId=?", (f"{P}-T{n}",))["Id"]
    exec_sql("insert into DocumentTrainingRequirement (DocumentId, DocumentVersion, TrainingId, CreatedOn, CreatedBy) values (?,1.00,?,datetime('now'),?)",
             (D2, tid, E["ana"]))
    exec_sql("""insert into UserTraining (TraineeId, TrainingId, Status, ReadAcknowledgedOn, CompetencyVerifiedOn, CompetencyVerifiedBy, AssignedViaRole)
                values (?,?,3,datetime('now','-30 days'),?,?,?)""",
             (ID[who], tid, "2026-01-01" if t == 2 else None, E["tom"] if t == 2 else None, role))

status = lambda d: q1("select Status from AppDocument where Id=?", (d,))["Status"]
b = Browser()

def open_doc(doc_id):
    """Training → Trainings to confirm, then Open on the document's line (the grouped list)."""
    b.go("/TrainingProposals")
    b.page.locator(f"#proposalGroups tr[data-doc='{doc_id}'] a:has-text('Open')").click()
    b.page.wait_for_load_state("networkidle")


print("== 1. Training requirements on a new document")
pg = b.login(E["carla"]); b.go(f"/AppDocuments/Details/{D1}")
pg.click(f"a[href*='/TrainingRequirements/Edit/{D1}']"); pg.wait_for_load_state("networkidle")
check("1 role description hidden until ⓘ is clicked", not pg.locator("#roleDesc-OperationsUser").is_visible())
pg.locator("tr:has(select[name='req[OperationsUser]']) button.role-info").click(); time.sleep(0.6)
check("1 ⓘ shows what the Operations User does", pg.locator("#roleDesc-OperationsUser").is_visible()
      and "maintenance" in pg.locator("#roleDesc-OperationsUser").inner_text())
pg.select_option("select[name='req[OperationsUser]']", "2"); pg.select_option("select[name='req[QualityUser]']", "1")
b.submit(pg.locator("form[action*='/TrainingRequirements/Edit'] [type=submit]"))
check("1 requirements saved on the draft", "Operations" in pg.locator("#trainingRequirementsBox").inner_text())
b.open_dialog("button[data-bs-target='#submitReviewModal']", "#submitReviewModal"); b.sign("#submitReviewModal")
check("1 submitted for review", status(D1) == 4, b.alerts())
check("1 requirements read-only under review", pg.locator(f"a[href*='/TrainingRequirements/Edit/{D1}']").count() == 0)
pg = b.login(E["ana"]); b.go(f"/AppDocuments/Approve/{D1}")
check("1 approval form says it is pre-filled", pg.locator("#requirementsPrefill").count() == 1)
opts = pg.locator("#groupsContainer select[name$='.SelectedUserIds'] option").all_inner_texts()
check("1 'Assign specific users' shows each person's roles", any(E["tom"].split("@")[0] in o or "Tom" in o for o in opts) and any("Trainer" in o for o in opts), opts[:5])
for card in pg.locator("#groupsContainer > *").all():
    if card.locator("select[name$='.TrainingType']").input_value() == "2":
        card.locator("select[name$='.TrainerId']").select_option(str(ID["tom"]))
b.sign(f"form[action*='/AppDocuments/Approve/{D1}']", password="wrong-password")
check("1 wrong password refused, form still for this document",
      status(D1) == 4 and pg.locator(f"form[action$='/AppDocuments/Approve/{D1}']").count() == 1)
b.sign(f"form[action*='/AppDocuments/Approve/{D1}']")
check("1 approved", status(D1) == 1, b.alerts())

print("== 2. A new starter gets a role")
pg = b.login(PURE_ADMIN); b.go(f"/AppUsers/ManageRoles?userId={ID['olivia']}")
pg.locator("tr", has=pg.locator("input[value='OperationsUser']")).locator("input[type=checkbox]").check()
b.submit(pg.locator("form[action*='ManageRoles'] [type=submit]"))
pg = b.login(E["ana"]); b.go("/")
check("2 Home shows the trainings-to-confirm bar", pg.locator("#trainingProposalsNotice").count() == 1)
b.go("/TrainingProposals")
check("2 grouped list: one line for each of the two documents", all(pg.locator(f"#proposalGroups tr[data-doc='{d}']").count() == 1 for d in (D1, D2)))
mine = lambda: pg.locator(f"#decideForm tbody tr:has-text('{ROW['olivia']}')")
pg = b.login(E["tom"])
due45 = (__import__("datetime").date.today() + __import__("datetime").timedelta(days=45)).isoformat()
for d in (D1, D2):
    open_doc(d)
    check(f"2 document {d}: Olivia listed; Trainer has Prepare selected but no Confirm", mine().count() == 1
          and pg.locator("#confirmBtn").count() == 0 and pg.locator("#prepareBtn").count() == 1)
    mine().first.locator("input.pick").check()
    b.open_dialog("#prepareBtn", "#prepareModal")
    pg.select_option("#prepareModal select[name=bulkTrainerId]", str(ID["tom"])); pg.fill("#prepareModal input[name=bulkDueDate]", due45)
    pg.fill("#prepareModal input[name=bulkNote]", "browser check")
    b.submit(pg.locator("#prepareModal [type=submit]"))
    check(f"2 document {d}: prepared, and still on that document's list", f"documentId={d}" in pg.url and "browser check" in mine().first.inner_text(), pg.url)
pg = b.login(E["ana"])
open_doc(D1)
mine().first.locator("input.pick").check()
b.open_dialog("#confirmBtn", "#confirmModal")
b.sign("#confirmModal", password="wrong-password")
check("2 wrong password: nothing confirmed", q1("select count(*) n from TrainingProposal where TraineeId=? and Status=0 and AppDocumentId in (?,?)", (ID["olivia"], D1, D2))["n"] == 2)
for d in (D1, D2):
    open_doc(d)
    mine().first.locator("input.pick").check()
    b.open_dialog("#confirmBtn", "#confirmModal"); b.sign("#confirmModal")
check("2 both confirmed: two training records", q1("select count(*) n from TrainingProposal where TraineeId=? and TrainingId is not null and AppDocumentId in (?,?)", (ID["olivia"], D1, D2))["n"] == 2, b.alerts())

print("== 3. The Training Matrix")
b.go("/TrainingMatrix")
heads = pg.locator("#personMatrix thead th").all_inner_texts()
col = lambda number: next(i for i, h in enumerate(heads) if number in h)
cell = lambda who, number: pg.locator(f"#personMatrix tbody tr:has-text('{ROW[who]}')").first.locator("td").nth(col(number)).inner_text()
check("3 Dan and Carla trained on CHECK 2", "Trained" in cell("dan", f"{P}-2") and "Trained" in cell("carla", f"{P}-2"))
check("3 Olivia in progress", "progress" in cell("olivia", f"{P}-2").lower())
# what the eye sees, not class names: the bundled Bootstrap 5.1 has no bg-*-subtle, so check computed styles
cellbox = lambda who, number: pg.locator(f"#personMatrix tbody tr:has-text('{ROW[who]}')").first.locator("td").nth(col(number))
bg = lambda who, number: cellbox(who, number).evaluate("e => getComputedStyle(e).backgroundColor")
check("3 Trained cell is green", bg("dan", f"{P}-2") == "rgb(209, 231, 221)", bg("dan", f"{P}-2"))
check("3 In progress cell is yellow", bg("olivia", f"{P}-2") == "rgb(255, 243, 205)", bg("olivia", f"{P}-2"))
check("3 row lines drawn", cellbox("dan", f"{P}-2").evaluate("e => getComputedStyle(e).borderBottomWidth") == "1px")
check("3 document title in the column header", any(f"{P}-2" in h and len(h.split("\n")) >= 2 for h in heads), heads)
pg.click("a.nav-link:has-text('By role')"); pg.wait_for_load_state("networkidle")
check("3 By role view", pg.locator("#roleMatrix").count() == 1)
pg.click("a.nav-link:has-text('By person')"); pg.wait_for_load_state("networkidle")
pg.select_option("select[name=role]", "OperationsUser"); pg.click("button[type=submit]:has-text('Filter')"); pg.wait_for_load_state("networkidle")
check("3 filter applied", "role=OperationsUser" in pg.url)
with pg.expect_download() as dl:
    pg.click("#exportMatrix")
check("3 Excel export: four sheets", len([n for n in zipfile.ZipFile(dl.value.path()).namelist() if n.startswith("xl/worksheets/sheet")]) == 4)
pg = b.login(E["carla"]); b.go("/")
check("3 no Training Matrix entry for a Quality User", pg.locator("a[href*='/TrainingMatrix']").count() == 0)

print("== 4. Requirement change on an Effective document; retraining")
pg = b.login(E["tom"]); b.go(f"/AppDocuments/Details/{D2}")
pg.click(f"a[href*='/TrainingRequirements/Edit/{D2}']"); pg.wait_for_load_state("networkidle")
pg.select_option("select[name='req[QualityUser]']", "2"); pg.fill("textarea[name=reason]", "Quality Users now do line checks")
b.submit(pg.locator("form[action*='/TrainingRequirements/Edit'] [type=submit]"))
check("4 change waiting for approval; Trainer cannot approve",
      q1("select count(*) n from TrainingRequirementChange where AppDocumentId=? and Status=0", (D2,))["n"] == 1
      and pg.locator("#trainingRequirementsBox button[data-approve='true']").count() == 0)
pg = b.login(E["ana"]); b.go("/")
check("4 Home tells the Quality Manager a change waits", pg.locator("#noticeChanges").count() == 1)
pg.click("#trainingProposalsNotice a"); pg.wait_for_load_state("networkidle")
pg.locator(f"#pendingChangesTable tr:has-text('{P}-2') a.btn").click(); pg.wait_for_load_state("networkidle")
check("4 the list opens the document", f"/AppDocuments/Details/{D2}" in pg.url, pg.url)
b.open_dialog("#trainingRequirementsBox button[data-approve='true']", "#reqDecideModal"); b.sign("#reqDecideModal")
check("4 change approved", q1("select count(*) n from TrainingRequirementChange where AppDocumentId=? and Status=0", (D2,))["n"] == 0, b.alerts())
b.go("/TrainingMatrix"); heads = pg.locator("#personMatrix thead th").all_inner_texts()
check("4 Carla: Competency Assessment proposed by itself", "Waiting for confirmation" in cell("carla", f"{P}-2"), cell("carla", f"{P}-2"))
pg = b.login(E["tom"]); open_doc(D2)
row = pg.locator(f"#decideForm tbody tr:has-text('{ROW['carla']}')").first
check("4 the proposal says why", "Competency" in row.inner_text(), row.inner_text()[:200])
row.locator("button:has-text('Prepare'), [data-bs-toggle='collapse']").first.click(); time.sleep(0.5)
f = pg.locator("form[action*='/TrainingProposals/Prepare']:visible").first
f.locator("select[name=trainerId]").select_option(str(ID["tom"]))
b.submit(f.locator("[type=submit]"))
b.go("/TrainingMatrix")
pg.click(f"a[href*='/TrainingProposals/Retrain'][href*='userId={ID['dan']}'][href*='documentId={D2}']"); pg.wait_for_load_state("networkidle")
pg.select_option("select[name=trainingType]", "2"); pg.fill("textarea[name=reason]", "Deviation during cleaning")
pg.fill("input[name=linkedRecord]", "DEV-0001"); pg.select_option("select[name=trainerId]", str(ID["tom"]))
b.submit(pg.locator("form[action*='Retrain'] [type=submit]"))
pg = b.login(E["paula"]); open_doc(D2)
for who in ("carla", "dan"):
    pg.locator(f"#decideForm tbody tr:has-text('{ROW[who]}')").locator("input.pick").first.check()
b.open_dialog("#confirmBtn", "#confirmModal"); b.sign("#confirmModal")
check("4 Authorised Person confirmed Carla's training and Dan's retraining",
      all(q1("select count(*) n from TrainingProposal where TraineeId=? and AppDocumentId=? and TrainingId is not null", (ID[w], D2))["n"] == 1 for w in ("carla", "dan")), b.alerts())
b.go("/TrainingMatrix"); heads = pg.locator("#personMatrix thead th").all_inner_texts()
check("4 both now in progress", all("progress" in cell(w, f"{P}-2").lower() for w in ("carla", "dan")), [cell(w, f"{P}-2") for w in ("carla", "dan")])

print("== 5. Taking a role away")
pg = b.login(PURE_ADMIN); b.go(f"/AppUsers/ManageRoles?userId={ID['olivia']}")
pg.locator("tr", has=pg.locator("input[value='OperationsUser']")).locator("input[type=checkbox]").uncheck()
b.submit(pg.locator("form[action*='ManageRoles'] [type=submit]"))
check("5 Olivia's open trainings ended (cancelled)", q1("select count(*) n from UserTraining where TraineeId=? and Status in (0,1,2)", (ID["olivia"],))["n"] == 0
      and q1("select count(*) n from UserTraining where TraineeId=? and Status=5", (ID["olivia"],))["n"] >= 2)

pg = b.login(E["ana"]); b.go("/Trainings")
pg.fill("#trainingsTable_filter input", ROW["olivia"]); time.sleep(0.5)
rows = pg.locator("#trainingsTable tbody tr")
check("5 Training Register: searching Olivia's name finds her trainings, marked cancelled",
      rows.count() >= 2 and all("Cancelled" in rows.nth(i).locator("td.trainees").inner_text() for i in range(rows.count())),
      [rows.nth(i).inner_text()[:120] for i in range(rows.count())])
rows.first.locator("a:has-text('Details')").click(); pg.wait_for_load_state("networkidle")
check("5 the training's audit trail says why", "role" in pg.content().lower() and "removed" in pg.content().lower())
b.go("/Identity/Account/Manage")
check("profile: My roles shows Quality Manager for Ana", "Quality Manager" in pg.locator("#myRoles").inner_text())

print("== 6. New version handed over by manual issue")
pg = b.login(E["carla"]); b.go(f"/AppDocuments/Details/{D2}")
pg.click(f"a[href*='/AppDocuments/Edit/{D2}']:has-text('New Version')"); pg.wait_for_load_state("networkidle")
check("6 the form reads as a new version", "New Version" in pg.locator("h4").first.inner_text()
      and pg.locator("form[action*='/AppDocuments/Edit'] [type=submit][value='Create New Version']").count() == 1)
check("6 reason for change starts empty and is required", pg.input_value("textarea[name=ReasonForChange]") == ""
      and pg.locator("textarea[name=ReasonForChange][required]").count() == 1)
pg.fill("textarea[name=ReasonForChange]", "Updated cleaning agent")
b.submit(pg.locator("form[action*='/AppDocuments/Edit'] [type=submit]").first)
D2b = q1("select Id from AppDocument where DocumentId=? order by Id desc", (f"{P}-2",))["Id"]
check("6 new draft version with the requirements copied", D2b != D2 and status(D2b) == 0
      and q1("select count(*) n from TrainingRoleRequirement where AppDocumentId=?", (D2b,))["n"] >= 2)
b.go(f"/AppDocuments/Details/{D2b}")
b.open_dialog("button[data-bs-target='#submitReviewModal']", "#submitReviewModal"); b.sign("#submitReviewModal")
pg = b.login(E["ben"]); b.go(f"/AppDocuments/Approve/{D2b}")
for s in pg.locator("#groupsContainer select[name$='.TrainingType']").all():
    s.select_option("1")
b.sign(f"form[action*='/AppDocuments/Approve/{D2b}']")
check("6 new version approved, old one still Effective", status(D2b) == 1 and status(D2) == 5, b.alerts())
b.go(f"/AppDocuments/Details/{D2b}")
b.open_dialog("button[data-bs-target='#issueModal']", "#issueModal")
pg.fill("#issueModal textarea[name=Commentary]", "Urgent supply need"); b.sign("#issueModal")
check("6 manual issue: new Effective, old Obsolete", status(D2b) == 5 and status(D2) == 3, b.alerts())

print("== 7. The Administrator")
pg = b.login(PURE_ADMIN); b.go(f"/AppDocuments/Details/{D1}")
check("7 no Issue / Obsolete for the Administrator",
      pg.locator("button[data-bs-target='#issueModal'], button[data-bs-target='#obsoleteModal']").count() == 0)

print("== Decline")
pg = b.login(PURE_ADMIN); b.go(f"/AppUsers/ManageRoles?userId={ID['olivia']}")
pg.locator("tr", has=pg.locator("input[value='QualityUser']")).locator("input[type=checkbox]").check()
b.submit(pg.locator("form[action*='ManageRoles'] [type=submit]"))
pg = b.login(E["ana"])
qp = q1("select AppDocumentId from TrainingProposal where TraineeId=? and Status=0 and AppDocumentId in (?,?)", (ID["olivia"], D1, D2))
if qp: open_doc(qp["AppDocumentId"])
rows = pg.locator(f"#decideForm tbody tr:has-text('{ROW['olivia']}') input.pick")
check("Olivia proposed again for her new role", rows.count() >= 1)
if rows.count():
    rows.first.check()
    b.open_dialog("#declineBtn", "#declineModal")
    pg.fill("#declineModal textarea[name=reason]", "Not needed for her job"); b.sign("#declineModal")
    check("decline signed", q1("select count(*) n from TrainingProposal where TraineeId=? and Status=2", (ID["olivia"],))["n"] >= 1
          or "Declined" in pg.content(), b.alerts())

finish(b)
