# Changelog

## MintQMS 1.8.1 (2026-12-19)

**Fixes the server installation.** From 1.3.1 to 1.8.0 the server build (`dotnet publish -c Release`) stopped with
*"No Six Labors license found"*. If you could not install one of those versions, use this one.

- **Who was affected:** anyone building 1.3.1 to 1.8.0 for a server. Not affected: the *Try it* instructions in the
  README (`dotnet run`), versions up to 1.3.0, and a MintQMS that is already running. No data was at risk.
- **Cause:** since its 3.2 versions, the library that drew the watermark on downloaded pictures
  (SixLabors.ImageSharp) refuses a Release build without a licence file. It is replaced by **SkiaSharp** (MIT
  licence, no key). Nothing to install or configure.
- The watermark on downloaded pictures looks the same: banner, diagonal mark and footer. The stored original is never
  changed.
- **Fixed:** on a phone photo stored sideways, the watermark ran up the side of the picture. The copy is now turned
  upright first.
- A picture file that is damaged or cut short is downloaded as it is stored, without a watermark.
- User guide: there are eleven roles, not twelve.
- No database change.
- Tests: `test_release_prep.py` also checks JPEG pictures, sideways photos and the strength of the marks. A new GitHub
  check (*Release build*) builds the server version from a clean copy on every change, starts it and tests it.

## MintQMS 1.8.0 (2026-12-19)

**Search boxes**

- Every list where you pick something that can grow long is now a search box: click it and type any part of a
  number, code, name or title (people: name or e-mail). Every word must appear, in any order and any case.
  Affected items and linked records on deviations, complaints, CAPAs, changes, audits, risks, maintenance and
  suppliers; related documents on products, materials, processes, assets, services and customers; customer,
  product, equipment, supplier, person and trainer choices; the person and document filters of the training reports;
  the record lists of batch-release cross-references and supplier reviews. Short fixed choices stay as they were.
- Quality records and controlled documents are searched on the server, 20 at a time: the lists stay quick however
  many records there are, and they now offer every record that may be linked (CAPA used to offer only the latest
  100 deviations, complaints and audits, Maintenance the latest 50 deviations and CAPAs).
- The 1.7.0 "Where is this document mentioned?" box now matches each word separately too.
- One shared search box replaces the copies each screen had; same look and behaviour everywhere. On *Training
  Records* the separate "Find a person" box is gone: type a name, e-mail or role in the **Person** box itself.

**Colours**

- Buttons, links, badges, tabs, highlighted rows, search-box highlights and the outline of the field being typed in
  now use the teal of the menu bar instead of bright blue.
- Workflow steps have one look in every module: a step that moves a record forward (submit, accept, approve, close,
  start, complete, certify, issue) is teal, with a teal dialog; sending a record back is red, with a red dialog.
  Rejecting stays red; putting on hold or suspending stays yellow; test results keep pass green / fail red.
- The bright cyan is replaced by a calm slate blue (statuses such as "Evaluation" or "Under Review", information
  notes and buttons).
- Every status has one colour by its meaning, the same in every module: on badges, status filter buttons, the Home
  work list and dashboard charts. Grey new, slate blue being assessed, yellow waiting for a decision, teal in
  progress, green done, orange on hold or suspended, red rejected, failed, expired or overdue, light grey ended
  (obsolete, withdrawn, cancelled). Each module used to choose its own (an accepted deviation was yellow, an accepted
  CAPA blue). The table is `Resources/StatusColours/status-colours.json`. No two statuses in a chart share a colour
  any more (Change Control and CAPA each had two; the document chart had two statuses with no colour).
- Release certificates, training certificates and attendance lists issued from now on have a teal header line.
  Certificates issued earlier are unchanged.
- The status bars next to each dashboard chart use the chart's colours.
- Every Excel export has the same teal header row (they used six different blues and greys) and the same grey stripes.
- Yellow text and yellow outlined buttons (status filters such as "Accepted") use a darker amber that is readable on
  white.

**Fixes**

- Edit screens dropped a link, on saving, to a record that could no longer be newly chosen (for example a CAPA
  linked to a deviation no longer open, a deviation linked to a product made obsolete, or a CAPA's link to a
  deviation older than the latest 100). Every current link is now shown and kept unless removed on purpose.
- A new revision of an approved product, material, process, asset or service dropped its links to document
  versions no longer in force (customers already kept them). They are now kept, as 1.6.0 intended.
- Supplier review and supplier quality-record lists built their entries from record titles as page code; a title
  can no longer inject anything into the page.

- No database change.
- Tests: new `test_search_boxes.py`, `test_status_colours.py` (every screen's status colours follow the table); `test_document_links.py` checks that revisions keep their links.

## MintQMS 1.7.0 (2026-12-14)

**Where is this document mentioned?**

- New report, open to everyone (*Documents → Where is a document mentioned?*, a button on every document page, and
  *Reports*): choose a document and see where its **number** is mentioned — in other controlled documents (drafts
  included, with their status; obsolete versions on request), in files attached to records of **every** module, and
  in master-data links. The document box searches as you type (number or title), so it stays quick with thousands of
  documents. Attachments are marked *In use: check whether an update is needed* or *Records an event:
  usually information only*. Whole numbers only (SOP-001 is not found in SOP-0010 or SOP-001-F01); each file once.
- Reads PDF (with text), .docx, .xlsx, .pptx, .odt, .ods, .odp and .csv. Images, scanned PDFs, old Office formats,
  ZIP archives and damaged or protected files are counted as *files that cannot be searched (whole system)*, with
  the reason and module. Limits on size, unpacked
  size and reading time protect the server; uploads are never slowed or refused because of this.
- A record the person may not open is shown with its number, type and status only, and who to ask: the person
  assigned to it, else its named person (author, lead auditor, risk owner, regulatory lead, responsible person,
  trainer, creator), else the Quality Managers. Print and Excel (every row and the files not searched). Information only, not a GMP control: the screens
  say what is not covered.
- Making a document obsolete now also lists, for information, the documents and attachments that mention it (with
  their titles, where the person may open them).
- Submitting a new version for review and the Approve page list the MintQMS documents the version mentions that are
  not in force (withdrawn, or not yet in force).
- **Database change:** one new table, created automatically at start-up. After the upgrade every existing file is
  read once in the background (see DEPLOYMENT.md, section 6). Back up first.
- Tests: new `test_document_mentions.py`. `test_file_integrity.py` now removes its placeholder records and
  `test_issued_documents.py` puts the organisation name, address and logo back, so later checks start clean.

## MintQMS 1.6.1 (2026-12-13)

A security update of the Microsoft libraries MintQMS is built on. No database change and no change to the screens.

**Security update**

- Microsoft ASP.NET Core and Entity Framework Core libraries updated from 10.0.13 to 10.0.16. This fixes a published
  weakness (CVE-2026-136581, moderate) that could let someone slow down or stop the application with crafted
  requests. The matching SQLite (2.1.14) and SQL Server (6.1.8) database drivers were updated with them.
- Also update the server's .NET 10 runtime to 10.0.16 or later (on Ubuntu/Debian: `sudo apt update && sudo apt
  install --only-upgrade aspnetcore-runtime-10.0`), so the parts of ASP.NET Core that come with the runtime are
  fixed too.

## MintQMS 1.6.0 (2026-12-13)

Withdrawn documents can be reinstated, documents linked from master data keep their approved version with a clear
status, and the Document Register is the same for everyone. No database change: the upgrade from 1.5.0 only needs
the new program files (a backup first is still good practice).

**Reinstating a withdrawn document**

- A document made obsolete by hand (withdrawn, not replaced by a newer version) can be brought back: on its latest
  approved version a Quality Manager or Authorised Person clicks **Reinstate as New Version**, gives a reason and
  signs. A new draft version is created under the same number (numbered after every earlier version) with that
  version's file, details and training requirements; it goes through the normal review, approval and training. The
  obsolete version stays obsolete; both audit trails record the reinstatement and the reason.
- Not offered on a superseded version, while any version of the number is in progress or in force, or twice at the
  same time; never from unapproved text.
- Withdrawing a document now also retires a rejected revision of it still waiting for rework (it could otherwise have
  brought the document back without a signed reinstatement); such a revision of an already withdrawn document can
  no longer be edited.

**Documents linked from products, materials, processes, assets, customers and services**

- A record keeps the document version it was approved with: MintQMS never moves the link by itself (the record's
  content would change without review). The record's page now shows where each linked version stands — **in force**,
  **superseded by vX.XX** (with a link to the version in force), **withdrawn** — and how to update it (revise the
  record).
- Fixed: editing a record dropped, without a word, any link to a document no longer in force; on Products and
  Services, changes to the related documents were not saved at all. Now a link already there is kept (its state
  shown in brackets) until removed on purpose; only documents in force can be newly linked; every link change is in
  the record's audit trail ("Related Documents Changed: Added …; Removed …").
- New report *Reports → Document Links Review*: the records (not obsolete) still linked to a superseded or withdrawn
  version, to review and revise; optionally every link; print and Excel.
- When a document is approved or made obsolete, the page lists the records that link to it (information only).
- Obsolete versions now say why: **Obsolete (withdrawn)** or **Obsolete (superseded)** — Document Register, its Excel
  export and the document page (the register's Obsolete filter still finds both).

**Document Register: the same versions for everyone**

- Everyone now sees every approved version in the Document Register — in force, superseded and withdrawn — and can
  open it and its file (obsolete copies keep the "OBSOLETE DOCUMENT - FOR REVIEW ONLY" watermark; the Document
  Library still shows only documents in force). Before, people other than Quality Managers, Authorised Persons and
  the Administrator saw no obsolete versions, and could open an old version only if they had written it.
- Fixed: for Quality Managers, Authorised Persons and the Administrator the register hid the version in force while
  a new version was under review; both are now listed.
- Drafts, versions under review and rejected versions stay visible only to their author and to Quality Managers,
  Authorised Persons and the Administrator. The register, the document page, its version history and the file
  links follow the same rule, so no link leads to "access denied".
- Seeing a version gives no new rights: every workflow button and action keeps its own role and status checks.
- The register now shows the **Version** column, so the versions of one document can be told apart.
- Fixed: the register remembers its status filter between visits but then highlighted **All**, so rows could be
  hidden without the screen saying so; the filter actually applied is now the one highlighted.
- Tests: new `test_document_reinstate.py`, `test_document_links.py` and `test_document_register_visibility.py`.

## MintQMS 1.5.0 (2026-12-12)

A training record per person: one printable, exportable training file for an inspector. No database change: the
upgrade from 1.4.0 only needs the new program files (a backup first is still good practice).

**Training record per person**

- New page *Training → Training Records*: one person's whole training file, printable and exportable to Excel —
  what their roles require now (the same status as the Training Matrix), every training they were in (one line per
  attempt: failed attempts and cancelled places kept with the reason; acknowledgement, competency verification,
  certificate and evidence), proposed trainings and retraining requests, and their role and account history.
- Opened from the Training menu, a person's name in the Training Matrix, *Settings → Users*, and — for everyone's own
  record — *My Training* and the Profile (**My training record**). Quality Managers, Authorised Persons, Trainers,
  Regulatory Managers, Auditors and the Administrator (reading) open anyone's record, deactivated people included.
- Made for long files: a summary at the top (documents required now and how many in each status, history lines,
  proposals waiting); *Only show outstanding*; a search box and status filter on the history; proposals waiting for a
  decision first, decided ones folded away; read and competency-verified dates in one column; a *Find a person* box
  for long people lists. These change only the screen — print (landscape, every line, nothing cut off) and Excel
  always hold everything. Checked with 150 required documents, 525 history lines and 250 people (page under 1 s).

**Other**

- The role texts said every role can write a document as its author; since 1.4.0 the Administrator cannot. Corrected
  on the Roles page, the Profile and the training-requirements editor.
- Tests: new `test_training_records.py`.

## MintQMS 1.4.0 (2026-12-06)

Training requirements per document and role, proposed trainings, and a Training Matrix usable as audit evidence. The
Administrator becomes a purely technical role, and every screen offers only what the signed-in person may do. This
version changes the database: back it up before upgrading (DEPLOYMENT.md); the upgrade keeps all existing data.

**Training requirements per document**

- Each document has a **Training Requirements** box: the roles that must be trained on it and, for each, the full
  training type (Read & Acknowledge or Competency Assessment). The author, a Trainer, Quality Manager or Authorised
  Person fills it in while the document is a draft; it is read-only during review.
- The approval form is filled in from it (one group per training type, roles ticked); the approver can still
  change the type for this version (e.g. Read & Acknowledge for a minor change), add people and set due dates.
  The approval signature puts the requirements in force; if the table was empty, the roles chosen in the groups
  become the requirements. A new version starts with a copy.
- On an approved or effective document, *Change training requirements*: a Trainer, Quality Manager or Authorised
  Person prepares the change with a reason; it takes effect only when a Quality Manager or Authorised Person
  approves it with an electronic signature. Earlier lines are kept, so it shows which requirements applied when.
  A change waiting for approval shows on Home and in *Training → Trainings to confirm*, and (with assignment
  e-mails on) Quality Managers and Authorised Persons get an e-mail with a link only.

**Proposed trainings and retraining**

- MintQMS proposes a training when an active person holds a role a document requires and has no training on its
  current version (e.g. a user is given a role, or a role is added to a document's requirements). *Training →
  Trainings to confirm*: a Trainer, Quality Manager or Authorised Person can prepare it (type, trainer, due date);
  a Quality Manager or Authorised Person confirms or declines it with an electronic signature. Nothing starts by
  itself. The list shows one line per document; opening a document lists its people, who can be prepared together
  (*Prepare selected*: trainer, due date, type, note) and confirmed together. A Competency Assessment is also proposed when a person's role requires one but they have only read the
  current version (for example after the requirement changed from Read & Acknowledge). Home shows how many are waiting; with assignment e-mails on, Quality Managers and Authorised Persons get
  an e-mail (count and link only).
- **Retraining** of one person on one document (e.g. after a deviation or CAPA), with a reason and an optional
  linked record, through the same confirmation.
- Taking a role away cancels the person's open trainings that came through that role (not those they were chosen
  for by name); deactivating an account ends all of the person's open trainings and proposals.

**Training Matrix**

- *Training → Training Matrix*: by role (which training each role needs on each document) and by person (Trained,
  Competency assessment needed, Waiting for confirmation, In progress, Waiting for trainer, Overdue, No training
  arranged), with filters, print/PDF and Excel export —
  from the live data, as audit evidence.

**Documents: the previous version stays Effective until the new one takes over**

- Approving a new version no longer makes the previous version Obsolete straight away: the previous version stays
  Effective (and in the Library) until the new one becomes Effective — after its training, or when it is issued
  manually. It then becomes Obsolete, with its obsolete date and retention period set (before, superseded versions
  had neither, so they never reached disposal), and its trainings still open are cancelled.
- Deleting the draft of a new version, or making an approved new version obsolete before it took over, now unlocks
  the previous version so it can be revised again (before, it stayed locked).

**The Administrator does no GMP work**

- The Administrator is now purely a technical role: it manages users, roles and settings and reads every module, but
  in no module does it create, edit, submit, send back, upload to, assign or decide on a record. It no longer
  authors documents, prepares or approves reference data, runs trainings (create, edit, cancel, upload evidence), is
  offered as a trainer or regulatory assignee, or takes any Batch Release, pharmacovigilance, regulatory,
  maintenance, audit or risk step. This goes further than 1.3.0, which removed only the decisions.
- It still deletes records, administratively re-opens closed records and disposes of data — only at the Quality
  Manager's written request.
- Enforced on the server for a person who holds only the Administrator role (like the Read Only role), as well as
  in each module's role rules; a person who also holds a GMP role works through that role.
- In particular: issuing a document manually or making it obsolete, closing an approved audit, deciding on
  adverse-event cases, recording a periodic report's acceptance, reactivating a supplier, completing a training and
  verifying competency are no longer open to the Administrator (the roles that took these steps before keep them).
- Screens now offer only what the person may do: the Training list no longer shows *Delete* to Quality Managers,
  Regulatory Managers and Trainers, nor the Maintenance list to Quality Managers (both are refused; Delete is the
  Administrator's); the Authorised Person now sees *New Training*, *Edit* and *Cancel Training*, which it was already
  allowed to use; reference data (Products, Materials, Processes, Assets, Services, Customers) shows *New* and *Edit*
  only to Quality Users and Quality Managers.
- Every screen offers only what the person may open or do: a link to a page the person is refused is no longer
  shown (a record number keeps its text without the link), and upload / remove-attachment boxes and similar action
  forms are shown only to those allowed. Home shows each module's cards only to people who can open that module (the
  Regulatory overview only to those with a regulatory module), its *Documents for Review* lists only the person's own
  drafts unless they see all documents, and *Scheduled Trainings* only the trainings the person is in unless they
  see all trainings. Before, for example, a Regulatory User was offered *New CAPA* and *New Change*, Quality roles
  *New adverse event* and *Edit* on licences, and Operations and Commercial users Home cards for audits and
  regulatory records they cannot open — each refused when clicked.
- Reference data: *Delete* (early states) had no role check at all — any signed-in person could delete a draft. It is
  now the Administrator's, at the Quality Manager's request. Fixed since 1.0.0.
- Database change: three tables (training requirements, requirement changes, proposed trainings) and one column on
  trainee rows (the role they came through).

**Document-signing certificate checked when MintQMS starts**

- MintQMS checks the certificate that signs approved PDF documents (`cert.pfx` and its password, `CertPassword`)
  when it starts. If the file is missing, the password is not set or wrong, or the certificate has expired, the
  Administrator sees a red bar on Home and *Settings → Document Signing Certificate* says why, in plain words, with
  the section of the setup guide to follow; 60 days before it expires the bar is yellow. The server log says the
  same at start-up. Before, nothing showed until the first document approval, which then failed with a technical
  message.
- Approving a PDF document while signing is not possible is refused before anything changes, with a plain message
  ("tell your Administrator"). Documents that are not PDFs are approved as before (nothing to sign).

**Finding people's trainings and your own roles**

- Training Register: a **Trainees** column names the people in each training (cancelled ones marked); the Search
  box finds every training of a person. Shown to those who see all trainings only.
- Profile (click your name): a **My roles** box lists your roles with a short description; only an Administrator
  can change them.

**Role descriptions rewritten**

- The description of each role (*Settings → Roles*, *My roles*) now says in plain words what the role does in
  MintQMS and what it cannot do, checked against the permissions. Several were out of date: the Administrator
  takes no GMP approval decisions; the Authorised Person approves documents and training like a Quality Manager
  and is described without naming one country's rules; the Regulatory User approves adverse-event cases; the
  Trainer verifies competency and prepares training requirements. No permission changed.
- In a document's Training Requirements, **ⓘ** next to each role shows its description, to help choose the roles
  that need training (with a link to all role descriptions for those who may open the Roles page).

**Editing a training made safe; people's roles shown where people are picked**

- *Edit Training*: the document can no longer be changed (cancel the training and create a new one instead);
  unticking a trainee now cancels their part with a required reason instead of deleting their row (before, a
  completed acknowledgement or competency could be lost, and nothing was recorded); a trainee who completed the
  training cannot be removed; every addition and removal is in the audit trail; cancelled trainings cannot be
  edited; deactivated accounts are no longer offered. The list shows names and roles, with a role filter.
- People's roles are shown in a training's trainee list, *Ask for retraining*, the approval form's *Assign Specific
  Users* and the task-assignment lists.

**Training Matrix: clearer and ready for large numbers**

- *By role* lists every role, as *By person* lists every person; a cell that does not apply shows **—** (with
  "Not required…" on hover) instead of being blank, also in the Excel export. A tick box hides roles and people
  with nothing required.
- New filters: **document type** and **single document**. Each document heading shows its number, version and title,
  with a list of the documents shown under the table; headings and names stay visible while scrolling.
- Faster: the check that proposes trainings, run when Quality Managers, Authorised Persons and Trainers open Home,
  now takes well under a second with 300 documents and 200 people (it took over 6 seconds).

**Fixes**

- Only one version of a document is ever Effective: when a version becomes Effective, every older Approved or
  Effective version is superseded (before, an Effective v1 could stay Effective when its Approved v2 was revised
  into v3).
- A new version made obsolete before it took over puts the previous version's training requirements back in force
  (they were left closed), and every training still open on it is cancelled.
- Proposed trainings on a version that is no longer in force are withdrawn and cannot be confirmed; a requirement
  change still waiting when a new version is started is withdrawn (it would have been lost).
- A training whose trainees were all removed stays open (it no longer counts as completed and no longer makes its
  document Effective with nobody trained); removed trainees no longer count towards completion or appear as overdue.
- The proposal check runs one at a time, so two people opening Home together cannot create duplicate proposals.
- Documents can only be approved through the Approve page (an older approval route, not used by any screen, is
  closed).

- Rejecting a document under review: the server took the status sent by the form, so a tampered request could move
  the document to Effective, Draft or Obsolete under a "Rejected" audit line; the route now only rejects. Rejecting a
  revision of an Effective document now unlocks that document (before, only an Approved one), so it can be revised
  again. Fixed since 1.0.0.
- Deleting or withdrawing a revision puts back in force only the training requirements that the revision's approval
  had closed — never requirements removed by an approved change.
- Removing a role or deactivating an account keeps a failed competency attempt as Failed (evidence); the new
  attempt after a failure, and people added to a training through a role, now belong to that role, so removing the
  role ends them. Deactivated accounts are no longer added as trainees when a document is approved or a training
  is created for a role.
- Proposed trainings: when an approved change removes every role from a document, its open role proposals are
  withdrawn; a declined retraining request no longer stops the proposal the person's role requires.
- After a document approval, a failure while proposing trainings no longer shows "Approval failed" for an approval
  that was saved; Home brings proposals up to date at most every 10 minutes (the events that change them do it at
  once).
- *Mark as Completed* is removed: a training completes by itself when its last trainee has acknowledged or been
  verified competent (each of those steps is already signed). The button could only fail (trainees outstanding) or
  complete a training with nobody on it. A training re-opened by the Administrator completes again when it is saved
  with *Edit* once every trainee has completed (the page says so).
- Nobody verifies their own competency, or confirms or declines a proposed training for themselves — always,
  whatever the four-eyes setting (another Trainer, Quality Manager or Authorised Person does it); the own row shows
  no Pass/Fail and the own proposal cannot be selected.
- A training that completes by itself when its last trainee completes (the usual way) now gets its retention date
  and a *Completed* line in its audit trail — before, only *Mark as Completed* recorded them, so such trainings never
  reached the end of their retention period. Fixed since 1.0.0.
- A cancelled training no longer shows an Edit button; a document's Trainings tab links only to trainings the
  person may open.
- Document approval: after a wrong password (or another refusal) the approval form posted to a document that does
  not exist, so the next try showed "404 Not Found". Fixed since 1.0.0.
- *Trainings to confirm*: pressing *Sign* in the Confirm or Decline dialog could do nothing, because the other
  dialog's empty fields stopped the browser from sending.
- *New Version* on an Effective document opened a form titled "Edit" with a "Save Changes" button and an optional
  reason; it now reads as a new version, like on an Approved document, and the reason for change is required (it is
  no longer pre-filled with the previous version's reason). Fixed since 1.0.0.
- Document audit trail: *New version drafted* always said "from Approved" (also when the version was Effective) and
  named the document's author even when the Administrator started it; it now records the real status and person.
- Document Register: the hidden *IsExternal* column, when shown with *Column visibility*, had a technical heading and
  empty cells; it is now **Source** with **In-house** or **External** for every document. The register's Excel export
  gains the same column, shows **—** instead of blank cells, and gives *Generated From* as the earlier version's
  number and version (it showed an internal id). Fixed since 1.0.0.
- Training Matrix: the status colours (green, yellow, red) and the lines between rows were not shown; they now
  show on screen and in print.
- Maintenance, Regulatory Intelligence and Licences & Certifications details: a card border and the "Renewal Due"
  warning text were shown without their colour. Fixed since 1.0.0.

**Tests**

- New browser tests (`tests/browser`): the 1.4.0 checks clicked through the real screens, and every menu page
  opened as a Quality Manager and as the Administrator. They catch what the end-to-end tests cannot: buttons that
  send nothing, script errors, and error pages reached through the screens.
- The whole end-to-end suite now passes with the site in Spanish or Portuguese set before every test file: checks
  that looked for English words accept the text in any installed language (new `has()` / `is_any()` helpers), and
  pages are decoded before comparing (accented letters are written as HTML entities).
- New end-to-end test `test_admin_no_gmp.py`: crawls every page as a person who is only Administrator (no GMP button
  or form anywhere; the server refuses its GMP work in every module) and as each other role (no link shown may lead
  to "access denied").

## MintQMS 1.3.1 (2026-11-29)

A small update to 1.3.0: a security update of one bundled library, and wording.

**Security update**

- Image library SixLabors.ImageSharp updated from 3.1.12 to 3.2.1. This fixes six published weaknesses in how
  the library reads and writes some image formats (TIFF, ICC colour profiles) and in a filter MintQMS does not use.
  MintQMS only reads PNG, JPEG and GIF images (to watermark downloads) and saves PNG or JPEG, so these weaknesses
  were not reachable, but the update removes them. Same licence as before.

**Other**

- README: MintQMS is described as for pharmaceutical, biotech and life-science companies (no longer "small").
- Tests: the planned-step due-date check counts from the site date, not the test computer's date.

## MintQMS 1.3.0 (2026-11-29)

**Task assignment in Batch Release, adverse events and periodic reports**

- The **Responsibilities** box, *Assign / plan*, the "Assign the next step to" list in the signature dialogs, the
  home work lists, an *Assigned to* column (with *Assigned to me*) in the three registers, the Task Assignments
  report and the assignment e-mails now also cover **Batch Release**, **adverse events** and **periodic reports
  (PSUR)**. Only Authorised Persons are offered for *Certify*. An adverse event's due date in the work lists is its
  reporting deadline when the step has none of its own; lists and e-mails never show the case description.
- Signal reviews keep their own *Assigned To* field; Regulatory Intelligence, Licences & Certifications, Training
  and reference data have no task assignment.
- When the step a record is at is assigned to someone else, its signature dialog says so, and a step button
  without a dialog asks to confirm first (in every module with task assignment). A reminder only: anyone allowed
  can still sign.
- Taking a role away from a user now ends their tasks for steps their remaining roles cannot do, with a note in
  each record's audit trail (before, only deactivating the user did this).
- Quality Managers and Regulatory Managers can assign and plan only in the modules their role can open.

**The Administrator no longer takes GMP decisions**

- The Administrator is a technical role. It can no longer sign the decision steps: accept, approve or close
  deviations, complaints, CAPA, changes and risks; approve audits; review maintenance work; approve documents;
  approve, qualify, suspend or cancel suppliers; approve adverse-event cases; confirm or refute signals; submit
  periodic reports (and, as before 1.3.0 for Batch Release and reference data, certify batches or approve
  reference data). The buttons are not shown and the actions are refused. These decisions are for the Quality
  Manager and Authorised Person (pharmacovigilance: Regulatory Manager, Regulatory User; signals and PSURs also
  the Quality Manager). An Administrator account that also holds one of those roles keeps them through that role.
- The Administrator can still submit, send back, re-open administratively, delete in early states, issue and
  obsolete documents, and run the system-restricted actions.
- **Before you upgrade:** if your Administrator account has been approving records, give the person concerned
  the Quality Manager (or the relevant) role.

**Batch Release: who may take each step**

- *Submit for Review*, *Submit to AP* and *Return for Rework* (Under Review → Draft): Quality Manager, Quality
  User and Authorised Person (the Authorised Person can now also return a record to Draft).
- The Administrator no longer takes any Batch Release workflow step (submit, hold, lift hold, return, confirm
  transfer to saleable stock, close, cancel). The administrative re-open stays.
- The record page now shows each button only to the roles that may use it. Before, the Authorised Person did
  not see some buttons it was allowed to use, and some roles saw buttons that were then refused.
- Settings → Security Policy shows which modules each four-eyes switch applies to.

**Screens match the role rules in every module**

- Every record page now shows each workflow button only to the roles that may use it (checked by a new
  automatic test for every module, status and role). Fixed: adverse-event, signal and periodic-report step
  buttons were shown to every role that could open the page (and then refused); Risk *Submit* buttons were shown
  to Read-Only users; the Administrator had no *Return for Revision* button in Audits or *Return* buttons in Risk,
  and the Auditor had no *Submit* buttons in CAPA, although both were allowed.
- Customers: the Authorised Person can now send a record back to Draft, as in the other reference-data modules
  (the page already showed the button, but it was refused).
- Adverse events: a case awaiting approval can no longer be sent straight back to Draft (there was no button,
  but the server accepted it). As at every module's approval step, it goes back one step, with *Reject* (to Under
  Medical Review); from there it can be sent back to Draft.
- Batch Release: a hold placed at *Pending AP Decision* can be lifted only to *Under Review* (before, also straight
  to Draft). A hold placed at *Under Review* can still be lifted to Draft for rework.

**Signal review: the decision is electronically signed**

- Confirm Signal and Refute Signal now open a dialog that asks for your e-mail and password (electronic
  signature), like the other pharmacovigilance decisions.

**Pharmacovigilance: four-eyes rule, with its own switch**

- **Adverse events:** whoever completed the evaluation cannot approve the case. Complete Evaluation records the
  evaluator (cleared again by Send Back or Reject, so whoever evaluates again counts); Approve records the approver.
- **Signal review:** whoever did the assessment cannot confirm or refute the signal. The assessor is the person
  who last changed the assessment notes, or else who put the signal under review; back to Open clears it.
- **Periodic reports (PSUR):** whoever prepared the report (sent it for review) cannot submit it to the authority.
- New setting **System Settings → Security Policy → Enforce Four-Eyes Rule in Pharmacovigilance**, on by default
  (also after an upgrade), independent of the general switch: a site whose pharmacovigilance function is one person
  can turn it off there while Quality keeps the rule. Changes are logged. The adverse-event reporting clock is not
  affected: the report to the authority is recorded before the case is approved.
- Database change: who-and-when fields on adverse events (evaluation, approval), signals (assessment) and periodic
  reports (preparation), and the new setting.

**Reference data: four-eyes on approval**

- Approving a Product, Material, Process, Asset, Service or Customer record is refused when signed by the person
  who submitted it for review or made the last change to it (the four-eyes rule, PIC/S Annex 11 §6: a second check
  on the accuracy of critical data — product specifications become the acceptance criteria of Batch Release).
  Covered by the existing *Enforce Four-Eyes Rule* setting.
- Approval is for the **Quality Manager** and the **Authorised Person**: the Administrator, a technical role, no
  longer approves reference data (the button is not shown and the action is refused).
- Submit for Review now records who submitted the record and when. Database change: two fields on each of the six
  reference-data tables.
- No task assignment for reference data (rules file: `"assignment": false`).
- User guide §9 corrected: reference-data approval *is* electronically signed, and only a record under review can
  be approved.

- Release Certification Statements: the **Change History** box is always shown. Before the first change it says
  that no statement has been changed yet (it used to be hidden until then, so it was hard to find).

## MintQMS 1.2.1 (2026-11-22)

A small update to 1.2.0: batch-release decisions are reserved to the Authorised Person, and one bundled library
is stored exactly as published. **No database change**; upgrade by replacing the program (take your usual backup
first, DEPLOYMENT.md §5). To go back to 1.2.0, put back the 1.2.0 program.
If batches at your site were certified by an Administrator account, give the person who certifies the
**Authorised Person** role before upgrading.

**Batch Release: disposition decisions by the Authorised Person only**

- **Certify**, **Reject**, **Override Rejection** and **Issue Certificate** are now reserved to the **Authorised
  Person** role. The Administrator — a technical role — can no longer take these GMP decisions (the buttons are
  not shown and the actions are refused). An Administrator who is also an Authorised Person keeps them through
  the Authorised Person role. The Administrator can still place a record on hold, send it back to review and
  re-open it administratively.
- User guide §6.3 updated.

**Fixes**

- Bundled Chart.js 2.9.4: the repository stored its files with converted line endings, so the library check
  (`tools/check_libraries.py`) reported them as changed in a fresh download. The files are now stored exactly as
  published (`wwwroot/lib/** -text` in `.gitattributes`); the program behaves the same.

## MintQMS 1.2.0 (2026-11-22)

MintQMS now enforces the **four-eyes rule** on signed workflow steps and lets you name **who does each step** of
a record — the step it is at now, and planned ahead for the steps after it — with work lists on the home page, an
*Assigned to* column in the registers, a Task Assignments report and optional e-mails. The sign-in pages have a
new look.

**Before you upgrade:** take a backup (DEPLOYMENT.md §5) — this version changes the database (three changes,
applied automatically at start-up: a four-eyes settings field, a TaskAssignments table, an EmailOutbox table with
two e-mail settings). Also keep a copy of the data-protection keys folder (`DataProtectionKeysPath`): the SMTP
password is now encrypted with those keys at the first start. **After the upgrade the four-eyes rule is on**: a
record already half-way through may need a different person for its next acceptance or approval (an
Administrator can turn the rule off in *System Settings → Security Policy*). Assignment e-mails stay **off**
until an Administrator turns them on. The home page's "My Items" cards and the managers' "Pending My Action"
tables are replaced by the *My Tasks / Available Tasks / Coming Up / Raised by me* tabs. To go back to 1.1.0, stop the
service, put back the 1.1.0 program and restore the backup taken before the upgrade (DEPLOYMENT.md §6); work
entered after the upgrade is then lost.

**Four-eyes rule on signed workflow steps**

- A review, acceptance, approval, closure or certification must now be signed by someone who did not do the work
  being reviewed — for example, whoever submitted a deviation's evaluation cannot accept it, and a document's
  author cannot approve it. The step is refused, nothing changes, and the message says why ("Four-eyes rule: you
  submitted the evaluation, so another person must sign this step."). The person who raised a record may approve
  or close it when its acceptance was signed by someone else.
- Applies to Deviations, Complaints, CAPA, Change Control, Audits, Risk, Maintenance, Documents and Suppliers
  (the rules are in `Resources/Workflow/workflow-rules.json`, built into the program). For suppliers this includes
  the decision on a recommended suspension or cancellation: whoever recommended it in the assessment cannot also
  decide it. Risk records still in the older *Review* state are covered too.
- **On by default, also on upgrade.** An Administrator can turn it off in *System Settings → Security Policy →
  Enforce Four-Eyes Rule* (logged in the settings audit trail), for a site too small to separate these duties.
  After upgrading, a record already half-way through may need a different person for its next acceptance or
  approval. Database change: one settings field.

**Task assignment: who does each step**

- Each record of Deviations, Complaints, CAPA, Change Control, Audits, Risk, Maintenance, Documents and Suppliers
  shows a **Responsibilities** box under its workflow actions: every step still ahead, in order, with its task in
  plain words (*Evaluate, Accept, Resolve, Approve…*), the step the record is at marked *Now*, and who is named for
  each. **Assign / plan** names them in one go: the step the record is at is assigned at once (optional due date,
  never in the past, and a note); later steps are **planned** (optional number of days to complete, counted from
  when the step starts). Assigning is information for accountability, not a lock: anyone allowed to sign the step
  still can, and the assignment then ends, recording who actually did it.
- **A planned step starts when the record reaches it:** it moves to the person's *My Tasks*, gets its due date and
  the person is e-mailed then — not before. Until then it is listed under their *Home → Coming Up*.
- Only people who can do a step are offered: a role that can sign it, an active account, and not excluded by the
  four-eyes rule (a document's author for "submit for review"; supplier qualification only when required). The
  rule is checked again when a planned step starts: a planned person it now keeps out (e.g. they did the
  evaluation) is not started, the step is left with no one named, the signer sees a warning and the audit trail
  records it. The dialog shows for each step who can do it and whom the rule keeps out, marks a clash as names are
  chosen, and a plan naming one person for two steps the rule keeps apart is refused (the message names the person
  and both steps).
- Each signature dialog has an optional **Assign the next step to** list with the planned person already chosen;
  choosing someone else replaces the plan. The person signing is never offered for a step that checks their own work.
- **Sent back:** the step the record was at goes back to planned for the same person, and the step it returns to
  is assigned to the person who did it last time (with an e-mail).
- Who may assign and plan: anyone who can do the step the record is at, and Administrators, Quality Managers and
  Regulatory Managers. Every change is written to the record's audit trail; the history of assignments is kept
  (never deleted). Deactivating a user ends their open and planned tasks, noted in each record's audit trail.
- Also covers the supplier *Pending Suspension* / *Pending Cancellation* decisions, and records left in older
  states (Risk *Assessment* / *Review*, Maintenance *Overdue*). Starting a new supplier review ends the assignment
  of the stage the supplier leaves.
- **Home page: *My Work* in four tabs**, at the top, above the *Quality Overview*. *My Tasks* (assigned to you, the most urgent first, overdue in red, plus
  trainings you attend), *Available Tasks* (steps your roles let you do that are not assigned to
  you, four-eyes respected, with who is named for each now, the earliest due date first; Regulatory Managers also see adverse events pending approval,
  confirmed signals and licence renewals here), *Coming Up* (steps planned for you) and *Raised by me*. They
  replace the "My Items" cards and the managers' "Pending My Action" tables. Every list shows a **Due** date: the
  step's own, or the record's target date. The *Active Items* cards show each record's target date (*Due*, overdue
  in red), the most urgent first, instead of an unlabelled date.
- **Registers:** an *Assigned to* column (with the due date) and an *Assigned to me* button in all nine registers;
  the column is included in the register's PDF/Excel buttons.
- **Reports → Task Assignments** (Administrator, Quality Manager, Authorised Person, Auditor): open and overdue tasks
  by person, tasks no one is named for by module and stage, and the full list with *Planned next* and an **Assign /
  plan** button on each row that opens the record's Responsibilities dialog; filters and Excel export. Also in the *Reports* menu. *Overdue Items* shows who is
  assigned to each record.
- **Assignment e-mails** (System Settings → *Send Assignment E-mails*, off by default; needs SMTP): the person named
  gets an e-mail in the site language — when a step is assigned to them, when a step planned for them starts, and
  when a record comes back to a step they did before — with the type of record, number, task, stage, due date, who
  assigned or planned it (whoever last changed the plan), the note and a link (new setting *Site Web Address*) — no record content. E-mails are written to an outbox in the
  same save as the assignment and sent in the background with retries (1, 5, 15, 60, 240 minutes, then failed); the
  settings page shows waiting / sent / failed and the last problem. **Send test e-mail to me** (Administrator,
  logged).
- **SMTP password stored encrypted** (ASP.NET Data Protection, keys in `DataProtectionKeysPath`); an existing plain
  password is encrypted at the first start. After restoring a database without its keys folder, re-enter it.
- Database change: a new TaskAssignments table (with planning fields); a new EmailOutbox table and two settings fields.

**Sign-in and page footer**

- The sign-in page and the other signed-out account pages (forgot / reset password, two-step sign-in, recovery
  code, locked out, e-mail confirmation) are a centred card with the MintQMS name, your organisation name and the
  language menu, and work on phones.
- The page footer is shorter: © MintQMS contributors · *About & disclaimer* · *Source code*. The licence, the "no
  warranty" statement and the "not validated" notice are on the *About & disclaimer* page. On phones the footer no
  longer runs off the side of the screen.

**Fixes**

- Maintenance: an Administrator could never re-open a reviewed maintenance record (the re-open required the
  Approved state, which the workflow never reaches). *Administratively Reopen* now appears on a Reviewed record
  and returns it to Completed for re-review, clearing the review and cancelling the next occurrence that was
  scheduled automatically at review — as *Send Back to Completed* does.
- Data Disposal: the page failed to open once a reviewed maintenance record passed its retention date (it looked
  for an approval date, which the maintenance workflow never sets), and likewise for any record with a retention
  date but no closing date. Maintenance records are now listed as *Reviewed* with their review date, and a missing
  date no longer breaks the page.
- Account pages (e-mail, password, two-factor): their form checks loaded scripts that the application does not
  serve, or from an outside website in production; they now use the application's own copies.

**Browser libraries: no code from other websites**

- Charts on the module dashboards, the searchable drop-down lists and the Licences & Certifications calendar
  loaded their libraries from an outside website (cdn.jsdelivr.net) on 21 pages, so they failed without internet
  access and ran code MintQMS did not control. Chart.js 4.4.0, Select2 4.1.0-rc.0 and FullCalendar 6.1.11 are now
  bundled (exact files from the npm registry, fingerprints checked; MIT licences included). MintQMS no longer
  contacts any outside website (apart from your mail server).
- Security updates of two bundled libraries with known vulnerabilities: jQuery Validation 1.17.0 → 1.22.1
  (cross-site scripting and slow-pattern issues) and the older Chart.js 2.3.0 → 2.9.4 (prototype pollution).
- `wwwroot/lib/libraries.json` lists every bundled library (version, licence, source, file fingerprints).
  `tools/check_libraries.py` checks the files are unchanged, that no page loads outside code, and — online —
  newer versions and known vulnerabilities; a GitHub workflow runs it every Monday.

**Documentation**

- User guide 1.2: the four-eyes rule (§2.9) and task assignment and planning, work lists and e-mails (§2.10); the reports list
  is corrected (only Management Review, Training Compliance and Task Assignments export to Excel).
- DEPLOYMENT.md: Site Web Address, test e-mail, and keeping the keys folder with the backups.
- New texts in Spanish and Portuguese (Brazil) are first translations, to be reviewed by native speakers.

**For contributors**

- Who may sign each step, and the four-eyes rules, are in `Resources/Workflow/workflow-rules.json` (embedded); the
  tests check it against the real role checks of every step.
- Tests: `test_workflow_baseline.py` records every signed step of the nine modules and who may sign it (the
  behaviour of 1.1.0, unchanged with the rule off, except the Maintenance re-open fix); `test_four_eyes.py` checks
  every rule (stages the baseline cannot reach are tried live with every role); `test_maintenance_reopen.py`,
  `test_assignment.py`, `test_assignment_planning.py`, `test_work_lists.py` (including each register's DataTables column list) and
  `test_email.py` with a small STARTTLS test mail server (`tests/e2e/smtp_test_server.py`; delivery checks need
  `E2E_SMTP_CERT_DIR`, see the test); `test_module_walks.py` walks Batch Release, Licences & Certifications,
  Regulatory Intelligence, pharmacovigilance, Data Disposal and the remaining quality-module actions through
  their pages; `test_libraries.py` guards the bundled libraries.

## MintQMS 1.1.0 (2026-11-15)

MintQMS now runs in **English, Spanish and Portuguese (Brazil)**, and can be used outside Australia.

**Before you upgrade:** take a backup (DEPLOYMENT.md §5) — this version changes the database (three changes,
applied automatically at start-up). After the upgrade the site stays in English until an Administrator
installs and selects another language. To go back to 1.0.1, stop the service, put back the 1.0.1 program and
restore the backup taken before the upgrade (DEPLOYMENT.md §6); work entered after the upgrade is then lost.

**Languages**

- Languages are installed on the server with the `Localization:Languages` setting (`en`, `es`, `pt-BR`; only
  English by default). An Administrator sets the **Site Language** for everyone in *Settings → System
  Settings*. **Let Users Choose Their Language** (off by default) adds a language menu for each user, for
  example an English-speaking auditor at a Spanish-speaking site. Both settings are logged in the settings
  audit trail. ReadOnly users may change their own language; every other change remains refused for them.
- Every module is translated: pages, guidance texts, signature dialogs, option lists, dashboard charts,
  messages, validation errors, sign-in and account pages. Each page declares its language (`<html lang>`).
  The About page stays in English: it holds the licence and disclaimer. A text without a translation is
  shown in English, so a screen never breaks.
- **The language changes what is shown, never what is stored.** Workflow states, options and stored values
  are kept in English and shown translated; free text is kept exactly as typed; the audit trail is written
  in English. Numbers keep the server's format, so a typed number is always read the same way. Dates on
  screens follow the site language ("lunes, 9 de noviembre de 2026"); tables still sort them by date.
- Translations were prepared for this release and reviewed by the maintainer. If your site uses Spanish or
  Portuguese, check the wording — especially signature and workflow steps — as part of your own validation.

**Generated records and issued documents**

- Exports (detail PDF and CSV, Excel registers, reports, the CIOMS-I form) and the text stamped on downloaded
  files are produced in the **site language** at the moment they are made, not in a user's own choice. With
  the site language English they are exactly as before.
- Release certificates, training certificates and attendance lists are now **stored exactly as issued** (site
  language at issue, organisation name and logo embedded, SHA-256 checksum) and always shown from that copy, so
  a later change of language, organisation name, logo, user name or software version never alters them. A copy
  that fails its checksum is not shown, and the event is audited. Certificates issued earlier are fixed once,
  in English, on the first start after upgrading. A training certificate is issued when that trainee
  completes; the attendance list is marked NOT FINAL until the training is completed; re-opening supersedes it.

**Usable outside Australia**

- **Site time zone:** System Settings offers every time zone in the world, grouped by continent (before:
  Australian cities, Auckland and UTC only). A new installation starts on UTC until the Administrator chooses;
  an existing installation keeps the zone it was using, including one that never saved its settings (Brisbane).
- **Adverse-event reporting deadlines** are System Settings (calendar days after Day 0: serious, default 15;
  fatal or life-threatening, default 7) instead of fixed in the program. An existing case keeps its deadline
  when the settings change; it is recalculated only when its Day 0 or seriousness changes, and that change is
  in the case's audit trail.
- **General wording instead of Australian terms**, in every language: *ARTG Number / Reference / Entry* →
  **Registration Number**; *Reportable to TGA, TGA Deadline, TGA Submission…* → **Authority** wording and
  **Reporting Deadline**; *TGA ADRS Reference* → **Authority Case Reference**; *AEMS Portal* → **Authority
  Online Portal**; PSUR *TGA Reference* → **Authority Reference**; *Releasing Company TGA Licence / Clearance
  No.* → **Releasing Company Manufacturing Licence No.**; *Legal ID (ABN/ACN/Other)* → **Company Registration
  / Tax ID**; *GMP Clearance Pathway* → **GMP Evidence Pathway**. Australian-only access pathways are marked
  **(AU)** (SAS A/B/C, Authorised Prescriber, CTN). The default release checklist and the Consumer Health
  certification statement no longer name the TGA. Database fields are unchanged (no data conversion); export
  column headings use the new wording; audit entries written before keep the old field names; certificates
  already issued keep their wording.

**Fixes**

- Training: a trainee could open a "certificate" for training they had not completed; the certificate's "Date of
  Issue" was the day it was viewed; release certificates showed the current organisation name and logo instead
  of those at issue. All fixed by the stored copies above.
- Suppliers register: the *Under Assessment* filter always showed an empty list. It now filters the Workflow
  column and finds both first assessments and re-reviews.
- Excel exports: the Export Info sheet said "Exported On (UTC)" but showed the site time; it now says "Exported
  On". Its note no longer calls MintQMS "a validated QMS" (validation is each user's responsibility).
- CSV exports start with the UTF-8 mark, so Excel shows accented text (e.g. "José") correctly.
- Times labelled "UTC" but shown in the site time zone now name the site's zone (Settings audit log, Data
  Disposal audit log, attachment expiry register).
- Option, type and status names that showed as code now read properly in every module (e.g. "InProgress" →
  "In Progress", "Co ATemplate" → "CoA Template", "sNDA_sBLA" → "sNDA / sBLA", "SAS_A" → "SAS Category A",
  maintenance types such as "Preventive Maintenance"), including dashboard charts, refused workflow steps and
  training reminders. Stored values are unchanged. In audit trails, new entries use the proper name while earlier
  entries keep theirs — history is never rewritten.
- Browser tabs on registers and on create, edit and delete pages read e.g. "Suppliers", "New Asset", "Edit
  Asset" instead of "Index", "Create", "Edit".
- The menu bar wraps onto a second row when it does not fit, instead of pushing *Logout* off-screen.
- Field labels: "DocType" now reads "Document Type", "HolderType" reads "Holder Type".
- Create user page: a leftover developer note no longer links to an ASP.NET setup article.

**For contributors**

- `tools/i18n.py` (build, check, report, review) and `tools/i18n_wrap.py`; see CONTRIBUTING.md.
- Tests: the whole e2e suite runs in any site language (`E2E_LANGS=1`); new suites `test_language`,
  `test_record_language`, `test_workflows_language`, `test_issued_documents`, `test_regional_neutral`.

## MintQMS 1.0.1 (2026-11-15)

Fixes since 1.0.0. No database changes: replace the program files and restart.

- Batch Release: the help buttons in the workflow dialogs open again.
- Audits: the edit page no longer shows a script error at the Scheduled stage.
- Change Control: the Return dialog names the stage the change actually returns to (Assessment).
- CAPA dashboard: the Status Distribution chart is the same size as on the other dashboards.
- User guide: new note in §1 not to use the browser's translate feature for records.

## MintQMS 1.0.0 — first public release (2026-10-26)

MintQMS was originally developed from the free AGPLv3 release of OpenQMS 1.3.0 (see the bottom of this file), which provided
Deviations, CAPA, Change Control, controlled documents, training, products, materials, processes, assets, and
users and roles. Compared with that release, MintQMS adds the following.

**New modules**

- Complaints, Audits, Risk, and Maintenance & calibration.
- Suppliers: approval, optional qualification, approval expiry, periodic re-review and history snapshots.
- Batch Release, with Authorised Person certification and configurable certification statements.
- Pharmacovigilance: adverse events with reporting clocks, literature monitoring, signal review and periodic
  reports (PSUR).
- Regulatory Intelligence (submissions and access pathways) and Licences & Certifications (with calendar and
  renewal alerts).
- Customers and Services master data.
- Reports: management review, training compliance, overdue items and the attachment expiry register.
- Data disposal: retention periods, holds and e-signed disposal.
- System settings: organisation details and logo, e-mail, time zone, warning periods, password rules and
  retention.

**Existing modules extended**

- Deviations, CAPA and Change Control reworked into full signed workflows, with resolution targets, linked
  records and dashboards. Change Control gains an in-system action plan.
- Controlled documents linked to mandatory training, with read-and-understood acknowledgement and
  competency verification.
- Products, Materials, Processes and Assets extended with versioning and linked documents.

**Controls for regulated use**

- Electronic signatures on workflow steps, bound to the signed-in user.
- Field-level audit trails on every module; database triggers make audit entries append-only.
- Locked records after approval; soft deletion everywhere. Deleting an attachment requires a reason, and the
  deleted file stays retrievable, clearly marked.
- SHA-256 fingerprint for every uploaded file, checked on every download.
- Status and identity watermarks on PDF, Word, Excel, OpenDocument and image downloads.
- 11 pre-defined roles with permission checks on every action; a read-only role.
- Password policy, password history, password expiry, account lockout, idle time-out, a single active
  session per user, and login history.
- Times stored in UTC and shown in the site's configured time zone.

**Platform**

- .NET 10 (LTS).
- Works behind a reverse proxy (nginx, Caddy) with HTTPS.
- Data-protection keys can be kept in a configured folder.
- Backup script for the database and uploaded files, with backup status shown in the application.
- Installation & Deployment Guide, User & Operations Guide, and automated end-to-end tests.

---

## OpenQMS release history (C-realize IT Services SRL)

**Release 1.3.0**
- Remove DataType.Date limitation in models
- Change "N/A" in not yet completed fields to "-"
- Simplify Delete views
- Enhance Details views

**Release 1.2.0**
- Migrate from .NET 6.0 to 8.0 and iText 7 to 8
- Switch from SQL Server database to SQLite
- Minor fixes, code quality and style

**Release 1.1.0**
- Enable document files to be saved in the database
- Addition of a Training Attendance Report and a Training Certificate Report
- Changing the license to GNU AFFERO GENERAL PUBLIC LICENSE version 3 to be compatible with other third
  party components
- Minor fixes/uniformizations

**Release 1.0.0**
- First release
