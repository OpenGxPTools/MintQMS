#!/usr/bin/env python3
"""Opens every page reachable from the menus and lists (up to 160 per person) in a real browser, as a Quality Manager
and as the Administrator, and fails on error pages, script errors and sign-outs. Downloads (exports, reports as
files) and actions that change records are not followed."""
import re, uuid
from urllib.parse import urlparse
from blib import *

P = "bm" + uuid.uuid4().hex[:5]
QM = f"{P}.qm@e2e.local"
ensure_user(QM, ["QualityManager"], "Menu", "Walker")
ensure_user(PURE_ADMIN, ["Administrator"], "Pure", "Admin")
SKIP = re.compile(r"Logout|Export|Download|/View|Print|Certificate|Report|\.pdf|\.xlsx|Delete|Attachment|Watermark|Login|lang|Remove|Withdraw", re.I)
FROM = {}   # link → the page it was found on
b = Browser()
b.expected = [r"HTTP 40[13] "]        # a page the person may not open is refused: that is correct
for who in [QM, PURE_ADMIN]:
    pg = b.login(who)
    seen, todo, shape = set(), ["/"], set()
    while todo and len(seen) < 160:
        u = todo.pop(0)
        if u in seen:
            continue
        seen.add(u)
        try:
            resp = pg.goto(BASE + u, timeout=20000)
            pg.wait_for_load_state("networkidle", timeout=10000)
        except Exception as e:
            if "Download is starting" not in str(e) and "ERR_HTTP_RESPONSE_CODE_FAILURE" not in str(e):
                problem(f"[{who}] {u}: {str(e).splitlines()[0][:100]}")
            continue
        if resp is not None and resp.status >= 400:
            continue   # already reported by the response listener; FROM says which page linked here
        if "/Account/Login" in pg.url:
            problem(f"[{who}] signed out while opening {u}")
            pg = b.login(who)
            continue
        for h in pg.eval_on_selector_all("a[href]", "els => els.map(e => e.getAttribute('href'))"):
            if not h or not h.startswith("/") or h.startswith("//") or SKIP.search(h):
                continue
            p = urlparse(h)
            key = p.path + ("?" + p.query if p.query and len(p.query) < 60 else "")
            s = re.sub(r"\d+", "N", key)
            if re.search(r"/\d+", key) and s in shape:
                continue                    # one record of each kind is enough
            shape.add(s)
            if key not in seen:
                todo.append(key)
                FROM.setdefault(key, u)
    print(f"   {who}: {len(seen)} pages opened")
    for pr in [x for x in PROBLEMS if "HTTP 4" in x or "HTTP 5" in x]:
        path = pr.split(" on GET ")[-1] if " on GET " in pr else ""
        if path in FROM: print(f"     {path} was linked from {FROM[path]}")
    check(f"pages opened as {who.split('@')[0]}", len(seen) > 30, len(seen))
finish(b)
