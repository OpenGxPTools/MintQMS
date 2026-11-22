"""Reference data (Products, Materials, Processes, Assets, Services, Customers): approval under the four-eyes rule.

For each module, through the pages: Submit for Review records who submitted it (SubmittedBy/SubmittedOn); the
Administrator is not offered Approve and is refused when posting it (approval is for the Quality Manager and the
Authorised Person); the person who submitted it is refused (record and audit trail unchanged, the message names
the rule); the person who made the last change (EditedBy) is refused too; another Quality Manager approves it;
with the rule off the submitter may approve. Reference data never appears in the work lists or the Task
Assignments report (four-eyes only, no task assignment).
"""
from workflow_lib import *

X = "rf-x@e2e.local"     # did the work
Y = "rf-y@e2e.local"     # another Quality Manager
for u in (X, Y):
    ensure_user(u, ["QualityManager"], "RefData", u[3])
WORDS = [w.lower() for w in any_language("Four-eyes rule")]


def at_review(m, submitter):
    """A Draft record submitted for review by `submitter` through the page."""
    rid = new_record(m["table"], m["uniq"], m["prefix"], m["init"])
    s = login(submitter)
    post_form(s, f"/{m['ctrl']}/SubmitForReview", f"/{m['ctrl']}/Details/{rid}", {"id": rid})
    return rid


def approve_as(m, rid, email):
    before, audits = row(m["table"], rid), len(audit_rows(m, rid))
    _, msg = sign(login(email), m, rid, "Details", {}, email)
    after = row(m["table"], rid)
    return after["Status"], msg, before == after and len(audit_rows(m, rid)) == audits


four_eyes(True)
for m in REF_MODULES:
    n = m["name"]
    rid = at_review(m, X)
    r = row(m["table"], rid)
    check(f"{n}: Submit for Review records who submitted it", r["Status"] == 3 and r["SubmittedBy"] == X and r["SubmittedOn"], r)

    page = get(login(PURE_ADMIN), f"/{m['ctrl']}/Details/{rid}").text
    check(f"{n}: the Administrator is not offered Approve", 'data-bs-target="#approveModal"' not in page)
    st, msg, same = approve_as(m, rid, PURE_ADMIN)
    check(f"{n}: the Administrator cannot approve (refused, unchanged)", st == 3 and same, (st, msg))

    st, msg, same = approve_as(m, rid, X)
    check(f"{n}: the submitter is refused (record and audit trail unchanged)", st == 3 and same, (st, msg))
    check(f"{n}: the refusal names the four-eyes rule", any(w in msg.lower() for w in WORDS), msg)

    exec_sql(f'update "{m["table"]}" set SubmittedBy=?, EditedBy=? where Id=?', ("someone-else@e2e.local", X, rid))
    st, msg, same = approve_as(m, rid, X)
    check(f"{n}: the person who made the last change is refused", st == 3 and same and any(w in msg.lower() for w in WORDS), (st, msg))

    st, msg, _ = approve_as(m, rid, Y)
    r = row(m["table"], rid)
    check(f"{n}: another Quality Manager approves it", st == 1 and r["ApprovedBy"] == Y, (st, msg))

    rid2 = at_review(m, X)
    four_eyes(False)
    st, msg, _ = approve_as(m, rid2, X)
    check(f"{n}: with the rule off, the submitter may approve", st == 1, (st, msg))
    four_eyes(True)

# no task assignment for reference data
rid = at_review(REF_MODULES[0], X)
s = login(Y)
home = get(s, "/").text
check("reference data is not in the home work lists", f"/Products/Details/{rid}" not in home)
rep = get(s, "/Reports/TaskAssignments").text
check("reference data is not in the Task Assignments report", "/Products/Details/" not in rep)
check("no Responsibilities panel on reference data", "Assign / plan" not in get(s, f"/Products/Details/{rid}").text)

four_eyes(True)
sys.exit(summary())
