# Contributing to MintQMS

Thank you for your interest. MintQMS is a community project maintained on a best-effort basis.

## Feedback

- **Questions, ideas and experiences:** use GitHub **Discussions**.
- **Bugs:** open an **Issue** using the bug-report form. Include the steps to reproduce it, what you expected
  and what happened.
- **Feature requests:** open an **Issue** using the feature-request form. Describe the quality process it
  supports, and the guideline it relates to if there is one.
- **Security problems:** follow [SECURITY.md](SECURITY.md) and never post them publicly.

Never include real company data, personal data, patient data or adverse-event details in issues, discussions
or screenshots.

## Code contributions

1. Open an issue first to discuss larger changes.
2. Keep each pull request focused on one change, and match the style of the surrounding code.
3. Workflow, signature, audit-trail and access-control behaviour are the core of a QMS. Explain any change to
   them clearly in the pull request.
4. Check that the server version builds: `dotnet publish -c Release -o /tmp/mintqms-publish`. A Debug build can pass
   when this one fails. The *Release build* workflow repeats it on every change.
5. Run the end-to-end tests in [`tests/e2e`](tests/e2e) (see its README) and add tests for what you change.
6. Update the [User & Operations Guide](docs/MintQMS_User_and_Operations_Guide.md) or
   [DEPLOYMENT.md](DEPLOYMENT.md) when behaviour or installation changes.
7. **Never load code from another website.** Browser libraries live in `wwwroot/lib`, listed in
   `wwwroot/lib/libraries.json`. To add or update one: take the exact files from the npm registry (check the
   package's published integrity), keep its licence file, update the manifest entry, run
   `python3 tools/check_libraries.py --record`, then `python3 tools/check_libraries.py` (newer versions and known
   vulnerabilities) and the e2e tests. The *Library check* workflow repeats the online check every week.

## Colours

Colours carry meaning, the same in every module (see the
[User & Operations Guide, §2.11](docs/MintQMS_User_and_Operations_Guide.md#211-colours-on-screen)).

- **Status colours come from one table:** `Resources/StatusColours/status-colours.json` (grey new, slate blue
  being assessed, yellow waiting for a decision, teal in progress, green done, orange on hold, red rejected or
  overdue, light grey ended). Never pick a status colour for one screen. In a view use
  `StatusColours.Badge(x.Status)` (badge classes), `StatusColours.Name(x.Status)` (for `bg-@…`) or
  `StatusColours.Outline(…)` (status filter buttons); dashboard charts use `MQ.statusColours(keys)`. A new status
  goes into the table under its meaning; if a module gives a common word another meaning, add an `overrides`
  entry (`EnumType.Member`). `tests/e2e/test_status_colours.py` fails when a screen differs from the table or a
  status has no meaning.
- **Workflow buttons:** a step that moves a record forward is `btn-primary` (teal) with a `bg-primary` dialog
  header; sending back is `btn-outline-danger` opening a `bg-danger` dialog; reject is `btn-danger`; hold or
  suspend is yellow (`btn-warning`).
- **No new colour values in pages:** use the Bootstrap classes (re-coloured to the brand teal and slate blue in
  `wwwroot/css/site.css`) or the `--mint-*` variables there. Excel exports use
  `ExcelExportHelper.HeaderFill` for their header row.
- Colour is never the only signal: always show the status or action in words too.

## Interface text and translations

MintQMS can be shown in English, Spanish and Portuguese (Brazil). English text in the code is the
translation key, and anything without a translation is shown in English.

- **Text on a page:** write `@L["Save changes"]`, not plain `Save changes`. A sentence with a link or
  bold part inside is translated whole: `@H["Click <strong>{0}</strong> to continue.", L["Stay Signed In"].Value]`.
- **States, types and roles on a page:** `@L.Enum(item.Status)` and `@L.Role(name)`. Never use these
  when writing records — `EnumHelper.Display` stays English for audit entries, PDFs and stored text.
- **Messages from page models and controllers:** `this.T("Invalid login attempt.")`.
- **Dates on a page:** `x.ToString("dd MMM yyyy", DisplayDates.Culture)` or `DisplayDates.Long(x)` — in views
  only. Dates written into records, audit entries, exports and PDFs keep the server's format.
- **Never translate anything that is stored** (audit-trail actions, record fields, file names) or
  compared in code or scripts (e.g. `data-status` values must match what the filtered column shows).
- **Drop-down options** keep the English as their value: `<option value="Tablet">@L["Tablet"]</option>`
  (without `value=` the browser would post the translated text). For a list in code, mark it so the check
  finds its entries: `var forms = new[] { /* i18n */ "Tablet", "Capsule" };`, then
  `<option value="@f">@L[f]</option>`; show a stored value with `@L.Message(Model.DosageForm)`.
- **Workflow refusals** from a service: return `WorkflowResult.Fail("Cannot move from '{0}'.", status)` and
  show it with `TempData["Error"] = this.TError(result)`.
- Add the Spanish and Portuguese to `Resources/Localization/translations.json`, then run
  `tools/i18n.py build` and `tools/i18n.py check` (the check fails on missing translations,
  mismatched `{0}` placeholders, HTML in translations and out-of-date resource files).
  `tools/i18n.py review out.csv` exports a sheet for a native reader.
- `tools/i18n_wrap.py` can wrap plain text in views for you; it skips anything that looks like code.
  Always build and run the e2e tests afterwards.

By submitting a contribution you agree that it is licensed under the GNU AGPL version 3, the licence of this
project, and that you have the right to submit it.
