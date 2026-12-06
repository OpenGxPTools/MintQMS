# MintQMS browser tests

The end-to-end tests in `../e2e` send requests straight to the server. The tests here click through the real
screens in a browser (Playwright, headless Chromium), so they also catch what only happens in a browser:

- a button that sends nothing (for example a hidden required field in another dialog blocking the form),
- script errors on a page,
- error pages reached by following the screens (for example a form that, re-shown after a wrong password,
  posts to the wrong record).

Run them before handing a version to anyone for a trial.

## Set up once

```bash
python3 -m venv ~/.venvs/mintqms-browser
~/.venvs/mintqms-browser/bin/pip install playwright requests beautifulsoup4
~/.venvs/mintqms-browser/bin/playwright install chromium   # or use your own Chromium: BROWSER_PATH=/usr/bin/chromium
```

## Run

Start MintQMS on a throwaway database exactly as for `../e2e` (see its README), then:

```bash
E2E_DB=/tmp/e2e.sqlite ~/.venvs/mintqms-browser/bin/python test_quick_check_1_4.py
E2E_DB=/tmp/e2e.sqlite ~/.venvs/mintqms-browser/bin/python test_menu_pages.py
```

Env: as in `../e2e` (`E2E_BASE`, `E2E_DB`, `E2E_PW`), plus `BROWSER_PATH` (a Chromium to use instead of
Playwright's own) and `BROWSER_SHOTS` (a folder for screenshots of buttons that sent nothing).
Each test creates its own people and records (names carry a random prefix), so they run on any test database.

| Script | Covers |
|---|---|
| `test_quick_check_1_4.py` | The 1.4.0 Quick Check through the screens: training requirements on a new document, approval pre-filled from them (wrong password first), a new starter's proposed trainings (Trainer prepares; Quality Manager confirms, wrong password first; decline), Training Matrix (views, filter, Excel), a requirement change approved on an Effective document, retraining confirmed by an Authorised Person, a role taken away, a new version handed over by manual issue, Administrator without Issue / Obsolete |
| `test_menu_pages.py` | Every page reachable from the menus and lists, as a Quality Manager and as the Administrator: no error pages, no script errors, no sign-outs |
