"""Status colours follow one table (1.8.0): Resources/StatusColours/status-colours.json gives each status a colour by
its MEANING (grey new, slate blue being assessed, yellow waiting for a decision, teal in progress, green done, orange
on hold, red rejected / overdue, light grey ended), the same in every module. Checks, in every view and controller,
that each status badge colour (`XStatus.Member => "bg-…"` or a bare colour name), each status filter button and each
dashboard status map uses the table's colour; that every status of every *Status enum has a meaning (or is listed
below as not a lifecycle status); that the table names no status twice; and that pages hand the table to the charts.
"""
import glob, json, os, re
from e2e_lib import *

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
TABLE = json.load(open(os.path.join(ROOT, "Resources", "StatusColours", "status-colours.json"), encoding="utf-8"))
T = TABLE["groups"]
OV = {k: v for k, v in TABLE.get("overrides", {}).items() if not k.startswith("_")}
norm = lambda s: re.sub(r"[^a-z]", "", s.lower())

# enums named *Status that are not a record's lifecycle (no badge colour by meaning)
NOT_LIFECYCLE = {"FileTextStatus"}
# text-keyed maps in dashboards that colour something other than a status (severity, event type)
NOT_STATUS_KEYS = {"Major", "Minor", "DeadlineOverdue", "DeadlineCritical", "DeadlineWarning", "TGASubmission",
                   "AuthoritySubmission", "StatusTransition", "FollowUpCreated"}

seen, dup = {}, []
for g, v in T.items():
    for n in v["statuses"]:
        if norm(n) in seen: dup.append((n, seen[norm(n)], g))
        seen[norm(n)] = g
check("table: no status is given two meanings", not dup, dup)
check("table: every exception names a real group", all(v in T for v in OV.values()), OV)
G = seen


def group(enum, member):
    return OV.get(f"{enum}.{member}") or G.get(norm(member))


# every lifecycle status has a meaning
missing = []
for f in glob.glob(os.path.join(ROOT, "Models", "**", "*.cs"), recursive=True):
    src = open(f, encoding="utf-8").read()
    for m in re.finditer(r"enum (\w*Status)\s*\{(.*?)\}", src, re.S):
        if m.group(1) in NOT_LIFECYCLE: continue
        body = re.sub(r"\[[^\]]*\]", "", re.sub(r"//[^\n]*", "", m.group(2)))
        for x in body.split(","):
            x = x.split("=")[0].strip()
            if x and not group(m.group(1), x): missing.append(f"{m.group(1)}.{x}")
check("every status of every record type has a colour meaning in the table", not missing, missing)

BARE = {"primary", "secondary", "success", "danger", "warning", "info", "light", "dark", "hold", "ended"}
COLOUR = re.compile(r"^(bg-(primary|secondary|success|danger|warning|info|light|dark|hold|ended)|text-dark|text-white|border)$")


def colour_of(rhs):
    """('badge', 'bg-warning text-dark') / ('name', 'warning') / None when the string is not a status colour."""
    toks = rhs.split()
    if any(t.startswith(("btn", "alert")) for t in toks): return None
    if len(toks) == 1 and toks[0] in BARE: return ("name", toks[0])
    if any(re.match(r"^bg-", t) for t in toks): return ("badge", " ".join(t for t in toks if COLOUR.match(t)))
    return None


wrong, filters_wrong, n_arms, n_filters = [], [], 0, 0
files = glob.glob(os.path.join(ROOT, "Views", "**", "*.cshtml"), recursive=True) + glob.glob(os.path.join(ROOT, "Controllers", "*.cs"))
for f in files:
    rel = os.path.relpath(f, ROOT)
    for i, line in enumerate(open(f, encoding="utf-8").read().split("\n"), 1):
        m = re.search(r'=>\s*"([^"]*)"', line)
        if m:
            lhs = line[:m.start()]
            pairs = re.findall(r"(\w*(?:Status|Stage))\.(\w+)", lhs)
            if not pairs and rel.endswith("Dashboard.cshtml"):
                pairs = [("", k) for k in re.findall(r'"([A-Z][A-Za-z ]+)"', lhs) if k not in NOT_STATUS_KEYS]
            c = colour_of(m.group(1))
            if pairs and c and not any(e in NOT_LIFECYCLE for e, _ in pairs):
                gs = {group(e, n) for e, n in pairs}
                n_arms += 1
                want = None if None in gs or len(gs) != 1 else T[gs.pop()]
                expect = want and (want["badge"] if c[0] == "badge" else want["name"])
                if c[0] == "badge" and want: expect = " ".join(want["badge"].split())
                if not want or c[1] != expect:
                    wrong.append(f"{rel}:{i}: {[n for _, n in pairs]} {m.group(1)!r} (table: {expect})")
        fm = re.search(r'class="btn (btn-outline-[a-z]+) btn-sm status-filter" data-status="(?:@L\[")?([^"\]]+)', line)
        if fm:
            n_filters += 1
            enum = {"Risks": "RiskStatus", "PVPeriodicReports": "PSURStatus", "PVSignalReview": "SignalStatus"}.get(rel.split(os.sep)[1], "")
            g = group(enum, fm.group(2))
            if not g or fm.group(1) != T[g]["outline"]:
                filters_wrong.append(f"{rel}:{i}: filter {fm.group(2)} {fm.group(1)} (table: {g and T[g]['outline']})")
check(f"every status badge colour in the views and controllers follows the table ({n_arms} found)",
      n_arms > 250 and not wrong, wrong[:15])
check(f"every status filter button follows the table ({n_filters} found)", n_filters > 60 and not filters_wrong, filters_wrong[:15])

# the charts get the same table
s = login()
html = get(s, "/").text
m = re.search(r"window\.MQ_STATUS_GROUPS = (\{.*?\});</script>", html)
data = json.loads(m.group(1)) if m else {}
check("pages hand the colour table to the charts", m is not None and set(data.get("groups", {})) == set(T), list(data)[:3])
check("the charts get the module exceptions too", data.get("overrides", {}).get("RiskStatus.review") == OV.get("RiskStatus.Review"),
      data.get("overrides"))

summary()
