"""Screens match the rules (1.3.0): for every module in workflow-rules.json, every state a step starts from and every
role, the step buttons the record page lets that role reach — a form with a submit button, a dialog opened by a
button on the page, or a link to the step's page — are exactly the steps the rules (and so the server) allow that
role from that state. Catches a button shown to a role the server refuses, and a step a role may sign but has no
button for. Copies the newest record of each module made by the earlier suites and sets its state.
"""
import json, os, re
from workflow_lib import *


RULES = json.load(open(os.path.join(HERE, "..", "..", "Resources", "Workflow", "workflow-rules.json"), encoding="utf-8"))
ENUM = {"PVPeriodicReports": dict(InPreparation=0, UnderReview=1, Submitted=2, Accepted=3),
        "PVSignalReview": dict(Open=0, UnderReview=1, Confirmed=2, Refuted=3, Closed=4)}
# Steps allowed by the server but deliberately without a button (none).
KNOWN_NOT_SHOWN = {}
users = {r: ensure_user(f"sr-{r.lower()}@e2e.local", [r], "Screen", r) for r in ROLES}
sess = {}
four_eyes(True)


def session(r):
    if r not in sess:
        sess[r] = login(f"sr-{r.lower()}@e2e.local")
    return sess[r]


def reachable(html, ctrl, actions):
    soup = BeautifulSoup(html, "html.parser")
    triggers = {t.get("data-bs-target") or t.get("href") for t in soup.select("[data-bs-target],[href^='#']")
                if not t.find_parent(class_="modal")}
    found = set()
    for f in soup.select("form"):
        if (f.get("method") or "get").lower() != "post":
            continue
        m = re.match(rf"^/{ctrl}/(\w+)(?:/\d+)?$", f.get("action") or "")
        if not m or m.group(1) not in actions:
            continue
        modal = f.find_parent(class_="modal")
        if modal is not None:
            if f"#{modal.get('id')}" not in triggers:
                continue
        elif not f.select("[type=submit]:not([disabled])") and not f.select("button:not([type]):not([disabled])"):
            continue
        key = m.group(1)
        if key == "Transition":
            ns = f.select_one("[name=newStatus]")
            key = (key, ENUM.get(ctrl, {}).get(ns.get("value") if ns else "", ns.get("value") if ns else None))
        found.add(key)
    for a in soup.select("a[href]"):
        if a.find_parent(class_="modal"):
            continue
        m = re.match(rf"^/{ctrl}/(\w+)(?:/\d+)?(?:\?.*)?$", a["href"])
        if m and m.group(1) in actions and m.group(1) not in ("Details", "Transition"):
            found.add(m.group(1) + " (link)")
    return found


def applies(step, rec):
    c = step.get("onlyIf")
    return not c or rec.get(c["field"]) == (int(c["equals"]) if isinstance(c["equals"], bool) else c["equals"])


problems = 0
ONLY = os.environ.get("ONLY")
for mod in RULES["modules"]:
    if ONLY and mod["module"] not in ONLY.split(","):
        continue
    ctrl = mod["module"]
    table = mod["entity"].split(".")[-1]
    tables = {r["name"] for r in q("select name from sqlite_master where type='table'")}
    if table not in tables:
        table = next((t for t in (table + "s", table.replace("Record", "Records")) if t in tables), table)
    lock = " where IsLocked=0" if any(c["name"] == "IsLocked" for c in columns(table)) else ""
    src = q1(f'select Id from "{table}"{lock} order by Id desc limit 1')
    if not src:
        check(f"{ctrl}: a record to copy (made by an earlier suite)", False, table); continue
    actions = {s["action"] for s in mod["steps"]}
    for state in sorted({s["from"] for s in mod["steps"]}):
        cols = [c["name"] for c in columns(table)]
        uniq = mod.get("numberField") or next((c for c in cols if c == mod["entity"] + "Id" or c.endswith("Number")), None) \
            or next(c["name"] for c in columns(table) if (c["type"] or "").upper() == "TEXT" and not c["notnull"] is None)
        rid = copy_record(table, uniq, "SR", src["Id"])
        exec_sql(f'update "{table}" set Status=? where Id=?', (state, rid))
        rec = row(table, rid)
        for role in ROLES:
            want = set()
            for s in mod["steps"]:
                if s["from"] == state and role in s["roles"] and applies(s, rec):
                    want.add(("Transition", s["to"]) if s["action"] == "Transition" else s["action"])
            r = get(session(role), f"/{ctrl}/Details/{rid}")
            have = reachable(r.text, ctrl, actions) if r.status_code == 200 else set()
            have_n = {h.replace(" (link)", "") if isinstance(h, str) else h for h in have}
            extra, missing = have_n - want, want - (have_n | KNOWN_NOT_SHOWN.get((ctrl, state), set()))
            if extra or missing:
                problems += 1
                check(f"{ctrl} state {state}, {role}: buttons match the rules", False,
                      (f"shown but refused {sorted(map(str, extra))} " if extra else "")
                      + (f"allowed but no button {sorted(map(str, missing))}" if missing else ""))
check(f"every workflow page, state and role: the step buttons shown are exactly the steps the role may sign", problems == 0, problems)
summary()
