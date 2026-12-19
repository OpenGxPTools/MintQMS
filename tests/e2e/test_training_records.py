#!/usr/bin/env python3
"""Training record per person (1.5.0): who may open whose record; the four sections (required now — same state as
the Training Matrix —, training history with failed and cancelled attempts and the reason, proposed trainings and
retraining, roles and account); no blanks; deactivated people still selectable; Excel export; the links to it."""
import io, sys, uuid, zipfile, html as _h
from bs4 import BeautifulSoup
from e2e_lib import *

P = "tr" + uuid.uuid4().hex[:5]
QM, TR, OPS, OTHER, GONE = (f"{P}.{n}@e2e.local" for n in ("qm", "tr", "ops", "other", "gone"))
ids = {QM: ensure_user(QM, ["QualityManager"], "Quinn", "Record"), TR: ensure_user(TR, ["Trainer"], "Tess", "Record"),
       OPS: ensure_user(OPS, [], "Olly", "Record"), OTHER: ensure_user(OTHER, ["OperationsUser"], "Otto", "Other"),
       GONE: ensure_user(GONE, ["QualityUser"], "Gil", "Gone")}
exec_sql("update AspNetUsers set LockoutEnd='9999-12-31' where Email=?", (GONE,))   # deactivated


def as_(e):
    return login(e)


def denied(r):
    return r.status_code == 403 or (r.status_code in (301, 302) and "AccessDenied" in r.headers.get("Location", ""))


# a live document that requires Operations User training (Competency Assessment)
exec_sql("""insert into AppDocument (DocumentId, Title, Description, Version, FileType, FileExtension, AuthoredBy, AuthoredOn,
            IsLocked, IsDeleted, Status, TrainingRequired, PeriodicReviewRequired, IsExternal, RetentionExtended, Content)
            values (?,?,'e2e',1.0,'text/plain','.txt',?,datetime('now'),0,0,5,1,0,0,0,?)""", (f"{P}-SOP", f"{P} SOP", QM, b"x"))
DOC = q1("select Id from AppDocument where DocumentId=?", (f"{P}-SOP",))["Id"]
exec_sql("insert into TrainingRoleRequirement (AppDocumentId, RoleName, TrainingType, InForceFrom, CreatedOn, CreatedBy) values (?, 'OperationsUser', 2, datetime('now','-1 day'), datetime('now'), ?)", (DOC, QM))

# the person gets the role through the screens (account history; MintQMS proposes the training)
ROLES = [r["Name"] for r in q("select Name from AspNetRoles order by Name")]
data = {"UserId": str(ids[OPS]), "IsActive": "true", "APQualification": ""}
for i, r in enumerate(ROLES):
    data[f"Roles[{i}].RoleName"] = r
    data[f"Roles[{i}].IsSelected"] = "true" if r == "OperationsUser" else "false"
post_form(as_(ADMIN), "/AppUsers/ManageRoles", f"/AppUsers/ManageRoles?userId={ids[OPS]}", data)

# history: a failed attempt, a second attempt, and a training the person was removed from (with the reason)
def training(no, typ, status=0):
    exec_sql("""insert into Training (TrainingId, Name, Description, CreatedOn, PolicyId, PolicyTitle, TrainerId, TrainerEmail, Status,
                IsDeleted, RetentionExtended, TrainingType, SourceDocumentVersion) values (?,?,'',datetime('now'),?,'x',?,?,?,0,0,?,1.00)""",
             (no, f"{P} {no}", DOC, str(ids[TR]), TR, status, typ))
    return q1("select Id from Training where TrainingId=?", (no,))["Id"]
T1 = training(f"{P}-T1", 2)
exec_sql("""insert into UserTraining (TraineeId, TrainingId, Status, AssignedViaRole, ReadAcknowledgedOn, CompetencyVerifiedBy,
            CompetencyVerifiedOn, CompetencyNotes) values (?,?,4,'OperationsUser',datetime('now','-2 day'),?,datetime('now','-1 day'),'needs practice')""",
         (ids[OPS], T1, TR))
exec_sql("insert into UserTraining (TraineeId, TrainingId, Status, AssignedViaRole) values (?,?,0,'OperationsUser')", (ids[OPS], T1))
T2 = training(f"{P}-T2", 1)
exec_sql("insert into UserTraining (TraineeId, TrainingId, Status) values (?,?,5)", (ids[OPS], T2))
exec_sql("""insert into MasterDataAuditLog (EntityType, ParentId, Action, FromStatus, ToStatus, PerformedBy, PerformedOn, Notes)
            values ('Training', ?, 'Trainee Removed', 'Scheduled', 'Cancelled', ?, datetime('now'), ?)""",
         (T2, QM, f"Olly Record ({OPS}): moved to another site"))
exec_sql("insert into TrainingProposal (AppDocumentId, TraineeId, Reason, TrainingType, Status, CreatedOn, DecidedOn, DecisionNote) values (?,?,1,1,2,datetime('now'),datetime('now'),'already trained elsewhere')",
         (DOC, ids[OPS]))

# ── who may open whose record ──
check("a Quality Manager opens anyone's record", get(as_(QM), f"/TrainingRecords?userId={ids[OPS]}").status_code == 200)
check("a Trainer opens anyone's record", get(as_(TR), f"/TrainingRecords?userId={ids[OPS]}").status_code == 200)
check("the Administrator can read records", get(as_(PURE_ADMIN), f"/TrainingRecords?userId={ids[OPS]}").status_code == 200)
r = get(as_(OTHER), f"/TrainingRecords?userId={ids[OPS]}", allow_redirects=False)
check("an Operations User cannot open someone else's record", denied(r), r.status_code)
r = get(as_(OTHER), f"/TrainingRecords/Export/{ids[OPS]}", allow_redirects=False)
check("…nor export it", denied(r), r.status_code)
mine = get(as_(OPS), "/TrainingRecords/Mine")
check("everyone opens their own record", mine.status_code == 200 and "Olly Record" in mine.text)
check("…and exports it", get(as_(OPS), f"/TrainingRecords/Export/{ids[OPS]}").status_code == 200)

# ── the picker: deactivated people stay selectable ──
pk = BeautifulSoup(get(as_(QM), "/TrainingRecords").text, "html.parser")
opt = pk.select_one(f"#userId option[value='{ids[GONE]}']")
check("picker lists deactivated people (leavers' files matter in audits), marked", opt is not None and has(opt.get_text(), "Deactivated"),
      opt and opt.get_text())
check("without a person: an explanation, no record", pk.select_one("#recordEmpty") is not None and pk.select_one("#recordHeader") is None)

# ── the four sections ──
page = get(as_(QM), f"/TrainingRecords?userId={ids[OPS]}").text
soup = BeautifulSoup(page, "html.parser")
check("header: name, roles, generated by and when", "Olly Record" in soup.select_one("#recordHeader").get_text()
      and has(soup.select_one("#recordRoles").get_text(), "Operations User") and soup.select_one("#recordGenerated") is not None)
cur = soup.select("#currentTable tbody tr")
row = next((tr for tr in cur if f"{P}-SOP" in tr.get_text()), None)
mx = BeautifulSoup(get(as_(QM), f"/TrainingMatrix?personId={ids[OPS]}&documentId={DOC}").text, "html.parser") \
    .select_one(f"#personMatrix td[data-user='{ids[OPS]}'][data-doc='{DOC}']")
check("required now: the document the role requires, with the Training Matrix's state",
      row is not None and mx is not None and row.select_one("td[data-cell]")["data-cell"] == mx["data-cell"],
      (row and row.get_text(" ", strip=True)[:120], mx and mx.get("data-cell")))
hist = {tr["data-status"]: tr for tr in soup.select("#historyTable tbody tr")}
check("history: the failed attempt is kept, with the verifier and the notes",
      "Failed" in hist and "needs practice" in hist["Failed"].get_text() and TR in hist["Failed"].get_text())
check("history: the new attempt is listed too", "Scheduled" in hist)
check("history: the cancelled place shows why", "Cancelled" in hist and "moved to another site" in hist["Cancelled"].get_text())
check("history: through which role", has(hist["Failed"].get_text(), "Operations User"))
check("proposals: the declined retraining with its reason", "already trained elsewhere" in soup.select_one("#proposalsTable").get_text())
# ── readable with many lines (1.5.0 review): summary, filters (screen only), open proposals first ──
summ = soup.select_one("#recordSummary")
cur_n = len(soup.select("#currentTable tbody tr"))
badges = {b["data-cell"]: int(b["data-count"]) for b in summ.select("#summaryCurrent [data-cell]")}
check("summary: required-now total and per-state counts add up", sum(badges.values()) == cur_n
      and f"{cur_n}" in summ.select_one("#summaryCurrent").get_text(), (badges, cur_n))
check("summary: history line count", str(len(soup.select("#historyTable tbody tr"))) in summ.select_one("#summaryHistory").get_text())
check("required now: 'Only show outstanding' switch, each line marked",
      soup.select_one("#onlyOutstanding") is not None and all(tr.get("data-outstanding") in ("0", "1") for tr in cur))
check("history: search box and status filter with the statuses present",
      soup.select_one("#historySearch") is not None
      and {o["value"] for o in soup.select("#historyStatus option") if o["value"]} == set(hist))
rv = hist["Failed"].select_one("td.read-verified")
check("history: read and verified dates share one column (two lines, the verifier named)",
      rv is not None and len(rv.find_all("div")) == 2 and TR in rv.get_text(), rv and rv.get_text(" ", strip=True))
check("history: search text carries training, document and notes", "needs practice" in hist["Failed"]["data-search"]
      and f"{P}-sop".lower() in hist["Failed"]["data-search"])
prow = soup.select("#proposalsTable tbody tr")
decided = [tr for tr in prow if tr["data-decided"] == "1"]
opened = [tr for tr in prow if tr["data-decided"] == "0"]
check("proposals: waiting ones listed before decided ones",
      [tr["data-decided"] for tr in prow] == sorted(tr["data-decided"] for tr in prow), [tr["data-decided"] for tr in prow])
if opened:
    check("proposals: decided ones folded away on screen while some wait (switch to show them)",
          all("f-out" in (tr.get("class") or []) for tr in decided) and soup.select_one("#showDecided") is not None
          and not soup.select_one("#showDecided").has_attr("checked"))
else:
    check("proposals: nothing waiting → decided ones shown", not any("f-out" in (tr.get("class") or []) for tr in prow))
check("picker: the Person list is itself the search box (no separate box)",
      pk.select_one("select#userId[data-search]") is not None and pk.select_one("#personSearch") is None)
acct = soup.select_one("#accountTable")
check("roles and account: the role added, by whom", acct is not None and has(acct.get_text(), "Role Added") and has(acct.get_text(), "Operations User"))
blank = [td for t in ("#currentTable", "#historyTable", "#proposalsTable", "#accountTable") for td in soup.select(f"{t} td")
         if not td.get_text(strip=True)]
check("no blank cells (— where there is no value)", not blank, [str(x)[:80] for x in blank[:5]])

# ── export ──
x = get(as_(QM), f"/TrainingRecords/Export/{ids[OPS]}")
z = zipfile.ZipFile(io.BytesIO(x.content))
sheets = [n for n in z.namelist() if n.startswith("xl/worksheets/sheet")]
text = _h.unescape("".join(z.read(n).decode() for n in z.namelist() if n.endswith(".xml")))
check("Excel: four sheets plus export information", len(sheets) == 5, sheets)
check("Excel: the failed attempt and the cancelled place are in it", "needs practice" in text and "moved to another site" in text)
import json, os
_tr = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Resources/Localization/translations.json"), encoding="utf-8"))
_k = "Required now: {0} documents"
_heads = [_k.split("{0}")[0]] + [v.split("{0}")[0] for l, v in _tr[_k].items() if l != "note"]
check("Excel: the summary line is on the first sheet", any(h in text for h in _heads), _heads)

# ── the links to it ──
mt = get(as_(QM), f"/TrainingMatrix?personId={ids[OPS]}").text
check("Training Matrix: the person's name opens their record", f"/TrainingRecords?userId={ids[OPS]}" in mt)
check("menu: Training Records for a Quality Manager", 'id="menuTrainingRecords"' in get(as_(QM), "/").text)
check("menu: not for an Operations User", 'id="menuTrainingRecords"' not in get(as_(OTHER), "/").text)
check("My Training: My training record", 'id="myTrainingRecord"' in get(as_(OPS), "/Trainings/MyTraining").text)
check("Profile: My training record", 'id="profileTrainingRecord"' in get(as_(OPS), "/Identity/Account/Manage").text)
check("Settings → Users: a training record link per person", f"/TrainingRecords?userId={ids[OPS]}" in get(as_(ADMIN), "/AppUsers").text)

sys.exit(summary())
