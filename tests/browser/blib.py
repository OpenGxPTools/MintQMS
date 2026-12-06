"""Real-browser helpers (Playwright). The end-to-end tests in ../e2e post straight to the server; these click the
real screens, so they also catch what only a browser does: a button that sends nothing (for example because a hidden
required field blocks the form), script errors, and error pages reached by following the screens.

Env: the same as ../e2e (E2E_BASE, E2E_DB, E2E_PW) plus BROWSER_PATH (a Chromium to use instead of Playwright's own)
and BROWSER_SHOTS (folder for screenshots of problems; default: none)."""
import os, re, sys, time
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "e2e"))
from e2e_lib import *                     # BASE, PW, q, q1, exec_sql, ensure_user, check, summary, PURE_ADMIN
from playwright.sync_api import sync_playwright, TimeoutError as PWTimeout

PROBLEMS = []


def problem(msg):
    print("  PROBLEM", msg)
    PROBLEMS.append(msg)


class Browser:
    def __init__(self):
        self._p = sync_playwright().start()
        path = os.environ.get("BROWSER_PATH")
        self._b = self._p.chromium.launch(executable_path=path, headless=True) if path else self._p.chromium.launch(headless=True)
        self.ctx = self.page = self.user = None
        self.expected = []                # (regex) problems a step expects, e.g. a 403 when checking a refusal

    def _new(self):
        if self.ctx:
            self.ctx.close()
        self.ctx = self._b.new_context(viewport={"width": 1400, "height": 1000}, accept_downloads=True)
        self.page = self.ctx.new_page()
        self.page.on("response", self._response)
        self.page.on("pageerror", lambda e: problem(f"[{self.user}] script error on {self.page.url.replace(BASE, '')}: {e}"))
        self.page.on("dialog", lambda d: d.accept())

    def _response(self, r):
        if r.status >= 400 and not r.url.endswith("favicon.ico"):
            msg = f"[{self.user}] HTTP {r.status} on {r.request.method} {r.url.replace(BASE, '')}"
            if not any(re.search(x, msg) for x in self.expected):
                problem(msg)

    def login(self, email):
        if self.page and self.user:
            self.logout()
        exec_sql("delete from ActiveSession where UserId=(select Id from AspNetUsers where Email=?)", (email,))
        self._new()
        self.user = email
        pg = self.page
        pg.goto(BASE + "/Identity/Account/Login")
        pg.fill("input[name='Input.Email']", email)
        pg.fill("input[name='Input.Password']", PW)
        pg.click("form#account button[type=submit]")
        pg.wait_for_load_state("networkidle")
        if "/Account/Login" in pg.url:
            problem(f"sign-in as {email} failed: {pg.locator('.validation-summary-errors').all_inner_texts()}")
        return pg

    def logout(self):
        b = self.page.locator("form[action*='Logout'] button").first
        if b.count():
            b.click()
            self.page.wait_for_load_state("networkidle")

    def go(self, path):
        self.page.goto(BASE + path)
        self.page.wait_for_load_state("networkidle")
        return self.page

    def submit(self, button):
        """Press a submit button of a POST form; a press that sends nothing is a problem (the 'nothing happens' kind)."""
        pg, sent = self.page, []
        listener = lambda r: r.method == "POST" and sent.append(r.url)
        pg.on("request", listener)
        before = pg.url.replace(BASE, "")
        label = (button.inner_text() or button.get_attribute("value") or "").strip()
        button.click()
        try:
            pg.wait_for_load_state("networkidle", timeout=8000)
        except PWTimeout:
            pass
        time.sleep(0.3)
        pg.remove_listener("request", listener)
        if not sent:
            problem(f"[{self.user}] pressing '{label}' on {before} sent nothing")
            shots = os.environ.get("BROWSER_SHOTS")
            if shots:
                os.makedirs(shots, exist_ok=True)
                pg.screenshot(path=os.path.join(shots, f"nothing-sent-{int(time.time())}.png"), full_page=True)
        return sent

    def sign(self, scope, password=None):
        """Fill the signature (e-mail, password) inside `scope` (a dialog or form) and press its submit button."""
        s = self.page.locator(scope).first
        s.locator("input[name='InputEmail']:visible").first.fill(self.user)
        s.locator("input[name='InputPassword']:visible").first.fill(password or PW)
        return self.submit(s.locator("[type=submit]:visible").first)

    def open_dialog(self, opener, dialog):
        self.page.click(opener)
        self.page.wait_for_selector(dialog + ".show")

    def alerts(self):
        return [re.sub(r"\s+", " ", t).strip() for t in self.page.locator(".alert-danger:visible, .alert-success:visible, .validation-summary-errors:visible").all_inner_texts()]

    def close(self):
        if self.page and self.user:
            self.logout()
        self._b.close()
        self._p.stop()


def finish(browser):
    browser.close()
    check("no browser problems (error pages, script errors, buttons that send nothing)", not PROBLEMS, PROBLEMS)
    sys.exit(summary())
