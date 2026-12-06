"""Four-eyes rule in pharmacovigilance (System Settings → Enforce Four-Eyes Rule in Pharmacovigilance, on by default).

Through the pages:
  * Adverse events: Complete Evaluation records the evaluator; the evaluator cannot Approve (case and audit trail
    unchanged, the message names the rule); another person approves; Reject and Send Back clear the evaluator, so
    whoever evaluates again counts.
  * Signals: putting a signal under review, or changing its assessment notes, records the assessor; the assessor
    cannot Confirm or Refute it; another person can; sending it back to Open clears the assessor.
  * Periodic reports (PSUR): submitting for review records the preparer; the preparer cannot Submit to Authority;
    another person can; back to preparation clears the preparer.
  * The two switches are independent: the PV switch off lets the evaluator approve while the general switch stays
    on; the general switch off does not turn the PV rule off.
  * The roles in workflow-rules.json for the PV four-eyes steps match a live try with every role.
  * Settings: the PV switch is shown and on for a new site, a change is in the settings audit trail, and only an
    Administrator can change it.
"""
import json, os
from workflow_lib import *

HERE = os.path.dirname(os.path.abspath(__file__))
RULES = json.load(open(os.path.join(HERE, "..", "..", "Resources", "Workflow", "workflow-rules.json"), encoding="utf-8"))
X = "pv-x@e2e.local"     # did the work
Y = "pv-y@e2e.local"     # another Regulatory Manager
for u in (X, Y):
    ensure_user(u, ["RegulatoryManager"], "PvFour", u[3])
WORDS = [w.lower() for w in any_language("Four-eyes rule")]


def pv_switch(on):
    exec_sql("update SystemSettings set EnforceFourEyesPV=?", (1 if on else 0,))


def alert(s, r):
    loc = r.headers.get("Location", "")
    if not loc or "AccessDenied" in loc:
        return ""
    if loc.startswith("http"):
        loc = "/" + loc.split("/", 3)[3]
    soup = BeautifulSoup(get(s, loc).text, "html.parser")
    return " ".join(e.get_text(" ") for e in soup.select(".alert-danger, .alert-warning")).strip()


def post_as(email, path, page, data):
    s = login(email)
    r = post_form(s, path, page, data)
    return alert(s, r)


# ── adverse events ──────────────────────────────────────────────────────────────────────────────────
def new_case(status=0):
    num = f"AE-FE-{run}-{uuid.uuid4().hex[:4]}"
    exec_sql("""insert into AdverseEvent (AENumber, ReportDate, ReportType, ReportSource, Status, IsSerious,
                SeriousnessCriteria, IsFatalOrLifeThreatening, IsLocked, AEDescription, MedicalNarrative,
                SignalDetected, CreatedBy, CreatedOn)
                values (?, ?, 0, 0, ?, 0, 0, 0, 0, 'E2E rash after dose', 'E2E narrative', 0, 'e2e', ?)""",
             (num, NOW, status, NOW))
    ae = q1("select Id from AdverseEvent where AENumber=?", (num,))["Id"]
    exec_sql("insert into AEReporter (AdverseEventId, ReporterName, Type) values (?, 'E2E Reporter', 0)", (ae,))
    exec_sql("insert into AEPatient (AdverseEventId, PatientIdentifier) values (?, 'E2E-P1')", (ae,))
    exec_sql("insert into AESuspectProduct (AdverseEventId, ProductName) values (?, 'E2E Product')", (ae,))
    return ae


def ae_step(email, ae, action, extra=None):
    return post_as(email, f"/Pharmacovigilance/{action}/{ae}", f"/Pharmacovigilance/Details/{ae}",
                   {"email": email, "pwd": PW, **(extra or {})})


aerow = lambda ae: row("AdverseEvent", ae)
ae_audits = lambda ae: q1("select count(*) n from AEAuditLog where AdverseEventId=?", (ae,))["n"]

four_eyes(True)
pv_switch(True)
ae = new_case()
ae_step(ADMIN, ae, "SubmitForReview")
ae_step(X, ae, "CompleteEvaluation")
r = aerow(ae)
check("AE: Complete Evaluation records the evaluator", r["Status"] == 2 and r["EvaluatedBy"] == X and r["EvaluatedOn"], r)
n = ae_audits(ae)
msg = ae_step(X, ae, "Approve")
check("AE: the evaluator cannot approve (case and audit trail unchanged)", aerow(ae)["Status"] == 2 and ae_audits(ae) == n, msg)
check("AE: the refusal names the four-eyes rule", any(w in msg.lower() for w in WORDS), msg)
ae_step(Y, ae, "Reject", {"comment": "e2e revise"})
check("AE: Reject clears the evaluator", aerow(ae)["Status"] == 1 and not aerow(ae)["EvaluatedBy"], aerow(ae)["EvaluatedBy"])
ae_step(Y, ae, "CompleteEvaluation")
msg = ae_step(X, ae, "Approve")
r = aerow(ae)
check("AE: after Y redid the evaluation, X approves (approver recorded)", r["Status"] == 3 and r["ApprovedBy"] == X and r["ApprovedOn"], (r["Status"], msg))

ae2 = new_case()
ae_step(ADMIN, ae2, "SubmitForReview")
ae_step(X, ae2, "CompleteEvaluation")
ae_step(Y, ae2, "SendBack", {"comment": "e2e"})
check("AE: a case awaiting approval cannot be sent straight back to Draft (Reject returns it one step)",
      aerow(ae2)["Status"] == 2 and aerow(ae2)["EvaluatedBy"] == X, aerow(ae2)["Status"])
ae_step(Y, ae2, "Reject", {"comment": "e2e"})
ae_step(Y, ae2, "SendBack", {"comment": "e2e"})
check("AE: Send Back clears the evaluator", aerow(ae2)["Status"] == 0 and not aerow(ae2)["EvaluatedBy"])

# the two switches are independent
ae3 = new_case()
ae_step(ADMIN, ae3, "SubmitForReview")
ae_step(X, ae3, "CompleteEvaluation")
four_eyes(False)
ae_step(X, ae3, "Approve")
check("switches: the general switch off does not turn the PV rule off", aerow(ae3)["Status"] == 2)
four_eyes(True)
pv_switch(False)
ae_step(X, ae3, "Approve")
check("switches: with the PV switch off, the evaluator may approve", aerow(ae3)["Status"] == 3)
pv_switch(True)

# ── signals ─────────────────────────────────────────────────────────────────────────────────────────
sig_m = dict(table="PVSignalReview")


def new_signal():
    return new_record("PVSignalReview", "MedDRAPT", "SIG-FE", {"Status": 0, "DetectedBy": ADMIN, "DetectedOn": NOW, "CreatedOn": NOW,
                                                              "TriggerCount": 3, "AssessmentNotes": None, "AssessedBy": None})


def sig_move(email, sid, to, pwd=PW):
    return post_as(email, "/PVSignalReview/Transition", f"/PVSignalReview/Details/{sid}",
                   {"id": sid, "newStatus": to, "email": email, "pwd": pwd})


sig = lambda sid: row("PVSignalReview", sid)
sid = new_signal()
sig_move(X, sid, "UnderReview")
check("signal: putting it under review records the assessor", sig(sid)["Status"] == 1 and sig(sid)["AssessedBy"] == X, sig(sid)["AssessedBy"])
msg = sig_move(X, sid, "Confirmed")
check("signal: the assessor cannot confirm it", sig(sid)["Status"] == 1 and any(w in msg.lower() for w in WORDS), msg)
msg = sig_move(X, sid, "Refuted")
check("signal: the assessor cannot refute it", sig(sid)["Status"] == 1, msg)
sig_move(Y, sid, "Confirmed", pwd="wrong-password")
check("signal: the decision is electronically signed (wrong password refused)", sig(sid)["Status"] == 1)
s = login(Y)
post_form(s, "/PVSignalReview/Transition", f"/PVSignalReview/Details/{sid}", {"id": sid, "newStatus": "Confirmed"})
check("signal: the decision without a signature is refused", sig(sid)["Status"] == 1)
page = get(login(PURE_ADMIN), f"/PVSignalReview/Details/{sid}").text
check("signal: the Administrator is not offered Confirm / Refute", "#confirmSignalModal" not in page and "#refuteSignalModal" not in page)
sig_move(PURE_ADMIN, sid, "Confirmed")
check("signal: the Administrator cannot confirm it", sig(sid)["Status"] == 1)
sig_move(Y, sid, "Confirmed")
check("signal: another person confirms it", sig(sid)["Status"] == 2 and sig(sid)["ReviewedBy"] == Y, sig(sid))

sid = new_signal()
sig_move(X, sid, "UnderReview")
s = login(Y)
page = get(s, f"/PVSignalReview/Edit/{sid}").text
fields = form_fields(page, f"/PVSignalReview/Edit")
if fields is not None:
    fields["AssessmentNotes"] = "E2E assessment by Y"
    post_form(s, f"/PVSignalReview/Edit/{sid}", f"/PVSignalReview/Edit/{sid}", fields)
check("signal: changing the assessment notes records their author as assessor", sig(sid)["AssessedBy"] == Y, sig(sid)["AssessedBy"])
sig_move(Y, sid, "Refuted")
check("signal: the notes' author cannot refute it", sig(sid)["Status"] == 1)
sig_move(X, sid, "Open")
check("signal: back to Open clears the assessor", sig(sid)["Status"] == 0 and not sig(sid)["AssessedBy"], sig(sid)["AssessedBy"])

# ── periodic reports ────────────────────────────────────────────────────────────────────────────────
def new_psur():
    return new_record("PVPeriodicReport", "Title", "PSUR-FE", {"Status": 0, "CreatedBy": ADMIN, "CreatedOn": NOW,
                                                                     "DueDate": FUTURE, "PreparedBy": None})


psur = lambda pid: row("PVPeriodicReport", pid)
pid = new_psur()
post_as(X, "/PVPeriodicReports/Transition", f"/PVPeriodicReports/Details/{pid}", {"id": pid, "newStatus": "UnderReview"})
check("PSUR: submitting for review records the preparer", psur(pid)["Status"] == 1 and psur(pid)["PreparedBy"] == X, psur(pid)["PreparedBy"])
msg = post_as(X, f"/PVPeriodicReports/SubmitReport/{pid}", f"/PVPeriodicReports/Details/{pid}", {"id": pid, "email": X, "pwd": PW})
check("PSUR: the preparer cannot submit it", psur(pid)["Status"] == 1 and any(w in msg.lower() for w in WORDS), msg)
post_as(Y, "/PVPeriodicReports/Transition", f"/PVPeriodicReports/Details/{pid}", {"id": pid, "newStatus": "InPreparation"})
check("PSUR: back to preparation clears the preparer", psur(pid)["Status"] == 0 and not psur(pid)["PreparedBy"])
post_as(X, "/PVPeriodicReports/Transition", f"/PVPeriodicReports/Details/{pid}", {"id": pid, "newStatus": "UnderReview"})
post_as(Y, f"/PVPeriodicReports/SubmitReport/{pid}", f"/PVPeriodicReports/Details/{pid}", {"id": pid, "email": Y, "pwd": PW})
check("PSUR: another person submits it", psur(pid)["Status"] == 2, psur(pid)["Status"])

# ── roles of the four-eyes steps (rules file = live role check) ─────────────────────────────────────
pv_switch(False)
role_mail = {r: (PURE_ADMIN if r == "Administrator" else f"bl-{r.lower()}@e2e.local") for r in ROLES}
for r_, e in role_mail.items():
    if r_ != "Administrator":
        ensure_user(e, [r_], "BL", r_)
rules = {m["module"]: m for m in RULES["modules"] if m.get("fourEyesSetting") == "PV"}


def rule_roles(module, action, frm, to):
    return next(s["roles"] for s in rules[module]["steps"] if s["action"] == action and s["from"] == frm and s["to"] == to)


allowed = []
for r_, e in role_mail.items():
    c = new_case()
    exec_sql("update AdverseEvent set Status=2, EvaluatedBy=? where Id=?", ("someone@e2e.local", c))
    ae_step(e, c, "Approve")
    if aerow(c)["Status"] == 3:
        allowed.append(r_)
check("rules = live role check: AE Approve", sorted(allowed) == rule_roles("Pharmacovigilance", "Approve", 2, 3), allowed)
allowed = []
for r_, e in role_mail.items():
    c = new_signal()
    exec_sql("update PVSignalReview set Status=1 where Id=?", (c,))
    sig_move(e, c, "Confirmed")
    if sig(c)["Status"] == 2:
        allowed.append(r_)
check("rules = live role check: signal Confirm", sorted(allowed) == rule_roles("PVSignalReview", "Transition", 1, 2), allowed)
allowed = []
for r_, e in role_mail.items():
    c = new_psur()
    exec_sql("update PVPeriodicReport set Status=1 where Id=?", (c,))
    post_as(e, f"/PVPeriodicReports/SubmitReport/{c}", f"/PVPeriodicReports/Details/{c}", {"id": c, "email": e, "pwd": PW})
    if psur(c)["Status"] == 2:
        allowed.append(r_)
check("rules = live role check: PSUR Submit to Authority", sorted(allowed) == rule_roles("PVPeriodicReports", "SubmitReport", 1, 2), allowed)
pv_switch(True)

# ── the setting ─────────────────────────────────────────────────────────────────────────────────────
s = login()
html = get(s, "/Settings").text
fields = form_fields(html, "/Settings/Save")
check("settings page shows the PV four-eyes switch, on", fields is not None and fields.get("EnforceFourEyesPV") == "true",
      fields and fields.get("EnforceFourEyesPV"))
fields["OrganisationName"] = fields.get("OrganisationName") or "E2E Organisation"
fields["OrganisationAddress"] = fields.get("OrganisationAddress") or "1 Test Street"
before = len(q("select Id from SettingsAuditLog where FieldName='EnforceFourEyesPV'"))
post_form(s, "/Settings/Save", "/Settings", {**fields, "EnforceFourEyesPV": "false"})
v = q1("select EnforceFourEyes g, EnforceFourEyesPV p from SystemSettings")
check("Administrator turns the PV switch off (the general switch stays on)", v["p"] == 0 and v["g"] == 1, dict(v))
log = q("select OldValue, NewValue from SettingsAuditLog where FieldName='EnforceFourEyesPV' order by Id")
check("the change is in the settings audit trail", len(log) == before + 1 and log[-1]["NewValue"] == "False", log[-1:])
html = get(s, "/Settings").text
check("with the PV switch off, the page shows the GVP note",
      any(w.lower() in __import__("html").unescape(html).lower() for w in any_language("GVP note: with this rule off, one person can do and approve the same pharmacovigilance work.")))
pv_switch(True)
ensure_user("pv-qm@e2e.local", ["QualityManager"], "Pv", "QM")
s = login("pv-qm@e2e.local")
post_form(s, "/Settings/Save", "/Settings", {**fields, "EnforceFourEyesPV": "false"})
check("a Quality Manager cannot change it", q1("select EnforceFourEyesPV v from SystemSettings")["v"] == 1)

four_eyes(True)
pv_switch(True)
sys.exit(summary())
