# MintQMS — User & Operations Guide

*A guide to every module of MintQMS, for the quality, regulatory and operations staff who log, review,
approve and oversee controlled records.*

**Version:** 1.2 · **Date:** November 2026 · **Source of truth:** the running application code (this guide
describes only what the system actually does).

> **No warranty.** MintQMS is free software provided "as is" and is **not validated** for any regulated use.
> Each organisation is responsible for validating and controlling its own installation — see
> [DISCLAIMER.md](../DISCLAIMER.md).

> **How states and rules were determined.** Workflow states, the roles allowed to perform each action, and
> the electronic-signature requirements in this guide are taken directly from the application's code and,
> where present, its formal state-machine definitions. Behaviour that is intentionally left out of the
> user-facing workflow (legacy compatibility states for old records) is not documented here.

---

## Table of contents

1. [Introduction](#1-introduction)
2. [Core concepts (read once)](#2-core-concepts-read-once)
   - [2.1 Roles & permissions](#21-roles--permissions)
   - [2.2 The electronic signature](#22-the-electronic-signature)
   - [2.3 Record lifecycles & how work moves](#23-record-lifecycles--how-work-moves)
   - [2.4 Immutability & the audit trail](#24-immutability--the-audit-trail)
   - [2.5 Attachments & watermarks](#25-attachments--watermarks)
   - [2.6 Returning, reopening & correcting records](#26-returning-reopening--correcting-records)
   - [2.7 Retention & disposal](#27-retention--disposal)
   - [2.8 Linking records & affected items](#28-linking-records--affected-items)
   - [2.9 The four-eyes rule](#29-the-four-eyes-rule)
   - [2.10 Who does each step (task assignment and planning)](#210-who-does-each-step-task-assignment-and-planning)
   - [2.11 Colours on screen](#211-colours-on-screen)
3. [Roles & access reference](#3-roles--access-reference)
4. [Quality Events](#4-quality-events)
   - [4.1 Deviations](#41-deviations)
   - [4.2 Complaints](#42-complaints)
   - [4.3 CAPA — Corrective & Preventive Actions](#43-capa--corrective--preventive-actions)
5. [Quality Assurance](#5-quality-assurance)
   - [5.1 Change Control](#51-change-control)
   - [5.2 Audits](#52-audits)
   - [5.3 Risk](#53-risk)
6. [Quality Operations](#6-quality-operations)
   - [6.1 Suppliers](#61-suppliers)
   - [6.2 Maintenance](#62-maintenance)
   - [6.3 Batch Release](#63-batch-release)
7. [Regulatory](#7-regulatory)
   - [7.1 Pharmacovigilance — Adverse Events](#71-pharmacovigilance--adverse-events)
   - [7.2 PV Literature Monitoring](#72-pv-literature-monitoring)
   - [7.3 PV Signal Review](#73-pv-signal-review)
   - [7.4 PV Periodic Reports (PSUR)](#74-pv-periodic-reports-psur)
   - [7.5 Regulatory Intelligence](#75-regulatory-intelligence)
   - [7.6 Licences & Certifications](#76-licences--certifications)
8. [Documents & Training](#8-documents--training)
   - [8.1 Document Management](#81-document-management)
   - [8.2 Training](#82-training)
9. [Reference / Master Data](#9-reference--master-data)
10. [Reporting & Oversight](#10-reporting--oversight)
    - [10.1 Reports](#101-reports)
    - [10.2 Dashboards](#102-dashboards)
11. [Administration](#11-administration)
    - [11.1 Users & Roles](#111-users--roles)
    - [11.2 System Settings & Release Certification Statements](#112-system-settings--release-certification-statements)
    - [11.3 Login History](#113-login-history)
    - [11.4 Data Disposal](#114-data-disposal)
    - [11.5 Setting up a new installation](#115-setting-up-a-new-installation)
12. [Appendices](#12-appendices)
    - [A. Design notes](#appendix-a--design-notes)
    - [B. State-transition reference](#appendix-b--state-transition-reference)
    - [C. Glossary](#appendix-c--glossary)

---

## 1. Introduction

**MintQMS** is a web-based Quality Management System. You use it in an ordinary web browser — there is nothing
to install. It holds your controlled records (deviations, complaints, changes, CAPAs, audits, risks, supplier
records, batch releases, regulatory submissions, documents, training, and more), moves each one through a
defined approval workflow, and keeps a permanent, tamper-resistant history of everything that happens.

**Who should read this guide.** Anyone who logs, reviews, approves or oversees quality records — quality staff,
regulatory affairs, operations, auditors and managers. Each module section is self-contained: find the module
you need in the table of contents and follow its walkthrough.

**Setting up a new installation?** Installation is covered in [DEPLOYMENT.md](../DEPLOYMENT.md); the first
steps inside the application (settings, users and roles) are in §11.5.

**Do not use your browser's translate feature for records.** Most browsers (Brave, Chrome, Edge, Firefox,
Safari and others) can machine-translate a page, usually from a button near the address bar. The translation is
shown only on your screen: what MintQMS stores and signs is never changed. But translated text can be wrong —
names, units, numbers and wording can change — so read, review, sign, copy or screenshot records only as MintQMS
shows them. To use MintQMS in Spanish or Portuguese, use its own language setting instead (§11.2): those screens
are translated in advance, and record content is always shown exactly as stored. The text as stored in MintQMS
is the controlled version.

**How to use a module section.** Every module is documented with the same six parts:
1. **Purpose & intent** — what the module is for.
2. **Who can do what** — which roles may perform each action (this is enforced by the system).
3. **Record lifecycle** — the states a record passes through, and the moves between them.
4. **Step-by-step walkthrough** — how to log a record, move it through each stage, and close it.
5. **Handling exceptions** — how to send work back, correct mistakes, cancel, or re-open a closed record.
6. **Notes** — anything else worth knowing about the module.

**A note on terminology.** A *transition* is a move from one state to the next (for example "submit for
approval"). An *electronic signature* is re-entering your own login email and password to sign an action — see
§2.2. *Read-only* is a view-only access level.

---

## 2. Core concepts (read once)

These behaviours apply across the whole system. Reading this section once means each module section can stay
short.

### 2.1 Roles & permissions

Every user is assigned one or more **roles**. Roles decide what you can see and do. The twelve roles are:

| Role | What it does in MintQMS |
|---|---|
| **Administrator** | Technical system role: manages users, their roles and system settings, and can read every module. Does no GMP work: does not create, edit, submit, send back, accept, approve, reject, close or certify records, author documents, or run trainings. Only at the Quality Manager's written request: deletes records, re-opens closed records and disposes of data. |
| **Quality Manager** | Senior quality approver. Raises, progresses and approves or closes quality records (deviations, complaints, CAPAs, changes, risks, audits, maintenance, suppliers, reference data); approves documents and issues or obsoletes them; approves training-requirement changes and confirms trainings; prepares batch releases for the Authorised Person; takes part in pharmacovigilance signal reviews and periodic reports. Cannot delete records. |
| **Quality User** | Quality staff. Raises and progresses quality records (deviations, complaints, CAPAs, changes, risks, maintenance work, suppliers, reference data), raises audits and prepares batch releases. Cannot approve, accept or close quality records. |
| **Regulatory Manager** | Senior regulatory role. Manages regulatory intelligence, licences and certifications (including issuing, suspending and withdrawing them) and pharmacovigilance (adverse events, literature, signals, periodic reports), including approving adverse-event cases; manages training records; raises risks. Views quality records and suppliers; no access to maintenance. |
| **Regulatory User** | Regulatory and pharmacovigilance staff. Works on regulatory intelligence and pharmacovigilance records (adverse events, literature, signals, periodic reports), including approving adverse-event cases; raises risks. Views licences and certifications but cannot issue, suspend or withdraw them. Views quality records and suppliers; no access to maintenance. |
| **Authorised Person (AP)** | The person legally responsible for certifying batches for release under the applicable GMP rules (called, for example, Authorised Person or Qualified Person, depending on the country). The only role that certifies or rejects batches and issues release certificates. Also a senior quality approver with the same approval rights as a Quality Manager for quality records (except approving audits), documents, suppliers, reference data and training. |
| **Auditor** | Plans and conducts audits up to Under Review, and raises and edits CAPAs and risks from findings. Views quality, regulatory and training records, reports and settings. Cannot approve or close audits or any other record. |
| **Trainer** | Manages training: creates and assigns trainings, verifies competency, prepares training requirements and proposed trainings, asks for retraining, and uses the Training Matrix. A Quality Manager or Authorised Person approves requirement changes and confirms trainings. Takes no approval steps on other records. |
| **Operations User** | Operations and shop-floor staff. Raises deviations, complaints, CAPAs and changes; performs and records maintenance work; enters draft batch-release records; manages supplier details. Cannot approve anything, or move deviations, complaints, CAPAs, changes or batch releases forward. No access to regulatory modules, risks, audits, reports or settings. |
| **Commercial User** | Commercial and customer-facing staff. Raises deviations, complaints, CAPAs and changes, and manages supplier details. Cannot approve or advance any workflow. No access to batch release, maintenance, regulatory modules, risks, audits, reports or settings. |
| **Read Only** | Views registers, dashboards and records in the modules it can open. Cannot create, change, submit, upload, approve or delete anything. |

Every role except the Administrator can write a document as its author, and everyone completes their own trainings.
The same descriptions are on *Settings → Roles*, in each user's **My roles** (Profile) and beside each role (ⓘ) in a
document's Training Requirements. **The Administrator does no GMP work** (since 1.4.0): in no module does it create,
edit, submit, send back, upload to, assign, accept, approve, reject, close or certify a record; it does not author
documents, prepare or approve reference data, run trainings or take any Batch Release, pharmacovigilance or regulatory
step, and it is not offered as a trainer or a regulatory assignee. It manages users, roles and settings, reads every
module and its reports, and — **only at the Quality Manager's written request** (Administrative Action Request) —
deletes records, administratively re-opens closed records and disposes of data. A person who also holds a GMP role
(for example a Quality Manager who is also Administrator) does GMP work through that role.

**Read-Only is enforced everywhere.** A user in the Read-Only role is blocked from every create, edit, approve
or delete action across the entire system, automatically — regardless of any other permission. Read-Only means
exactly that.

**Permissions are real, not just hidden buttons.** If your role is not allowed to perform an action, the system
refuses it even if you reach the action directly — access control is enforced by the application, not merely by
hiding menu items.

### 2.2 The electronic signature

Important actions — submitting, approving, closing, returning, certifying, disposing — require an **electronic
signature**. To sign, you re-enter **your own** login email and password at the point of action. The system:

- confirms the email is **yours** (you cannot sign as someone else),
- verifies the password, and
- records **who signed, what they did, and exactly when** in the record's permanent history.

If the email isn't yours or the password is wrong, the action is refused. An electronic signature here carries
the same intent as a handwritten signature: it binds the signer, the meaning of the action, and the time.

> Most workflow transitions require a signature. Some lower-risk steps do not: for example, moving a regulatory
> application or licence between its preparation stages, Signal Review moves, and sending a periodic report for
> review. These are still recorded in the audit trail. Each module section states which of its steps are signed.

### 2.3 Record lifecycles & how work moves

Each record type has a **lifecycle** — a fixed set of **states** (e.g. *Draft*, *Under Review*, *Approved*,
*Closed*) and the **moves** allowed between them. You cannot skip states or move backwards except through a
defined "return" action. The system rejects any move that isn't allowed from the current state, so a record can
only ever be in a valid, well-defined condition.

Some modules require certain fields to be completed before a move is permitted (for example, a deviation's
investigation must be filled in before it can leave evaluation). The guide notes these preconditions per module.

### 2.4 Immutability & the audit trail

- **Every record keeps a permanent audit trail** — who did what, when, and (for edits) which fields changed
  from what to what. This includes changes to a record's **linked records and affected items** (see §2.8): the
  audit entry records which links were added or removed, not just changes to text fields. The audit trail
  **cannot be altered or deleted** by anyone; it is locked at the database level. This is your inspection-ready
  history.
- **Approved/finalised records are protected.** Once certain records reach an approved or locked state, their
  content cannot be silently changed. They can only move on through a defined, signed action.
- **Nothing is truly deleted.** "Deleting" a record hides it from active views but retains it (a *soft delete*),
  so the history is never broken.
- **Times are shown in your site's time zone.** The system stores every time-stamp in UTC and displays it in the
  **site time zone** set in *Settings → System Settings* (any time zone in the world; a new installation starts
  on UTC until the Administrator sets it). Audit-trail time columns and
  watermarks show the zone label, e.g. *(AEST)* or *(UTC-06:00)*. "Today" for due and overdue flags is the site's today.

### 2.5 Attachments & watermarks

- Most records let you **attach supporting files** (certificates, photos, signed forms). Attachments are kept
  with the record. Accepted types: **PDF, Word, Excel, PowerPoint, OpenDocument, CSV, ZIP, JPG and PNG**, up to
  **25 MB** per file (**10 MB** for training attachments).
- **Removing an attachment asks for a reason.** The file is not destroyed: it moves to a collapsible
  **Deleted attachments (N)** list on the record, where it can still be opened. A deleted attachment opens with a
  diagonal **DELETED ATTACHMENT - RETAINED FOR TRACEABILITY** mark, and both the removal and each later view are
  logged in the record's audit trail.
- Uploaded files can only be reached through the record (signed-in, audited and watermarked) — never by a direct
  web address.
- **Files are fingerprinted.** Each upload's SHA-256 fingerprint is recorded, and every download or view re-checks
  it. If a stored file has been altered, it is not opened: you see an integrity warning, the failure is written to
  the record's audit trail, and the administrator should be contacted.
- When you **download a controlled file**, the system automatically **watermarks** it with its status and your
  details — for example *"Approved copy — valid at time of download"* or *"Unapproved — for review only."* This
  makes uncontrolled printouts easy to spot.

### 2.6 Returning, reopening & correcting records

There are three ways to handle a mistake or a change of circumstance:

- **Return (rework)** — while a record is still in progress, a reviewer can **send it back** to an earlier stage
  for correction. A reason is required and the return is signed and logged. Use this for "not ready yet."
- **Edit (correction)** — records can be edited **only in their early, in-progress states**; once submitted for
  approval or approved, editing is blocked. Each module states which states are editable.
- **Administrative re-open** — an **Administrator** can re-open a completed/approved record when something must
  be revisited, at the Quality Manager's written request. This requires the Administrator's electronic signature and a documented reason, and it is
  logged. The original approval is **never erased** — it stays in the audit trail.

### 2.7 Retention & disposal

When a record is finalised, the system stamps it with a **retain-until date** based on a configurable retention
period for that record type. After that date the record becomes eligible for **disposal** in the Data Disposal
module (found under **Settings**; see §11.4). Disposal is a controlled, Administrator-only, electronically-signed
action; a retention **hold** can extend retention where needed.

---

### 2.8 Linking records & affected items

Records do not stand alone — the system lets you connect them so that cause, effect and impact stay traceable.
There are two kinds of link, and both are visible from each of the linked records (a link never changes a
record's workflow state):

- **Affected items.** Every quality event — **deviation, complaint, CAPA, change, risk and audit** — can be
  tagged on its Create/Edit screen with the master-data items it concerns: **products, processes, equipment
  (assets), materials and suppliers**. This records *what* an event touched, so the impact of any event can be
  seen from the event and from the affected item.
- **Record-to-record links.** Records also reference one another to keep the cause-and-action chain intact: a
  **CAPA** links back to the source it was raised from; a **change** or a **maintenance** job links to the
  deviation(s) and CAPA(s) it implements; a **supplier** links to the quality records raised against it; a
  **complaint** links to its customer and to a related adverse event. Each module section notes the links it
  supports.

> Links are for traceability only — they are not approvals, and creating one does not require a signature.

**Choosing items: search boxes.** Wherever you pick from a list that can grow long — affected items, linked records,
related documents, a customer, product, equipment item, supplier or person, and the person/document filters of the
training reports — the list is a **search box**: click it and type any part of a number, code, name or title (for
people, a name or e-mail). Every word you type must appear, in any order and any case: *tablet cleaning* finds
"Tablet line cleaning SOP". Lists of quality records and controlled documents are searched on the server and show 20
matches at a time (more as you scroll), so they stay quick however many records there are; they offer every record
that may be linked, not only the most recent. Boxes where you choose several items show the chosen ones as labels
underneath; click × on a label to remove it.

**Existing links are kept.** An Edit screen always shows every current link, also one to a record or document that
can no longer be newly chosen (for example a closed deviation, an obsolete product or a superseded document version),
and saving keeps it unless you remove it. A new revision of an approved master-data record keeps the links of the
revision it was made from in the same way.

### 2.9 The four-eyes rule

A review, acceptance, approval, closure or certification must be signed by **someone who did not do the work
being reviewed**. If you did that work, the system refuses your signature, nothing changes, and the message says
why — for example *"Four-eyes rule: you submitted the evaluation, so another person must sign this step."*
Another person with the right role then signs it. The check is made on the signed step itself, so it applies
whoever is assigned to the step (§2.10).

| Module | Step | Cannot be signed by |
|---|---|---|
| Deviations | Accept | whoever submitted the evaluation |
| Deviations | Approve | whoever submitted the evaluation or the resolution |
| Complaints | Accept | whoever submitted the evaluation |
| Complaints | Close | whoever submitted the resolution |
| CAPA, Change Control | Accept | whoever submitted the assessment |
| CAPA, Change Control | Approve | whoever submitted the assessment or the implementation |
| Audits | Approve | whoever started the audit or submitted the report for review |
| Risk | Accept assessment | whoever submitted the assessment |
| Risk | Close | whoever submitted the mitigation for review |
| Maintenance | Review work | whoever started the work |
| Documents | Approve | the document's author |
| Suppliers | Approve; Qualify | whoever submitted the assessment |
| Suppliers | Suspend (from *Pending Suspension*); Cancel (from *Pending Cancellation*) | whoever recommended the suspension or cancellation in the assessment |
| Reference data (Products, Materials, Processes, Assets, Services, Customers) | Approve | whoever submitted it for review or made the last change |
| Adverse events ¹ | Approve | whoever completed the evaluation |
| Signal review ¹ | Confirm; Refute | whoever did the assessment (last changed the assessment notes, or put the signal under review) |
| Periodic reports (PSUR) ¹ | Submit Report | whoever prepared the report (sent it for review) |

¹ Pharmacovigilance has its **own switch**, *Enforce Four-Eyes Rule in Pharmacovigilance* (§11.2), so a site whose
pharmacovigilance function is one person can turn it off there while Quality keeps the rule. It is on by default,
also after an upgrade.

- **The person who raised the record** (deviations, complaints, CAPA, changes, risks) may approve or close it,
  **provided its acceptance was signed by someone else**. If they also signed the acceptance, the approval is
  refused.
- **After a send-back, the person who redoes the work counts.** A return clears the sign-off of the stage it
  undoes, so the rule compares with whoever did the current version of the work; earlier attempts stay in the
  audit trail.
- **Not covered:** send-backs, administrative re-opens, suspensions and cancellations decided directly by a
  manager, and the modules not listed above (Batch Release has its own Authorised-Person rules, §6.3; Regulatory
  Intelligence and Licences & Certifications record the authority's decisions).
- **On by default.** An Administrator can turn the rule off in *Settings → System Settings → Security Policy →
  Enforce Four-Eyes Rule* (§11.2), for a site too small to separate these duties. The change is logged, and the
  settings page then warns that one person can do and approve the same work. Your procedures should say whether
  the rule is on.

### 2.10 Who does each step (task assignment and planning)

Records of Deviations, Complaints, CAPA, Change Control, Audits, Risk, Maintenance, Documents, Suppliers, Batch
Release, adverse events and periodic reports (PSUR) show a
**Responsibilities** box under *Workflow Actions*. It lists every step still ahead of the record, in order, each
with its task in plain words (for a deviation at Evaluation: *Evaluate › Accept › Resolve › Approve*). The step the
record is at is marked **Now**; the others are **Later**. Each line shows the person named and the due date.

- **Assign / plan.** Click **Assign / plan** to name who does each step, in one go. The step the record is at now
  is assigned at once (with an optional due date, never in the past). A later step is **planned**: its person sees
  it under *Home → Coming Up*, and it starts — moves to their *My Tasks*, gets its due date and e-mails them — when
  the record reaches that step. For a later step the due date is a number of days to complete it (1–365), counted
  from when it starts. Choose *No one* to remove a person. **Who may assign and plan:** anyone who can do the step
  the record is at, and Quality Managers and Regulatory Managers in the modules their role can
  open (not the Administrator) (for example, a Regulatory Manager cannot assign in Audits or Maintenance).
- **While signing.** Each signature dialog has an optional **Assign the next step to** list. The person planned for
  that step is already chosen; change it to name someone else (the plan for the other person then ends), or leave
  it as it is.
- **Only people who can do the step are offered:** someone with a role that can sign it, an active account (a
  user briefly locked out after wrong passwords still counts; a deactivated user does not), not Read-Only, and
  not excluded by the four-eyes rule (§2.9). For a document's *Submit for Review*, its author is offered. The
  person signing is never offered for a step that checks their own work. Supplier qualification is offered only
  when the supplier requires qualification.
- **The four-eyes rule is checked again when a planned step starts.** If the planned person can no longer do it —
  for example they did the evaluation the step reviews — they are not started: the step is left with no one named,
  the person signing sees a warning and the audit trail records it. Planning the same person for two steps the rule
  keeps apart is not possible: the dialog shows, for each step, who can do it and whom the four-eyes rule keeps out,
  marks a clash as soon as you choose the names, and saving is refused with a message naming the person and the two
  steps. People who already did an earlier step that a later one checks are not offered for it (the dialog says so: *Not listed: …, who already did …*).
- **Sent back.** When a record is sent back, the step it was at goes back to being planned for the same person (it
  starts again when the record returns), and the step it goes back to is assigned to the person who did it last
  time, who is e-mailed.
- **It is not a lock.** Naming someone records who is responsible; anyone allowed to sign the step can still do
  it. When the record moves on — by that person or by someone else — the assignment ends and records who actually
  did the step. Planned steps the record will no longer reach end automatically. When the step is assigned to
  someone else, its signature dialog says so (*This step is assigned to … You can still sign it, but check with
  them first.*), and a step button without a dialog asks you to confirm first. It is a reminder only: you can
  still go ahead.
- **Everything is traced.** Every change is written to the record's own audit trail (*Task Assigned / Reassigned /
  Unassigned*, *Step Planned*, *Planned Step Changed / Removed*, *Task Started*, *Planned Step Not Started*, *Task
  Back to Planned*, with the person, due date and note). Assignments are never deleted, only ended. Deactivating a
  user ends their open and planned assignments, with a note in each record (§11.1). Taking a role away from a user
  ends their open and planned assignments for steps their remaining roles cannot do (the others stay), also with a
  note in each record.
- **Keep the note short and free of confidential details** (no patient, customer or product specifics): it is
  included in the assignment e-mail.
- **E-mail.** When *Send Assignment E-mails* is on (§11.2), the person receives an e-mail in the site language when
  a step is assigned to them, when a step planned for them starts, and when a record comes back to a step they did
  before. It holds the type of record, its number, the task, the stage, the due date, who assigned or planned it (whoever last changed the plan), the note and
  a link — never the record's content (no title, description, product, patient or customer details). No e-mail is
  sent when you assign yourself. E-mails are queued with the assignment and sent in the background, so a mail
  server problem never stops the work.
- **Where you see your work.** The **Home** page starts with **My Work**, in four tabs (the site-wide **Quality
  Overview** follows below them):
  - **My Tasks** — steps assigned to you, the most urgent first (due date, or the record's own target date when the
    step has none; overdue in red), plus the trainings you are scheduled to attend;
  - **Available Tasks** — steps your roles let you do (the four-eyes rule respected) that are not assigned to you,
    with an **Assigned to** column showing who is named for each now (or *No one named*), the earliest due date
    first; Regulatory Managers also see adverse events pending approval,
    confirmed signals and licences with renewal due here;
  - **Coming Up** — steps planned for you that the record has not reached yet;
  - **Raised by me** — records you raised that are still waiting for a step, with who is responsible and the due date.

  The *Active Items* cards lower on the Home page show each record's target date in a **Due** column (overdue in
  red), the most urgent first.

  Each register has an **Assigned to** column and an **Assigned to me** button that shows only your rows (the
  register remembers it, like its other filters). *Reports → Task Assignments* (also in the Reports menu) gives managers the overall
  picture (§10.1).
- Assignment is not available in Regulatory Intelligence, Licences & Certifications (which record the
  authority's decisions), signal reviews (which have their own *Assigned To* field), Training or reference data.
  Training is assigned per trainee in the Training module (§8.2). In Batch Release only Authorised Persons are
  offered for *Certify*; an adverse event's due date in the work lists is its reporting deadline unless the step has
  its own.

### 2.11 Colours on screen

Colours in MintQMS mean the same thing in every module, so a screen can be read at a glance. The colour only
helps: every status and every button is also written in words, which is what counts on a printout or for anyone
who does not see the colours.

**Statuses** — on record pages, in lists, in the status filters above each list, in the Home work lists and in the
dashboard charts:

| Colour | Meaning | Examples |
|---|---|---|
| Grey | New, draft or not started | Draft, Identification, Proposal, Scheduled, Received |
| Slate blue | Being assessed or reviewed | Evaluation, Assessment, Under Review, Submitted |
| Yellow | Waiting for a decision or for someone | Pending Acceptance, Pending Approval, Renewal Due |
| Teal | Work in progress | Accepted, Implementation, Resolution, In Progress, Mitigation |
| Green | Done, approved or in force | Approved, Effective, Closed, Completed, Certified, Released |
| Orange | On hold or suspended | On Hold, Suspended, Clock Stop |
| Red | Rejected, failed, expired or overdue | Rejected, Failed, Expired, Overdue, a confirmed safety signal |
| Light grey | Ended without effect | Obsolete, Withdrawn, Cancelled, Voided, Not Applicable |

A word can mean something different in one module, and then it takes the colour of what it means there: a
periodic safety report that the authority has **Accepted** is finished (green), while an accepted deviation or CAPA
is work in progress (teal). In a dashboard chart two statuses with the same meaning get two shades of the colour,
so every slice can be told apart.

**Workflow buttons** — a step that moves a record forward (submit, accept, approve, close, start, complete,
certify, issue) is **teal**, and so is the signature dialog it opens. Sending a record back for rework is **red**
(an outlined button that opens a red dialog), and so is rejecting. Putting something on hold or suspending it is
**yellow**. Ordinary buttons such as *Save* and *Create* are teal; *Back*, *Cancel* and similar are grey.

**Exports.** Excel exports have a teal header row. Certificates and attendance lists issued from 1.8.0 have a teal
line under their header (copies issued earlier keep their original look).

---

## 3. Roles & access reference

This section summarises **who can approve what**. "Create/prepare" means the relevant operational roles (never the
Administrator, which does no GMP work); final approval is more tightly restricted. Read-Only can view but never change.

| Module | Typically prepared by | Final approval / key decision by |
|---|---|---|
| Deviations | Quality (QU/QM), AP, Ops, Commercial | **Quality Manager / AP** |
| Complaints | Quality, AP, Ops, Commercial | **Quality Manager / AP** (accept & close) |
| CAPA | Quality, AP, Auditor, Ops, Commercial | **Quality Manager / AP** (accept & approve) |
| Change Control | Quality, AP, Ops, Commercial | **Quality Manager / AP** (accept & approve) |
| Audits | Quality, Auditor | **Quality Manager** (approve, close) |
| Risk | Quality, Regulatory, AP, Auditor, Trainer | **Quality Manager / AP** (accept & close) |
| Suppliers | Quality, AP, Ops, Commercial | **Quality Manager / AP** (approve, qualify, suspend, cancel) |
| Maintenance | Quality, AP, **Operations** | **Quality Manager / AP** (review) |
| Batch Release | Quality, AP, Operations | **Authorised Person** (certify) |
| Disposal | — | **Administrator** (dispose) |
| Pharmacovigilance / RI / Licences | Regulatory (RU/RM) | **Regulatory Manager / Regulatory User** (case approval; signal decisions and PSUR submission also Quality Manager) |
| Documents | any user except the Administrator (author) | **Quality Manager / Authorised Person** (approve); QM / AP (issue) |
| Training | QM/RegM/Trainer/AP (assign); trainees (acknowledge) | Trainer/QM (verify competency) |
| Reference data (Products, etc.) | Quality User / QM | **Quality Manager / Authorised Person** (approve, four-eyes) |
| Users / Roles / Settings | view: Admin/QM/RegM/Auditor | **Administrator only** (manage) |

Operations User and Commercial User cannot open the Regulatory modules (Pharmacovigilance, Regulatory
Intelligence, Licences & Certifications) or Audits.

*(Full per-action role detail is given in each module section below.)*

---

## 4. Quality Events

### 4.1 Deviations

**Purpose & intent.** A deviation records a departure from an approved process, procedure or specification. The
module takes it from first identification, through evaluation and investigation, to documented resolution and
formal approval — with a complete signed history. Where a corrective or preventive action is warranted, a
deviation can raise a linked **CAPA**.

**Who can do what** (Read-Only can view only; every transition below is electronically signed):

| Action | Who can do it |
|---|---|
| Create / record a deviation | Quality Manager, Quality User, Authorised Person, Operations User, Commercial User |
| Edit (early states only) | Quality Manager, Quality User, Authorised Person |
| Submit for evaluation; submit evaluation; submit for approval | Quality Manager, Quality User, Authorised Person |
| **Accept; Approve** | **Quality Manager, Authorised Person** (Quality User and Administrator cannot) |
| Return (send back) | Quality Manager, Authorised Person |
| Delete (early states only) | **Administrator** |
| Administratively re-open | **Administrator** |

**Record lifecycle.** `Identification → Evaluation → Pending Acceptance → Accepted → Resolution → Approved`.
*Approved* is the final state.

| Step | Move | Who | Requirements |
|---|---|---|---|
| Submit for evaluation | Identification → Evaluation | QM/QU/AP | Event type and identification description completed |
| Submit evaluation | Evaluation → Pending Acceptance | QM/QU/AP | Evaluation, investigation, root-cause category and corrective action completed |
| Accept | Pending Acceptance → Accepted | **QM/AP** | — |
| Submit for approval | Accepted → Resolution | QM/QU/AP | Resolution documented |
| Approve | Resolution → Approved | **QM/AP** | Resolution documented |

**Step-by-step walkthrough.**
1. **Log it.** Open *Quality Events → Deviation Register → Create*. Enter the title, event type and a clear
   identification description. Save — the deviation starts in **Identification**.
2. **Submit for evaluation.** Once the event type and description are complete, choose **Submit for Evaluation**
   and sign. The deviation moves to **Evaluation**.
3. **Evaluate and investigate.** Complete the evaluation, investigation, root-cause category and the
   corrective/preventive action. Choose **Submit Evaluation** and sign → **Pending Acceptance**. (The system
   records who evaluated, investigated and proposed the action. If a formal CAPA is warranted, use **+ Create
   Linked CAPA** to raise one and link it to this deviation.)
4. **Accept.** A Manager/AP (not the Quality User) reviews and **Accepts** the evaluation package and signs →
   **Accepted**.
5. **Resolve.** Document the resolution, then **Submit for Approval** and sign → **Resolution**.
6. **Approve.** A Manager/AP gives final **Approval** and signs → **Approved**. The retain-until date is set
   automatically.

**Timeliness.** When you log a deviation, MintQMS sets a **target resolution date** automatically — the date
identified plus a standard resolution period (a *System Setting*, default 30 days). The deviation record and the
**Deviation Dashboard** flag it as the target **approaches** and once it is **overdue**, so open deviations are
resolved in good time. A critical deviation should still be escalated immediately, ahead of its target.

**Handling exceptions.**
- **Send back for rework:** a Manager/AP can **Return** the deviation from Evaluation, Pending Acceptance,
  Accepted or Resolution. A reason is required and signed. Returns roll the record back (e.g. Pending
  Acceptance → Evaluation) and clear the relevant sign-offs so the work can be redone.
- **Correcting details:** edit is available only in Identification, Evaluation and Accepted; it is blocked once
  the record is Pending Acceptance, in Resolution, or Approved.
- **Re-opening after approval:** an Administrator can **administratively re-open** an Approved deviation back to
  Resolution (signature + reason; logged). The prior approval remains in the audit trail.
- **Removing a record:** only an Administrator can delete, and only while the deviation is in Identification or
  Evaluation. Deletion is a soft delete (retained, hidden).

**Notes.** A Quality User may prepare and submit but cannot Accept or Approve — a built-in separation of duties.
Under the **four-eyes rule** (§2.9), whoever submitted the evaluation cannot accept it, and whoever submitted the
evaluation or the resolution cannot approve it.
A deviation can spawn a single linked **CAPA** (via **+ Create Linked CAPA**); once linked, an inspector can
trace the corrective action back to the deviation that triggered it.

---

### 4.2 Complaints

**Purpose & intent.** The complaints module handles customer complaints from receipt through evaluation,
acceptance, resolution and closure. Complaints can be linked to the relevant **Customer** record and to related
**Adverse Events**, and can raise a **CAPA**.

**Who can do what** (Read-Only views only; every transition below is electronically signed):

| Action | Who can do it |
|---|---|
| Create / log a complaint | Quality Manager, Quality User, Authorised Person, Operations User, Commercial User |
| Edit (early states only) | Quality Manager, Quality User, Authorised Person |
| Send for evaluation; submit for acceptance; submit for resolution | Quality Manager, Quality User, Authorised Person |
| **Accept; Close** | **Quality Manager, Authorised Person** (Quality User and Administrator cannot) |
| Return (send back) | Quality Manager, Authorised Person |
| Delete (early states) | **Administrator** |
| Administratively re-open | **Administrator** |

**Record lifecycle.** `Received → Evaluation → Pending Acceptance → Accepted → Resolution → Closed`.

| Step | Move | Who |
|---|---|---|
| Send for evaluation | Received → Evaluation | QM/QU/AP |
| Submit for acceptance | Evaluation → Pending Acceptance | QM/QU/AP |
| Accept | Pending Acceptance → Accepted | **QM/AP** |
| Submit for resolution | Accepted → Resolution | QM/QU/AP |
| **Close** | Resolution → Closed | **QM/AP** |

**Step-by-step walkthrough.**
1. **Log it.** *Quality Events → Complaint Register → Create.* Capture the complaint details and, if known, link
   the **Customer**. Save — the complaint starts in **Received**.
2. **Evaluate.** Choose **Send for Evaluation** and sign → **Evaluation**. Record your evaluation/investigation.
3. **Submit for acceptance** and sign → **Pending Acceptance**.
4. **Accept.** A Manager/AP (not the Quality User) reviews and **Accepts** the investigation and signs →
   **Accepted**.
5. **Resolve.** Document the resolution and **Submit for Resolution** and sign → **Resolution**.
6. **Close.** A Manager/AP gives the final **Close** and signs → **Closed**. (Link a CAPA at any point if a
   corrective action is warranted.)

**Timeliness.** MintQMS sets a **target resolution date** automatically when you log a complaint, based on its
**severity** — a shorter period for **Critical** complaints (a *System Setting*, default 7 days) and the standard
period for others (default 30 days). If you change the severity while the complaint is still editable, the target
is recalculated from the date received. The record and the **Complaint Dashboard** flag it as the target
**approaches** and once it is **overdue**.

**Handling exceptions.**
- **Send back for rework:** a Manager/AP can **Return** the complaint to an earlier stage (reason required,
  signed).
- **Correcting details:** edit only in the early states; blocked once submitted/closed.
- **Re-opening:** an Administrator can administratively re-open a Closed complaint back to Resolution
  (signature + reason; logged; prior history retained).
- **Removing a record:** Administrator only, early states, soft delete.

**Four-eyes rule (§2.9).** Whoever submitted the evaluation cannot accept the complaint, and whoever submitted the resolution cannot close it. Name or plan the next people with **Assign / plan** or in the signature dialog (§2.10).

**Notes.** As with deviations, the Quality User can prepare and submit a complaint but cannot **Accept** or
**Close** — those decisions are reserved for the Quality Manager / AP. Complaints can spawn a CAPA and can be linked to Adverse Events for
pharmacovigilance traceability.

---

### 4.3 CAPA — Corrective & Preventive Actions

**Purpose & intent.** CAPA manages corrective and preventive actions through determination, assessment,
implementation and approval. A CAPA can be raised on its own or **from a source record** — a deviation,
complaint, audit, adverse event, safety signal, licence or regulatory item — keeping the full cause-and-action
chain traceable.

**Who can do what** (Read-Only views only; every transition below is electronically signed):

| Action | Who can do it |
|---|---|
| Create / raise a CAPA | Quality Manager, Quality User, Authorised Person, Auditor, Operations User, Commercial User |
| Edit (status-permitting) | Quality Manager, Quality User, Authorised Person, Auditor |
| Submit for acceptance; submit for approval | Quality Manager, Quality User, Authorised Person, Auditor |
| **Accept; Approve** | **Quality Manager, Authorised Person** |
| Return | Quality Manager, Authorised Person |
| Delete | **Administrator** |
| Administratively re-open | **Administrator** |

**Record lifecycle.** `Determination → Pending Assessment → Implementation → Pending Approval → Approved`.

| Step | Move | Who |
|---|---|---|
| Submit for acceptance | Determination → Pending Assessment | QM/QU/AP/Auditor |
| Accept | Pending Assessment → Implementation | **QM/AP** |
| Submit for approval | Implementation → Pending Approval | QM/QU/AP/Auditor |
| Approve | Pending Approval → Approved | **QM/AP** |

**Step-by-step walkthrough.**
1. **Raise it.** Either create a CAPA directly (*Quality Assurance → CAPA Register → Create*) or raise one from a
   source record (e.g. the "Create CAPA" action on a deviation or complaint), which links them. It starts in
   **Determination**.
2. **Determine and submit.** Document the determination, then **Submit for Acceptance** and sign → **Pending
   Assessment**.
3. **Accept.** A Manager/AP **Accepts**, which starts implementation, and signs → **Implementation**.
4. **Implement and submit.** Carry out and record the action, then **Submit for Approval** and sign → **Pending
   Approval**.
5. **Approve.** A Manager/AP gives final **Approval** and signs → **Approved**.

**Timeliness.** A CAPA carries a **target completion date**. You can set it when you raise the CAPA; if you leave
it blank, MintQMS defaults it to the date determined plus the standard CAPA resolution period (a *System Setting*,
default 30 days). The record and the **CAPA Dashboard** flag it as the target **approaches** and once it is
**overdue**, so actions are driven to completion on time.

**Handling exceptions.**
- **Send back for rework:** a Manager/AP can **Return** the CAPA to *Determination* or *Implementation* (signed).
- **Re-opening:** an Administrator can administratively re-open an Approved CAPA back to Implementation (signature
  + reason; logged).
- **Removing a record:** Administrator only; soft delete.

**Four-eyes rule (§2.9).** Whoever submitted the assessment cannot accept the CAPA; whoever submitted the assessment or the implementation cannot approve it. Name or plan the next people with **Assign / plan** or in the signature dialog (§2.10).

**Notes.** Quality Users and Auditors may raise and submit CAPAs but cannot Accept, Approve or Return — those are
Manager/AP decisions. Because CAPAs link to their source records, an inspector can trace any action back to
the event that triggered it.

---

## 5. Quality Assurance

### 5.1 Change Control

**Purpose & intent.** Change Control manages proposed changes through proposal, assessment, acceptance,
implementation and approval — ensuring changes are evaluated and authorised before they take effect. At
assessment each change is classified (**risk classification**, **change type**, and **permanent / temporary /
emergency**), and where the change needs several tracked tasks a built-in **Action Plan** records them and gates
closure until they are done. Supporting files can be attached and every edit is tracked.

**Who can do what** (Read-Only views only; every transition below is electronically signed):

| Action | Who can do it |
|---|---|
| Create / propose a change | Quality Manager, Quality User, Authorised Person, Operations User, Commercial User |
| Edit (early states only) | Quality Manager, Quality User, Authorised Person |
| Submit for assessment; submit for acceptance; submit for approval | Quality Manager, Quality User, Authorised Person |
| **Accept; Approve** | **Quality Manager, Authorised Person** (Quality User and Administrator cannot) |
| Return | Quality Manager, Authorised Person |
| Delete (early states) | **Administrator** |
| Administratively re-open | **Administrator** |

**Record lifecycle.** `Proposal → Assessment → Pending Assessment → Implementation → Pending Approval → Approved`.

| Step | Move | Who |
|---|---|---|
| Submit for assessment | Proposal → Assessment | QM/QU/AP |
| Submit for acceptance | Assessment → Pending Assessment | QM/QU/AP |
| Accept | Pending Assessment → Implementation | **QM/AP** |
| Submit for approval | Implementation → Pending Approval | QM/QU/AP |
| Approve | Pending Approval → Approved | **QM/AP** |

**Step-by-step walkthrough.**
1. **Propose.** *Quality Assurance → Change Register → Create.* Describe the proposed change and its rationale.
   It starts in **Proposal**.
2. **Assess.** **Submit for assessment** and sign → **Assessment**. Set the **Risk Classification**, **Change
   Type** and **Nature** (permanent / temporary / emergency), document the assessment, and — if the change needs
   a structured plan — tick **Detailed Action Plan Required** to open the **Action Plan** tab (see below).
3. **Submit for acceptance** and sign → **Pending Assessment**.
4. **Accept.** A Manager/AP **Accepts**, starting implementation, and signs → **Implementation**.
5. **Implement.** Carry out the change and complete the Action Plan items (if used); then **submit for approval**
   and sign → **Pending Approval**. The system blocks this step until every applicable action is completed.
6. **Approve.** A Manager/AP gives final **Approval** and signs → **Approved**.

**Detailed Action Plan.** When *Detailed Action Plan Required* is ticked, an **Action Plan** tab appears (between
Overview and Attachments) holding a table of pre-implementation tasks — each with an **owner** (a system user or
a typed external name), **target date**, **status**, **evidence / reference** and **completed date**. Use **Load
suggested actions** to pre-fill the typical tasks for the selected Change Type, then edit, add or remove rows. A
row counts as done only when its status is **Complete** *and* it has a completed date (the two must agree); tasks
that don't apply are marked **Not applicable**. The plan is editable through Assessment and Implementation, every
change to it is recorded in the audit trail, and the change **cannot be submitted for approval until all
applicable actions are complete**. A simple change can instead record its plan in the Assessment field, without
the tab.

**Handling exceptions.**
- **Send back for rework:** a Manager/AP can **Return** the change — from Pending Assessment back to Proposal,
  from Pending Approval back to Implementation, or a deep return from Implementation back to Proposal (which
  clears the intermediate sign-offs). A reason is required and signed.
- **Correcting details:** edit is available only in the early states; blocked once submitted/approved.
- **Re-opening:** an Administrator can administratively re-open an Approved change back to Implementation
  (signature + reason; logged).
- **Removing a record:** Administrator only; soft delete.

**Four-eyes rule (§2.9).** Whoever submitted the assessment cannot accept the change; whoever submitted the assessment or the implementation cannot approve it. Name or plan the next people with **Assign / plan** or in the signature dialog (§2.10).

**Notes.** As elsewhere, a Quality User may prepare and submit but cannot Accept, Approve or Return — those are
Manager/AP decisions. On the Create/Edit screen a change can be tagged with its **affected items**
(products, processes, assets, materials, suppliers) and linked to the **CAPA(s)** it implements — see §2.8.

---

### 5.2 Audits

**Purpose & intent.** The Audits module plans and records audits — internal (self-inspection), supplier,
customer, regulatory inspections and certification audits — from scheduling through fieldwork and reporting to
review, approval and closure. It records the findings by classification, the overall rating, the follow-up, and
the CAPA raised from the audit.

**Who can do what.**
- **View:** Administrator, Quality Manager, Quality User, Authorised Person, Auditor, Read-Only.
- **Create and edit an audit, add attachments, raise a CAPA:** Quality Manager, Quality User, Authorised Person,
  Auditor.
- **Start, Submit Report Draft, Submit for Review:** Quality Manager, Auditor.
- **Approve, Close:** Quality Manager. **Return for Revision, Return to Review:** Quality Manager. The Auditor cannot
  approve their own audit.
- **Administrative re-open, Delete:** Administrator.
- **Electronically signed:** every workflow step.

**Record lifecycle.** `Scheduled → In Progress → Report Draft → Under Review → Approved → Closed`.

| Step | Move | Who |
|---|---|---|
| Start | Scheduled → In Progress | QM/Auditor |
| Submit Report Draft | In Progress → Report Draft | QM/Auditor |
| Submit for Review | Report Draft → Under Review | QM/Auditor |
| Approve | Under Review → Approved | **QM** |
| Return for Revision | Under Review → Report Draft (reason required) | **QM** |
| Close | Approved → Closed | **QM** |
| Return to Review | Approved → Under Review (reason required) | **QM** |
| Re-open | Closed → Approved (justification required) | Administrator |

**Step-by-step walkthrough.**
1. **Plan.** *Quality Assurance → Audit Register → Create.*
   - Enter the title and description.
   - Choose the **type** (internal, supplier, customer, regulatory, certification) and the **scope** (quality
     system, manufacturing, laboratory, warehouse, IT/data integrity, training, equipment, documentation or
     full GMP).
   - Enter the planned start and end dates, location, lead auditor, audit team, auditee and auditee contact.
   - Link the audited products, processes, assets, materials or suppliers. For a supplier audit, also link the
     audit on the supplier's **Quality Records** page (§6.1), so it shows in the supplier's history.
   - Record the audit plan, and attach the agenda.

   The audit starts in **Scheduled**.
2. **Start** (signed) when fieldwork begins → **In Progress**. Record the actual dates and attach evidence as you
   go.
3. **Write the report.** Record:
   - the findings summary and the number of **critical**, **major** and **minor** findings and **observations**
   - the **overall rating** (satisfactory, acceptable, needs improvement, unsatisfactory, critical)
   - recommendations
   - whether a **CAPA is required**, and the corrective action
   - the follow-up date

   Then **Submit Report Draft** (signed) → Report Draft. Attach the full report.
4. **Submit for Review** (signed) → Under Review. Add the auditee's management response when received.
5. **Approve** (Quality Manager, signed). If the report needs changes, **Return for Revision** instead, with a reason.
6. **Raise the CAPA.** From the audit, **Create CAPA** opens a new CAPA already linked to this audit. This works
   once the audit is underway and before it is closed. One CAPA is linked per audit; it can cover several
   findings.
7. **Follow up and close.** When follow-up is complete, tick *follow-up completed* and **Close** (signed). The
   retention date is set on closure.

**Handling exceptions.**
- **Editing:** an audit can be edited until it goes Under Review. After that it is read-only unless returned.
- **Attachments** cannot be added to a closed audit.
- **Re-open:** an Administrator can re-open a closed audit to Approved, signed and with a justification.
- **Delete:** Administrator only; the record is hidden, not erased.

**Dashboard and register.**
- **Audit Dashboard** shows:
  - open, closed and pending-review counts
  - audits whose planned start date has passed but have not started
  - upcoming scheduled audits
  - follow-ups due within 14 days
  - totals of critical, major and minor findings
  - the number of audits needing a CAPA
  - type and status summaries, and recent activity
- **Register:** exports to Excel; each audit exports as PDF or CSV.
- **No e-mail or on-screen alerts are sent.**

**Four-eyes rule (§2.9).** Whoever started the audit or submitted the report for review cannot approve it. Name or plan the next people with **Assign / plan** or in the signature dialog (§2.10).

**Notes.** Findings are recorded as counts and narrative in the audit report, not as separate records. Track
each finding's corrective action in the linked CAPA.

---

### 5.3 Risk

**Purpose & intent.** The Risk module records quality risks, in line with ICH Q9, from identification through
assessment, mitigation and review to closure. Each risk is scored before and after mitigation, and the
acceptance decision is documented with a justification.

**Who can do what.**
- **View:** every role except Operations User and Commercial User.
- **Create and edit a risk, Submit for Assessment, Submit for Review:** Quality Manager, Quality User, Regulatory
  Manager, Regulatory User, Authorised Person, Auditor, Trainer.
- **Accept assessment, Close:** Quality Manager, Authorised Person. **Return:** Quality Manager, Authorised Person.
- **Administrative re-open, Delete:** Administrator.
- **Electronically signed:** every workflow step.

**Scoring.** Each risk is scored from **1 to 5** on three factors:
- **Severity:** 1 Negligible, 2 Minor, 3 Moderate, 4 Major, 5 Critical.
- **Probability:** 1 Rare, 2 Unlikely, 3 Possible, 4 Likely, 5 Almost certain.
- **Detectability:** 1 High (easily detected) to 5 Low (hard to detect).

The **RPN** (risk priority number) is Severity × Probability × Detectability, so it ranges from 1 to 125.
MintQMS calculates it automatically and colour-codes it:

| RPN | Band |
|---|---|
| 80 or more | High (red) |
| 40 to 79 | Medium (amber) |
| Below 40 | Low (green) |

After mitigation, the same three factors are scored again to give the **residual RPN**.

**Record lifecycle.** `Identification → Pending Assessment → Mitigation → Pending Review → Closed`.

| Step | Move | Who | Requires |
|---|---|---|---|
| Submit for Assessment | Identification → Pending Assessment | any role above | |
| Accept Assessment | Pending Assessment → Mitigation | QM/AP | Optional assessment notes |
| Return | Pending Assessment → Identification | QM/AP | |
| Submit for Review | Mitigation → Pending Review | any role above | Mitigation strategy, residual scores, acceptance decision and its justification |
| Close | Pending Review → Closed | QM/AP | Review conclusion |
| Return | Pending Review → Mitigation | QM/AP | |
| Re-open | Closed → Mitigation | Administrator | Justification |

**Step-by-step walkthrough.**
1. **Identify.** *Quality Assurance → Risk Register → Create.*
   - Enter the title, description and category: product quality, patient safety, data integrity, supply
     chain, regulatory compliance, equipment, personnel or environmental.
   - Give the initial severity, probability and detectability scores, and name the risk owner.
   - Link the affected products, processes, assets, materials and suppliers.
   - You can already record a planned mitigation strategy, target completion date (today or later), monitoring
     plan and next review date.

   The risk gets a number and starts in **Identification**.
2. **Submit for Assessment** (signed). The risk can no longer be edited while it waits.
3. **Accept Assessment** (QM/AP, signed, with optional assessment notes). The risk moves to
   **Mitigation**. A manager who disagrees uses **Return** to send it back to Identification.
4. **Mitigate.** Edit the risk to record:
   - the mitigation strategy, target and actual completion dates
   - the **residual** severity, probability and detectability (the residual RPN is calculated)
   - the **acceptance decision**: is the residual risk acceptable? This needs a justification.
   - the monitoring plan and next review date
5. **Submit for Review** (signed). MintQMS refuses until the mitigation strategy, all three residual scores, the
   acceptance decision and its justification are filled in.
6. **Close** (QM/AP, signed, with a **review conclusion**). The risk is closed and its retention date is
   set. A reviewer who is not satisfied uses **Return** to send it back to Mitigation.

**Handling exceptions.**
- **Editing:** a risk can be edited only in Identification (all fields) and Mitigation (the mitigation,
  residual and review fields). While pending assessment or review, or once closed, it is read-only.
- **Re-open:** an Administrator can re-open a closed risk to Mitigation, signed and with a justification, e.g.
  when its periodic review finds the controls no longer adequate.
- **Delete:** Administrator only; the risk is hidden, not erased.

**Dashboard and register.**
- **Risk Dashboard** shows:
  - open, closed and pending-assessment counts
  - High, Medium and Low RPN counts, with a list of high-RPN open risks
  - risks past or approaching their target completion date
  - category and status summaries
  - recent activity
- **Register:** exports to Excel; each risk exports as PDF or CSV.
- **Next review date:** recorded on the risk; MintQMS does not send reminders for it.

**Four-eyes rule (§2.9).** Whoever submitted the assessment cannot accept it, and whoever submitted the mitigation for review cannot close the risk. This also applies to risks still in the older *Review* state. Name or plan the next people with **Assign / plan** or in the signature dialog (§2.10).

**Notes.** Attachments (e.g. FMEA worksheets) are added on the risk and keep their integrity fingerprint.
Deleting one needs a reason, and the file remains retrievable. Every change and signature is in the audit trail.

---

## 6. Quality Operations

### 6.1 Suppliers

**Purpose & intent.** The Suppliers module maintains approved and qualified suppliers through assessment,
approval, qualification, periodic re-qualification, suspension and cancellation — the backbone of a controlled
supply chain.

**Who can do what** (Read-Only views only; every transition below is electronically signed):

| Action | Who can do it |
|---|---|
| Create / Edit a supplier (Edit while *Pending*) | Quality Manager, Quality User, Authorised Person, Operations User, Commercial User |
| Start assessment | Quality Manager, Quality User, Authorised Person |
| Add / remove addresses (while *Pending*) | Quality Manager, Quality User, Authorised Person, Operations User, Commercial User |
| Upload / remove supplier documents (assessment stages only) | Quality Manager, Quality User, Authorised Person, Operations User, Commercial User |
| Link / unlink quality records (assessment stages only) | Quality Manager, Authorised Person |
| **Approve; Qualify; Suspend; Cancel** | **Quality Manager, Authorised Person** |
| Reactivate | Quality Manager, Authorised Person (not the Administrator) |
| Return to assessment; Start New Review | Quality Manager, Authorised Person |
| Delete (early states) | **Administrator** |

**Record lifecycle.** Main path: `Pending → Under Assessment → Approved → Qualified`. Exception/terminal states:
`Pending Suspension → Suspended`, `Pending Cancellation → Cancelled`, and `Rejected`.

| Step | Move | Who |
|---|---|---|
| Start assessment | Pending → Under Assessment (or → Pending Suspension / Pending Cancellation when recommending) | QM/QU/AP |
| Approve | Under Assessment → Approved | **QM/AP** |
| Qualify | Approved → Qualified | **QM/AP** |
| Return to assessment | Under Assessment / Pending Suspension / Pending Cancellation → Pending | **QM/AP** |
| Suspend | Approved / Qualified / Pending Suspension → Suspended | **QM/AP** |
| Cancel | Approved / Qualified / Pending Cancellation → Cancelled | **QM/AP** |
| Reactivate | Suspended → Pending (approval cleared) | **QM/AP** |
| Start New Review | Approved / Qualified / Suspended / Cancelled → Pending | **QM/AP** |

The system accepts only these moves; any other transition is refused, whatever buttons are shown.

**Step-by-step walkthrough.**
1. **Add the supplier.** *Quality Operations → Supplier Register → Create.* Capture the supplier details — it
   starts **Pending**.
2. **Start assessment** and sign → **Under Assessment**. Record the qualification assessment (attach evidence).
3. **Approve.** A Manager/AP **Approves** the supplier and signs → **Approved**. Approval needs a **future next
   review date** (from the review frequency, or set in Edit for *Discretional*). The approval dialog also offers
   an optional **Approval Expiry** date — for a time-limited approval — which must be a future date and needs a
   reason. Left blank, the approval stands until the next review.
4. **Qualify** (where a further qualification step applies) and sign → **Qualified**. Qualifying also needs a
   future next review date, and may set its own Approval Expiry (with reason), replacing the one set at
   approval.
5. **Maintain.** Keep the supplier current through **re-qualification reviews** — see *Review cycle & history*
   below.

**Review cycle & history.** A qualified supplier is kept current by re-qualification reviews, which may be
*scheduled* or *unscheduled*:

- **Scheduled.** When a supplier is approved, the system sets its **next review date** from the chosen **review
  frequency** — *Annual*, *Biannual*, *Three-yearly*, or *Discretional* (a date you set manually). The home
  dashboard flags suppliers whose review is **overdue** or **due within 30 days**, so reviews are prompted
  rather than relying on memory.
- **Unscheduled.** A review can be started at any time in response to an event; its **trigger** is recorded as
  *Deviation*, *Complaint*, *Audit*, *Risk*, *Change* or *Other* (as opposed to *Scheduled*).

Starting a review (**Start New Review** on the supplier) records the trigger and a summary, then returns the
supplier to **Pending** so it runs through the assessment → approval → qualification cycle again; the next
review date is recalculated from the frequency when it is re-approved, and **Last Review** shows the date the
review started. A review can be started from Approved, Qualified, Suspended or Cancelled.

**Approval stays valid during a re-review.** While an Approved or Qualified supplier is being re-reviewed, it
keeps its **standing approval** and may still be used. The supplier page shows a *Re-review in progress* banner
(trigger, start date, current stage), the register shows *Re-review: <stage>*, and the dashboard lists it under
**Re-reviews in Progress**. Any Approval Expiry still applies.

**Approval expiry.** When an Approval Expiry is set, the supplier page and dashboard warn **30 days** before it
and flag it once **expired**. The status does not change automatically — start a review or suspend the supplier.

**Documents and quality records are locked outside assessment.** Supplier documents and linked quality records
can be changed only while the supplier is Pending, Under Assessment, Pending Suspension or Pending Cancellation.
Once it is Approved, Qualified, Suspended or Cancelled they are read-only; start a new review (or reactivate a
suspended supplier) to change them. Uploads, deletions, links and unlinks are recorded in the supplier's audit
trail; removing a document asks for a reason and keeps it under **Deleted documents**.

**How previous instances are kept.** Each completed cycle is preserved as a **snapshot** — a full, read-only
copy of the supplier's state at that point (status, addresses, documents and linked quality records), together
with the review trigger, who reviewed it, and the next-review date that applied. The **Review History** page
lists every snapshot newest-first; open one to see exactly what the supplier looked like at that cycle. The live
record always shows the current cycle, while the snapshots form the inspection-ready trail of prior
re-qualifications.

**Handling exceptions.**
- **Send back:** **Return to Assessment** sends the supplier back to *Pending* for rework (signed).
- **Suspend / Cancel:** a Manager/AP can suspend or cancel a supplier (a reason is required and signed); these
  may route via *Pending Suspension* / *Pending Cancellation* when an assessment is needed first. In that case
  the person who recommended the suspension or cancellation in the assessment cannot also decide it (§2.9).
- **Reactivate:** a suspended supplier can be **Reactivated** back to *Pending* (signed); its previous approval
  is cleared, so it must be re-assessed and approved before use.
- **Removing a record:** Administrator only, early states, soft delete.

**Four-eyes rule (§2.9).** Whoever submitted the assessment cannot approve or qualify the supplier, and whoever recommended a suspension or cancellation cannot decide it. A manager can be assigned to each of these decisions (§2.10); starting a new review ends the assignment of the stage the supplier leaves.

**Notes.** Creating suppliers and maintaining their addresses and documents is open to operational and
commercial roles, but every
**qualification, approval, suspension and cancellation decision is reserved for the Quality
Manager/Authorised Person**. A supplier record can be linked to the **quality records raised against it** —
deviations, complaints, CAPAs, changes, risks and audits — giving a single view of a supplier's quality
history (see §2.8).

---

### 6.2 Maintenance

**Purpose & intent.** The Maintenance module schedules and records work on equipment and facilities:
preventive and corrective maintenance, calibration, qualification (IQ/OQ/PQ), cleaning and inspection. It
separates **doing the work** (operations) from **reviewing it** (quality). Recurring work schedules itself: when
a job is reviewed, the next one is created automatically.

**Who can do what.**
- **View:** Administrator, Quality Manager, Quality User, Authorised Person, Auditor, Trainer, Read-Only,
  Operations User.
- **Create (schedule) a job:** any of the above except Read-Only and the Administrator.
- **Edit a job:** Quality Manager, Authorised Person.
- **Record Work** (work performed, parts used, cost, while the job is In Progress): Quality Manager, Quality User,
  Authorised Person, Operations User.
- **Start Work, Complete Work, Send Back to Scheduled / In Progress:** Quality Manager, Quality User, Authorised
  Person, Operations User.
- **Review Work:** Quality Manager, Authorised Person. **Send Back to Completed, Suspend, Reactivate:** Quality
  Manager, Authorised Person.
- **Administratively re-open a reviewed job; Delete:** Administrator.
- **Electronically signed:** every workflow step.

**Record lifecycle.** `Scheduled → In Progress → Completed → Reviewed`, plus **Suspended**.

| Step | Move | Who | Notes |
|---|---|---|---|
| Start Work | Scheduled → In Progress | operations roles | Records who did the work and the start time |
| Complete Work | In Progress → Completed | operations roles | Records the end time; downtime is calculated |
| Send Back | In Progress → Scheduled | operations roles | Reason required |
| Send Back | Completed → In Progress | operations roles | Reason required |
| Review Work | Completed → Reviewed | QM/AP | Closes the job; schedules the next one |
| Send Back to Completed | Reviewed → Completed | QM/AP | Reason required; cancels the auto-scheduled next job |
| Suspend | Scheduled, In Progress or Completed → Suspended | QM/AP | Reason required |
| Reactivate | Suspended → Scheduled | QM/AP | |
| Administrative re-open | Reviewed → Completed | Administrator | Reason required; clears the review and cancels the auto-scheduled next job |

**Step-by-step walkthrough.**
1. **Schedule.** *Quality Operations → Maintenance Register → Create.*
   - Choose the **asset** (and process, if relevant) and enter the title and description.
   - Choose the **type**: preventive, corrective, calibration, qualification, cleaning or inspection.
   - Choose the **frequency**: one-time, weekly, monthly, quarterly, semi-annual, annual or as needed. Only
     sensible combinations are allowed. For example, corrective work is one-time or as needed, and qualification
     is never on a recurring schedule.
   - Choose the **priority** and the **scheduled date** (today or later).
   - Link any deviations or CAPAs that prompted the work.

   The job starts in **Scheduled**, and the next due date is calculated from the frequency.
2. **Start Work** (signed) when the work begins. MintQMS records who performed it and when it started.
3. **Record the work.** While the job is In Progress, the person doing it fills in **Record Work** on the job's
   page: work performed, parts used and cost. This can be saved as often as needed, and each save is recorded in
   the audit trail. Attach calibration certificates, service reports or checklists.
4. **Complete Work** (signed) when it is finished, with optional notes. MintQMS records the end time and
   calculates the downtime.
5. **Review Work** (QM/AP, signed). The reviewer checks the record and attachments, and the job moves to
   **Reviewed** (its retention date is set). For recurring work, the next job is **created automatically**,
   scheduled for the next due date. The confirmation message gives its number.

**Handling exceptions.**
- **Send back:** at each stage the work can be sent back one step, signed and with a reason. Sending a reviewed
  job back to Completed also cancels the next job that was created when it was reviewed. A new one is created
  when it is reviewed again.
- **Re-opening a reviewed job:** an Administrator can **administratively re-open** a Reviewed job back to
  Completed for re-review (signed, reason required). As with *Send Back to Completed*, the review is cleared and
  the next job that was scheduled automatically at review is cancelled; both are logged.
- **Suspend / Reactivate:** put a job on hold, e.g. equipment out of service (signed, reason required).
  Reactivating returns it to Scheduled.
- **Editing:** a job can be edited while Scheduled, In Progress, Completed or Suspended; once Reviewed it is
  read-only.
- **Delete:** Administrator only, and only before work has started; the record is hidden, not erased.

**Overdue work.** A job whose scheduled date has passed before work starts is shown as **overdue** on the
dashboard and register; its status stays *Scheduled*. The dashboard also lists work due within the
**maintenance warning period** (*Settings → System Settings*, 30 days by default).
**No e-mail or on-screen alert is sent**, so review the dashboard regularly.

**Dashboard and register.**
- **Maintenance Dashboard:** overdue jobs, jobs due within the maintenance warning period, status and type
  summaries, and recent activity.
- **Register:** exports to Excel; each job exports as PDF or CSV.

**Four-eyes rule (§2.9).** Whoever started the work cannot review it. Name the next person with **Assign** or in
the signature dialog (§2.10); jobs still in the older *Overdue* state can be assigned for Start Work too.

**Notes.** Linked deviations and CAPAs appear under *Linked Records* (§2.8). Records with the older status
*Approved* (from before the current workflow) can also be re-opened by an Administrator.

---

### 6.3 Batch Release

**Purpose & intent.** Batch Release is the formal disposition of product batches, with a legally-defined
**Authorised Person (AP)** certification step (PIC/S Annex 16). Quality prepares the dossier, operations enter
test data, and the AP makes the certification decision. Released records are locked.

**Who can do what** (Read-Only views only; every transition below is electronically signed):

| Action | Who can do it |
|---|---|
| Create / Edit; enter checklist, test results, specs, documents, cross-references | Quality Manager, Quality User, Authorised Person, **Operations User** |
| Submit for review; submit to AP; return for rework (to Draft) | Quality Manager, Quality User, Authorised Person |
| Place on hold; lift hold | Quality Manager, Authorised Person |
| **Certify; Reject; Override Rejection; Return for rework (from Pending AP Decision); Issue Certificate** | **Authorised Person only** |
| Confirm release | Authorised Person, Quality Manager |
| Close | Quality Manager, Quality User, Authorised Person |
| Cancel | Quality Manager, Quality User |
| Administratively re-open | **Administrator** |

The Administrator (a technical role) takes no Batch Release workflow step and enters no data. Each button is shown
only to the roles that may use it.

**Record lifecycle.** `Draft → Under Review → Pending AP Decision → Certified → Released`, with branches **On
Hold** and **Rejected**, and terminal states **Closed** and **Cancelled**. From *Pending AP Decision* the AP can
move the record to **On Hold**, **Certified**, **Rejected**, or back to **Under Review**.

| Step | Move | Who |
|---|---|---|
| Submit for review | Draft → Under Review | QM/QU/AP |
| Submit to AP | Under Review → Pending AP Decision | QM/QU/AP |
| **Certify** | Pending AP Decision → Certified | **AP** |
| **Reject** | Pending AP Decision → Rejected | **AP** |
| Confirm release | Certified → Released | AP/QM |

**Step-by-step walkthrough.**
1. **Create the release record.** *Quality Operations → Release Register → Create.* It starts **Draft**.
2. **Build the dossier.** Enter the checklist, test results and specifications (operations and quality can enter
   data); attach documents. Import specs from the product where available.
3. **Submit for review** and sign → **Under Review**; then **Submit to AP** and sign → **Pending AP Decision**.
4. **AP decision.** The **Authorised Person** reviews and either **Certifies** (→ Certified) or **Rejects**
   (→ Rejected), signing the decision. The AP can also place the record **On Hold** or send it back to review.
5. **Release.** After certification, **Confirm Release** and sign → **Released**. Issue the **release
   certificate(s)** — CoA / CoC, see below — then **Close** when complete.

**Release certificates (CoA / CoC).** The formal release documentation is generated from the record once a batch
is **Certified** (or **Released**):

- **Types.** A **Certificate of Analysis (CoA)** — product and batch details with the **test results against
  their specifications**; a **Certificate of Conformity (CoC)** — the conformance statement; or a **Combined**
  CoA + CoC.
- **Who & how.** Only the **Authorised Person** can issue a certificate, and issuance is
  **electronically signed**. Each certificate is given a unique **certificate number**, and the AP can add a
  **certification/issuance statement** in their name.
- **Fixed at issue.** Issuing saves the **complete certificate** exactly as issued — product and batch details,
  manufacturing and packaging sites with their GMP references, testing laboratories, the releasing company and
  its licence reference, the test results, the AP's statement, and your organisation's name, address and logo —
  in the **site language** of that moment, with a **SHA-256 checksum**. The certificate is always shown (and
  printed or saved as PDF from the browser) from that stored copy, after checking the checksum: re-opening the
  record, renaming the organisation, changing the logo, changing the site language or a user's own language,
  or a software update never alter an issued certificate. A copy that fails the checksum is not shown and the
  event is recorded in the audit trail. The certificate's current status (*Superseded*, *Withdrawn*) is shown
  above it. Certificates issued before stored copies were introduced are fixed once, in English, the first time
  the upgraded system starts (marked "issued before stored copies were kept").
- **Check the content against your local rules.** The certificate shows the product's **Registration Number**
  (e.g. the ARTG number in Australia) and the releasing company's **Manufacturing Licence No.**, and is signed by
  the Authorised Person (PIC/S Annex 16 model); the default statements are written for that model. Translating the certificate does **not** make it meet another
  country's rules (for example COFEPRIS in Mexico, which expects Spanish GMP documentation and a *Responsable
  Sanitario*): check your local requirements, and have the certificate wording in another language reviewed by
  a native-speaking regulatory professional before use.
- **Re-issue & supersession.** Issuing a new certificate of the same type **supersedes** the previous one; the
  earlier certificate is retained (marked *Superseded*, with a version number) so the certificate history stays
  auditable.

**Handling exceptions.**
- **Hold:** **Place On Hold / Lift Hold** (Manager/AP) pauses and resumes the disposition (signed). Lifting a hold
  returns the record to *Under Review*, or — only for a hold placed at *Under Review* — to *Draft* for rework; a hold
  placed at *Pending AP Decision* goes back to *Under Review* only (one step, as at every approval step).
- **Send back:** **Return for Review** (Quality) or **Return to Under Review** (AP); a rejected batch can be
  re-entered to review via **Return From Rejection** (AP override).
- **Cancel:** the record can be **Cancelled** (Quality), or **Administratively re-opened** by an Administrator.

**Notes.** This is the strictest separation of duties in the system: **only the Authorised Person may Certify or
Reject** a batch (or override a rejection) — not even the Administrator, a technical role. Quality staff prepare; operations enter test data; the AP certifies.

---

## 7. Regulatory

> **Access pattern for the whole Regulatory group.** Every role except Operations User and Commercial User can
> view the regulatory modules. **Creating, editing and moving records through their workflow is restricted to
> the regulatory roles: Regulatory Manager and Regulatory User** (not the Administrator, a technical role). Quality Manager can also move
> Signal Reviews and Periodic Reports through their workflow. Read-Only can view but never change. Each module
> section states which steps are electronically signed.
>
> **Deadlines in this group.** MintQMS calculates and displays regulatory deadlines (adverse-event reporting clocks,
> decision dates, expiries, renewals, conditions, report due dates) and highlights them on the dashboards. It
> does **not** send e-mail or on-screen alerts for them, so make checking the dashboards part of your
> procedures.

### 7.1 Pharmacovigilance — Adverse Events

**Purpose & intent.** Manages individual adverse-event safety cases (ICSRs) from intake through medical review,
approval and closure. It works out the reporting deadline for serious cases, records the regulatory
submission, produces the **CIOMS I** form, and supports follow-up reports. Cases can be linked to complaints,
CAPAs and periodic reports (PSURs). A case locks when it is approved.

**Who can do what.**
- **View** the register, dashboard and cases: every role except Operations User and Commercial User.
- **Create, edit, move through the workflow, record the submission to the authority, link complaints, create follow-ups and
  void cases:** Regulatory Manager, Regulatory User. **Approve, Reject** and **Close** a case: Regulatory Manager,
  Regulatory User. Not the Administrator, a technical role.
- **Electronically signed:** every workflow move (Submit for Review, Complete Evaluation, Send Back, Approve,
  Reject, Close) and Create Follow-up.

**Record lifecycle.** `Draft → Under Medical Review → Pending Approval → Approved → Closed`, plus **Voided**.

| Step | Move | Rule |
|---|---|---|
| Submit for Review | Draft → Under Medical Review | Needs the four minimum case elements (below); serious cases also need Day 0 |
| Complete Evaluation | Under Medical Review → Pending Approval | Needs the medical narrative; blocked if a reportable serious case has passed its reporting deadline with no submission date recorded. Records who completed the evaluation (cleared again by Send Back or Reject) |
| Send Back | Under Medical Review → Draft | Optional comment. A case awaiting approval goes back one step, with *Reject* |
| Reject | Pending Approval → Under Medical Review | Optional comment |
| Approve | Pending Approval → Approved | Locks the case; records the approver. **Four-eyes:** not by whoever completed the evaluation (§2.9) |
| Close Case | Approved → Closed | |
| Void | Any unlocked case → Voided | Approved and closed cases cannot be voided |

**Seriousness and the reporting clock.**
- **Seriousness criteria:** death, life-threatening, hospitalisation, disability, congenital anomaly, medically
  important. Ticking any of them makes the case **serious**.
- **Day 0** is the date your organisation first received the minimum information for a valid case.
- **Reporting deadline**, calculated automatically from Day 0, in calendar days set in *Settings → System
  Settings → Adverse Event Reporting Deadlines* (set them to the rules of the authority you report to):
  - **7 calendar days** by default for fatal or life-threatening cases
  - **15 calendar days** by default for other serious cases
- If you change the seriousness or Day 0, the deadline is recalculated (with the settings in force then). A
  later change of the settings does not move the deadline of an existing case.

**Step-by-step walkthrough.**
1. **Log the case.** *Regulatory → Pharmacovigilance → Adverse Events → Create.* The form has numbered
   sections:
   1. **Report Info:** report type (initial or follow-up), source (spontaneous, literature, clinical study,
      post-market study, digital media, regulatory authority, other), Day 0, and any special-access reference
      (e.g. the Australian SAS).
   2. **Patient:** identifier (initials or code, never a full name), date of birth or age, sex, weight, height,
      medical history, concomitant medicines, pregnancy.
   3. **Suspect Product:** choose the product (name and registration number fill in), batch, route, dose and frequency,
      indication, treatment dates, action taken, and dechallenge and rechallenge results.
   4. **AE Details:** description, MedDRA preferred term and system organ class, start and end dates, outcome,
      seriousness criteria.
   5. **Case Assessment:** severity, causality (certain to unclassifiable), expectedness, medical narrative,
      evaluator and date, and whether it points to a possible signal.
   6. **Regulatory:** whether the case is reportable to the authority and why, submission method and date, the
      authority's case reference (e.g. the TGA ADRS number), overseas reporting, whether to include it in the next PSUR, and significant safety issue.
   7. **Attachments.**

   The reporter's details (name, type, qualification, institution and contact details) are recorded too. The
   case gets a number **AE-YYYY-NNNN** and starts in **Draft**.
2. **Submit for Review** (signed). The case must have the four minimum elements of a valid case: an
   identifiable reporter, an identifiable patient, a suspect product and a description of the event. Serious
   cases also need Day 0.
3. **Medical review.** Complete the **Case Assessment** (causality, expectedness, severity and the medical
   narrative), then **Complete Evaluation** (signed) → Pending Approval.
4. **Report to the authority if required.** On the **Regulatory** tab, record the decision and, once submitted,
   use **Log Authority Submission** to record the date, method and the authority's case reference. Do this **before the deadline**:
   MintQMS will not let a reportable serious case move to Pending Approval after its deadline unless the
   submission date is recorded.
5. **Approve** (signed). The case locks. **Export CIOMS** produces the CIOMS I form as a PDF at any stage.
6. **Close Case** (signed) when all actions are complete.

**Follow-ups and links.**
- **Follow-up report:** new information on an approved or closed case is added with **Create Follow-up**
  (signed). This creates a new Draft case linked to the original, numbered from it (e.g. AE-2026-0012/F1). It
  copies the case, reporter, patient and product details, and starts a new reporting clock with Day 0 set to
  today.
- **Complaint:** **Link Complaint** connects the case to a complaint, e.g. a product complaint that involved an
  adverse event. Allowed while the case is unlocked.
- **CAPA:** an approved case can raise a linked CAPA (**Create CAPA**).
- **PSUR:** cases marked *include in next PSUR* can be linked to a periodic report (§7.4).

**Handling exceptions.**
- **Send Back / Reject:** return the case for rework (signed, with an optional comment).
- **Void:** for a case logged in error or a duplicate. The case stays in the system, marked Voided, and is
  excluded from the dashboard. Approved and closed cases cannot be voided.
- **Locked case:** an approved or closed case cannot be edited. New information goes into a follow-up.

**Dashboard.** *Regulatory → PV Dashboard* shows:
- open, serious and non-serious case counts
- cases approaching or past their reporting deadline
- cases submitted this month
- possible signals flagged on cases
- a status chart and recent activity

The deadline is shown on each case. **No e-mail or on-screen alert is sent**, so check the dashboard daily.

**Notes.** Every change, transition, link, upload and deletion is recorded on the **Audit Trail** tab.
Attachments removed with a reason remain retrievable, marked as deleted.

---

### 7.2 PV Literature Monitoring

**Purpose & intent.** A log of the literature searches you carry out to detect safety information about your
products in published literature. Each entry records one search, so you can show that monitoring is done at the
frequency your procedures require. It is a register, with no approval workflow.

**Who can do what.**
- **View:** every role except Operations User and Commercial User.
- **Create and edit entries:** Regulatory Manager, Regulatory User.

Entries cannot be deleted; correct them by editing. Every change is audit-logged.

**Step-by-step walkthrough.**
1. *Regulatory → Literature Monitoring → Create.*
2. Record:
   - the search date and who searched
   - the databases searched (e.g. PubMed, Embase)
   - the search terms
   - the date range covered
   - the number of results, how many were relevant, and how many adverse events were identified
   - notes
3. Save.
4. If the search found a reportable case, log it as an adverse event (§7.1), with source *Literature*.

**Notes.** Keep the search terms consistent between searches, so the log shows continuous coverage.

---

### 7.3 PV Signal Review

**Purpose & intent.** Records the evaluation of potential safety signals and their outcome.

**Where signals come from.** You do not create signal reviews by hand. Once a day MintQMS looks at the adverse
events reported in the last 90 days (voided cases excluded). When **three or more cases share the same MedDRA
preferred term**, it opens a signal review for that term, unless an open review for it already exists. The review
records the term, the date it was detected and the number of cases.

**Who can do what.**
- **View:** every role except Operations User and Commercial User.
- **Edit** (assignee, assessment notes, conclusion): Regulatory Manager, Regulatory User.
- **Move through the workflow:** Quality Manager, Regulatory Manager, Regulatory User. Moves are
  audit-logged; the **decision** — Confirm or Refute — is **electronically signed** and taken by a Quality
  Manager, Regulatory Manager or Regulatory User (not the Administrator).
- **Four-eyes (§2.9):** whoever did the assessment cannot Confirm or Refute the signal. MintQMS records the assessor
  as the person who last changed the assessment notes, or else the person who put the signal under review; moving
  it back to Open clears it.

**Record lifecycle.**

| From | Can move to |
|---|---|
| Open | Under Review |
| Under Review | Open (back), Confirmed, Refuted |
| Confirmed | Closed |
| Refuted | Closed |

**Step-by-step walkthrough.**
1. Open the review: *Regulatory → Signal Reviews*. Its page lists the cases that triggered it.
2. **Assign** it to a reviewer and move it to **Under Review**.
3. **Assess** the cases (and literature) and record your assessment notes.
4. **Conclude:**
   - **Confirmed** if there is a new or changed risk
   - **Refuted** if there is not

   If you need more data first, set the conclusion to **Ongoing Monitoring** (via Edit) and keep the review
   Under Review. MintQMS records who reviewed it and when.
5. **Act on a confirmed signal.** **Create CAPA** raises a linked CAPA, e.g. for a label update or risk
   management plan change. A confirmed signal may also need reporting to the authority under your procedures, outside
   MintQMS.
6. **Close** the review.

**Notes.**
- **Threshold:** the automatic three-cases-in-90-days rule is a screening aid only. Your PV procedures may
  require other signal-detection methods (e.g. reviewing literature and periodic data).
- **Closed or refuted reviews:** once a term's review is closed or refuted, a new review opens if the threshold
  is met again.

---

### 7.4 PV Periodic Reports (PSUR)

**Purpose & intent.** Manages periodic safety reports (PSUR/PBRER) for a product: preparing the report for a
reporting period, linking the adverse-event cases it covers, review, submission to the authority and acceptance.

**Who can do what.**
- **View:** every role except Operations User and Commercial User.
- **Create, edit, link cases, and add or remove attachments:** Regulatory Manager, Regulatory User.
- **Move through the workflow:** Quality Manager, Regulatory Manager, Regulatory User; **Submit
  Report** (to the authority) and **Accept Report**: Quality Manager, Regulatory Manager, Regulatory User (not the
  Administrator).
- **Electronically signed:** Submit and Accept.

**Record lifecycle.**

| Step | Move | Signed? |
|---|---|---|
| Send for review | In Preparation → Under Review (and back) | No |
| Submit Report | Under Review → Submitted (sets the submission date if empty) | **Yes** |
| Accept Report | Submitted → Accepted (report locked) | **Yes** |

**Step-by-step walkthrough.**
1. **Create the report.** *Regulatory → PSUR / Periodic Reports → Create.* Choose the product (approved
   products only), the title, the reporting period (start and end) and the **due date**. It starts **In
   Preparation**.
2. **Link the cases.** The report page lists adverse-event cases marked *include in next PSUR* (on the case's
   Regulatory tab) that are not yet in a report. **Link** each one to this report.
3. **Write the content.** Record the exposure data and the benefit–risk conclusion. **Export PSUR Data**
   produces an Excel workbook of the report details and all linked cases (seriousness, causality,
   expectedness, regulatory status), as input to the report document. Upload the report and supporting files
   under **Attachments**.
4. **Under Review:** move it for review (MintQMS records who prepared it); send it back to In Preparation if
   changes are needed.
5. **Submit Report** (signed) when sent to the authority — by **someone other than the person who prepared it**
   (four-eyes, §2.9). Then record the authority's reference number.
6. **Accept Report** (signed) when the authority acknowledges or accepts it. The report is then locked: it can
   no longer be edited and attachments cannot be added.

**Deadlines.** The register shows each report's due date and flags reports past their due date with no
submission date. **No e-mail or on-screen alert is sent**, so check the register as part of your procedures.

---

### 7.5 Regulatory Intelligence

**Purpose & intent.** Tracks each product registration or application through its whole regulatory life: strategy
and dossier preparation, submission and authority review, the decision, then conditions, variations, renewals,
suspension or withdrawal. One record is one application for one product in one jurisdiction. Approved records are
locked so that a live authorisation cannot be changed casually; changes go through a variation or renewal. The
module also holds the record's milestones (with standard templates per authority), conditions of approval,
variations, special-access pathways and their six-monthly supply reports, and supporting documents.

**Who can do what.**
- **View** the register, dashboard and records: every role except Operations User and Commercial User.
- **Create, edit, move through the workflow, and manage milestones, conditions, variations, access pathways,
  reports and documents:** Regulatory Manager, Regulatory User.
- **Delete** a record: Administrator only, at the Quality Manager's written request.
- **Electronically signed:** Approve, Reject, Withdraw and Suspend. Other moves (e.g. Advance to Preparation,
  Mark Submitted, Clock Stop) are recorded in the audit log but not signed.

**Record lifecycle.**
`Strategy → Preparation → Submitted → Under Review → Approved`, with these branches:

| From | Can move to | Notes |
|---|---|---|
| Strategy | Preparation | |
| Preparation | Strategy (back), Submitted | Submitted sets the submission date if empty |
| Submitted | Preparation (back), Under Review, Withdrawn | Under Review sets **Day 0** (the regulatory clock start) if empty |
| Under Review | Clock Stop, Approved, Conditions Active, Rejected, Withdrawn | Clock Stop = authority questions; the clock is paused |
| Clock Stop | Under Review | **Restart Clock** when you respond |
| Approved | Variation Required, Renewal Due, Suspended, Withdrawn | Approved **locks** the record |
| Conditions Active | Approved, Suspended, Withdrawn | Approval only when every condition is Closed or Waived |
| Variation Required | Under Review, Approved | Record unlocked while the variation is handled |
| Renewal Due | Submitted, Withdrawn | Record unlocked for the renewal submission |
| Suspended | Under Review (reinstatement), Withdrawn | Suspended records are locked |
| Rejected, Withdrawn | — | Closed: the record can no longer be edited |

Reject, Withdraw and Suspend need a reason.

**Step-by-step walkthrough.**
1. **Create the record.** *Regulatory → RI Register → Create.* Choose the **product** (its name, active
   substance, dosage form and strength fill in automatically), the **jurisdiction** and the **application type**
   (the list depends on the jurisdiction, e.g. TGA Category 1, Priority Review, Provisional Approval). Add the
   indication, submission method, any expedited flags (orphan, priority review, breakthrough, PRIME, conditional
   approval), key dates, fees and contacts. The record gets a number **RI-YYYY-NNNN** and starts in **Strategy**.
2. **Strategy → Preparation.** Use **Advance to Preparation** while the dossier is assembled. Record the
   strategy notes, pre-submission meeting and dossier lock dates. Upload documents on the **Attachments** tab.
3. **Submit.** **Mark Submitted** when the dossier goes to the authority. Enter the authority reference number
   (e.g. the ARTG or submission number) and acknowledgement date when you receive them.
4. **Under Review.** Use **Under Review (set Day 0)** when the authority starts its assessment. MintQMS sets the
   **target decision date** from Day 0 plus the application type's standard clock (where one is defined).
   - **Milestones tab:** **Apply Standard Template** adds the authority's usual milestones with planned dates
     counted from Day 0. Templates exist for the ten pre-loaded jurisdictions: Australia (TGA), New Zealand
     (Medsafe), EU (EMA), US (FDA), Canada, Singapore, Malaysia, Brazil, Mexico and Colombia. You can also add
     milestones by hand. Update each one with its actual date and status (Pending, In Progress, Completed,
     Overdue, Skipped). A template can only be applied while the record has no milestones.
   - **Clock stop:** when the authority issues questions, use **Clock Stop**; when you respond, **Restart Clock**
     (back to Under Review).
5. **Decision.**
   - **Approve:** sign. If the record is flagged *conditional approval*, it goes to **Conditions Active**;
     otherwise to **Approved**, which sets the approval and decision dates, locks the record and takes an
     **approval snapshot** (see Notes).
   - **Reject** or **Withdraw:** sign and give the reason.
6. **Conditions of approval** (**Conditions** tab). Add each condition the authority imposed: type (REMS, RMP,
   confirmatory study, supply report, label update, PSUR schedule, safety study, other), description and due
   date. Move it through Outstanding → In Progress → Submitted, then **Close Condition** with completion notes,
   or mark it Waived. **Raise CAPA** creates a CAPA linked to the condition. When every condition is Closed or
   Waived, **Approve (Conditions Met)** moves the record to Approved.
7. **After approval.**
   - **Variations** (**Variations** tab): add each post-approval change with its type (EU Type IA/IB/II,
     extension; major/minor variation; US PAS, CBE-30, supplements; Canadian and other types), description and
     dates. Use **Variation Required** to unlock the record while a variation is under assessment, then return
     to Approved or Under Review.
   - **Renewal:** as the expiry date approaches, use **Initiate Renewal** (a reason is required). The record
     moves to **Renewal Due** and unlocks; **Submit Renewal** sends it back to Submitted, and approval starts a
     new approval cycle.
   - **Suspend** (signed, reason required) when the authority suspends the authorisation; **Reinstate
     (Re-review)** returns it to Under Review.
8. **Access pathways** (**Access Pathways** tab). For supply outside the normal registration, e.g. TGA Special
   Access Scheme A/B/C, Authorised Prescriber, CTN/CTA clinical trials, expanded access or named-patient supply,
   add a pathway record. It gets a number **AP-YYYY-NNNN** and holds the pathway type, patient identifier or
   prescriber, approval letter number, approval and expiry dates, status (Requested → Eligibility Assessment →
   Submitted → Approved → Active → Suspended Pending Renewal / Closed / Rejected), clinical justification, and
   whether adverse-event reporting applies.
   - **Six-monthly supply reports:** on the pathway record, add each report with its period, quantity supplied,
     the date sent to the authority and the authority's reference. The next report due date moves to six
     months after the period end.
9. **Licences & Certs tab.** Lists any licences or certificates that depend on this application. The link is
   made from the licence record (*Licences & Certifications → Dependencies tab*).

**Handling exceptions.**
- **Locked record:** an Approved or Suspended record cannot be edited. Use Variation Required, Initiate Renewal,
  Suspend, Withdraw or Reinstate as appropriate.
- **Closed record:** Rejected and Withdrawn records are frozen and cannot be edited.
- **Wrong step taken:** the "back" moves (Back to Strategy, Back to Preparation, Back to Under Review) correct
  early-stage mistakes; later decisions are corrected through the workflow, not by editing.
- **Deleting:** Administrator only. The record is hidden, not erased. Uploaded documents can be removed with a
  reason; they remain retrievable, marked as deleted.

**Deadlines and the dashboard.** *Regulatory → RI Dashboard* shows active and under-review counts, decisions
due soon, approvals expiring soon, open conditions, overdue milestones and six-monthly reports, expiring access
pathways, status and jurisdiction summaries, and recent activity. MintQMS checks these deadlines daily (decision
due within 30 days, expiry within 90 days, condition due within 30 days, access pathway expiry within 60 days,
six-monthly report within 30 days, clock stops longer than 90 days). **These checks are written to the server
log only; no e-mail or on-screen alert is sent.** Review the dashboard regularly (e.g. weekly) as part of your
procedures.

**Notes.**
- **Approval history.** Each time a record is approved, MintQMS saves a complete snapshot of the record, its
  conditions and the documents current at that approval (**Approval History** tab). The documents are tagged
  with that approval cycle, so each cycle's dossier stays identifiable through renewals and variations.
- **Register and exports.** The RI Register can be filtered by jurisdiction, status and year. Applications and
  access pathways can each be exported to Excel.
- **Retention.** A retention date is set when the record is approved, rejected, withdrawn or suspended, using
  the Regulatory Intelligence retention period in *Settings → System Settings*.
- **Audit Log tab:** every change, transition, upload and deletion, with old and new values.

---

### 7.6 Licences & Certifications

**Purpose & intent.** Tracks the licences, permits and certificates the business depends on, through their whole
life: application, assessment, issue, renewal, variation, suspension, withdrawal and expiry. It covers three
categories:
- **Regulatory licences:** federal and state licences and permits, e.g. TGA wholesale, import and manufacturing
  licences, ODC import/export licences and permits, state wholesale licences. These are pre-loaded as licence
  types.
- **ISO and private certifications**, e.g. ISO 9001 certificates.
- **Third-party site approvals**, e.g. GMP evidence for overseas manufacturers (GMP clearance in Australia), via
  a Mutual Recognition Agreement, a review of another authority's inspection (Compliance Verification) or an
  on-site inspection by the authority.

A record can be held by your **own company** or by a **third party** (an external manufacturing or supply site,
linked to a supplier). Issued records are locked; changes go through a variation or renewal.

**Who can do what.**
- **View** the register, dashboard, calendar and records: every role except Operations User and Commercial User.
- **Create, edit, move through the workflow, and manage conditions, documents and dependencies:**
  Regulatory Manager, Regulatory User.
- **Delete** a record: Administrator only, at the Quality Manager's written request.
- **Electronically signed:** Issue, Suspend and Withdraw. Other moves are recorded in the audit log but not
  signed.

**Record lifecycle.**
`Draft → Applied → Under Assessment → Issued / Active`, with these branches:

| From | Can move to | Notes |
|---|---|---|
| Draft | Applied, Not Applicable | Not Applicable needs a justification (licence confirmed not required) |
| Applied | Draft (back), Under Assessment, Withdrawn | |
| Under Assessment | Applied (back), Issued / Active, Suspended, Withdrawn | Issue needs the licence number and issue date |
| Issued / Active | Renewal Due, Expired, Variation Required, Suspended, Withdrawn | Issued **locks** the record |
| Variation Required | Under Assessment, Issued / Active | Unlocked while the change is handled |
| Renewal Due | Applied, Expired, Suspended | Unlocked for the renewal application |
| Expired | Applied | Restart with a new application |
| Suspended | Applied | Reinstatement application |
| Withdrawn | Draft | Re-open |
| Not Applicable | Draft | Re-open |

Suspend and Withdraw need a reason.

**Step-by-step walkthrough.**
1. **Create the record.** *Regulatory → LC Register → Create.*
   - **Classification:** choose the holder type (own company or third party) and the category. For a third
     party, link the supplier and the site address and country.
   - **Licence type:** choose from the list for that category. The issuing body and default renewal lead time
     fill in from the licence type.
   - The record gets a number **LC-YYYY-NNNN** and starts in **Draft**.
2. **Fill in the details** across the tabs:
   - **Licence Details:** licence or certificate number, scope, application, issue and expiry dates, next
     renewal due and renewal lead time (in days).
   - **GMP / ISO**, for third-party GMP clearances: GMP evidence pathway (MRA, review of another authority's inspection, or
     on-site inspection by the authority),
     site country, manufacturing steps covered, last inspection date and authority, requests for information
     (RFI date, response due, response sent), letter of access. For ISO certificates: certification body and
     its accreditation, standard version, certificate scope, next surveillance audit and recertification dates.
   - **Contacts:** internal responsible person, external consultant, authority contact and portal user name.
   - **Fees.**
3. **Apply** when the application goes to the authority or certification body (→ Applied). Move to **Under
   Assessment** while it is reviewed. Upload the application form and correspondence on **Attachments**.
4. **Issue** (signed) when the licence or certificate is granted. The licence number and issue date must be
   filled in first. The record moves to **Issued / Active** and locks, the documents current at that point are
   tagged with this approval cycle, and an **approval snapshot** is saved (see Notes).
5. **Conditions** (**Conditions** tab). Add any conditions imposed on the licence, with a due date. Complete
   each one (**Mark Complete**, with notes) or waive it (**Confirm Waiver**, with a reason). **Raise CAPA**
   creates a CAPA linked to the condition.
6. **Dependencies** (**Dependencies** tab). **Link Application** connects the licence to the Regulatory
   Intelligence applications that rely on it, e.g. a GMP clearance that a registration depends on. Linked
   licences then appear on the application's *Licences & Certs* tab, so an expiring licence can be traced to
   the products it affects.
7. **Keep it current.**
   - **Renewal:** **Initiate Renewal** (a reason is required) moves the record to Renewal Due and unlocks it.
     Then move it to **Applied** when the renewal application is lodged, and Issue again when granted, which
     starts a new approval cycle.
   - **Variation:** use **Variation Required** for a change to an issued licence, then return it to Under
     Assessment or Issued / Active.
   - **Expiry:** if a licence lapses, use **Mark Expired**. Records are **not** expired automatically.

**Handling exceptions.**
- **Suspend or Withdraw** (signed, reason required): use when the authority suspends the licence, or you
  surrender it. Both lock the record. A suspended licence is reinstated through a new application (→ Applied).
- **Not Applicable:** records a documented decision that a licence is not needed. **Revert to Draft** re-opens
  it.
- **Locked record:** issued, expired, suspended and withdrawn records cannot be edited, and documents cannot be
  added. Use the workflow actions above.
- **Deleting:** Administrator only. The record is hidden, not erased. Uploaded documents can be removed with a
  reason; they remain retrievable, marked as deleted.

**Deadlines, calendar and dashboard.**
- **LC Dashboard** shows:
  - active, renewal-due and expired counts
  - records expiring within the **LC expiry warning period** (*Settings → System Settings*, 90 days by default);
    the home page shows the same list
  - open conditions
  - overdue responses to authority questions (RFIs)
  - ISO surveillance audits due within 60 days
  - status and category summaries
- **LC Calendar** shows expiry dates, renewal start dates (expiry minus the lead time), ISO surveillance audits,
  RFI response deadlines and condition due dates.
- **Expiry report** lists records expiring within a chosen number of days (the LC expiry warning period by
  default). The register can be
  filtered by category, holder type, status, licence type and expiry window, and exported to Excel.
- **Daily check:** MintQMS checks each active licence against its renewal lead time (90 days if none is set)
  and flags expired ones. **These checks are written to the server log only; no e-mail or on-screen alert is
  sent, and the status does not change automatically.** Review the dashboard and calendar regularly as part of
  your procedures.

**Notes.**
- **Approval history.** Each issue saves a complete snapshot of the record, its conditions and the documents
  current at that time (**Approval History** tab).
- **Document types:** certificate, inspection report, GMP evidence package, authority letter, application form,
  site master file, quality agreement, surveillance audit report, other.
- **Retention:** a retention date is set when a record expires, is suspended or is withdrawn, using the
  Licences & Certifications retention period in *Settings → System Settings*.
- **Audit Log tab:** every change, transition, upload and deletion.

---

## 8. Documents & Training

### 8.1 Document Management

**Purpose & intent.** Controls the lifecycle of quality documents (SOPs, policies, etc.) and ties document
approval to **mandatory training**: a document only becomes effective once the people who must be trained on it
have completed that training. Effective documents are published to a company-wide **Document Library**, and every
download is watermarked with the document's status.

**Who can do what** (this module uses an author-based model; Read-Only views only; key actions are signed):

| Action | Who can do it |
|---|---|
| **See and open** a version in the Document Register (page, version history, file) | **Everyone**: every approved version — in force, superseded or withdrawn. Drafts, versions under review and rejected versions: their **author**, Quality Managers, Authorised Persons and the Administrator. Seeing a version gives no right to act on it |
| Create a document | Any signed-in user except the Administrator (you become the document's **author**) |
| Edit a document | The document's **author** |
| Submit for review | The author |
| **Approve** | **Quality Manager or Authorised Person** |
| Reject | Quality Manager or Authorised Person |
| **Issue manually; Obsolete** | **Quality Manager or Authorised Person** (GMP decisions — not the Administrator) |
| **Reinstate a withdrawn document** (signed, with a reason) | **Quality Manager or Authorised Person** |
| Return for rework | Quality Manager / Authorised Person |
| Edit the **training requirements** of a draft | The author, Trainer, Quality Manager or Authorised Person |
| Prepare a change to the training requirements of an approved/effective document | Trainer, Quality Manager or Authorised Person |
| **Approve / reject that change** (signed) | **Quality Manager or Authorised Person** |
| Initiate periodic review | The document's author, Quality Manager or Authorised Person |
| Reassign author (in-progress drafts) | Quality Manager / Authorised Person |
| Delete | Administrator, at the Quality Manager's written request |

**Record lifecycle.** `Draft → Under Review → Approved → Effective`, plus **Rejected** and **Obsolete**.

| Step | Move | Who |
|---|---|---|
| Submit for review | Draft → Under Review | Author |
| Approve (assigns training) | Under Review → Approved | **QM/AP** |
| Return for rework | Under Review → Draft | QM/AP |
| Reject | Under Review → Rejected | **QM/AP** |
| Issue (manual) | Approved → Effective | **QM/AP** |
| Becomes effective automatically | Approved → Effective when all assigned training is complete | system |
| Previous version replaced | Effective → Obsolete, when the new version becomes Effective | system |
| Initiate periodic review | Effective → new draft version | Author/QM/AP |
| Obsolete | Approved/Effective → Obsolete | **QM/AP** |
| Reinstate (withdrawn document) | Obsolete → **new** draft version (the obsolete version stays obsolete) | **QM/AP** |

**In-house and external documents.** A document is either written in-house or **external** (ticked *This is an
externally-sourced document* when it is created, for example a supplier's or an authority's document; this cannot be
changed later). The Document Register marks an external document with an **External** badge next to its number; its
**Source** column (shown with *Column visibility*) says **In-house** or **External** for every document, and the
*External Only* button lists only the external ones. The Excel export of the register has the same **Source** column;
cells with no value show **—**, never a blank.

**Step-by-step walkthrough.**
1. **Draft.** *Documents → Document Register → Create.* Author the document and upload the file. It starts in
   **Draft**; as its author you can edit it. If **Training Required** is ticked, fill in the **Training
   Requirements** box on the document's page: for each role that must be trained, its **full training type**
   (Read & Acknowledge, or Competency Assessment — the training a person new to the document receives). The
   author, a Trainer, Quality Manager or Authorised Person can edit it while the document is a draft; during
   review it is read-only, so the reviewer checks the training needs with the content.
2. **Submit for review** and sign → **Under Review**.
3. **Approve.** A Quality Manager or Authorised Person **Approves** the document and signs. During approval, **training
   is assigned** to the relevant groups (by role or named users), as read-and-understand or competency
   assessment, with a due date. The groups are **filled in from the training requirements** (one group per
   training type, the roles ticked); for this version the approver can still change the training type (for
   example Read & Acknowledge for a minor change), add people or groups and set due dates. The approval signature
   puts the training requirements **in force**. If the table was left empty, the roles chosen in the groups, with
   their training type, become the document's requirements. The document moves to **Approved**.
4. **Training completes.** As assigned people complete their training (see §8.2), the document **automatically
   becomes Effective**. A Quality Manager or Authorised Person can also **Issue** it manually (with a
   justification, signed) to make it Effective despite outstanding training.
5. **Use.** Effective documents appear in the **Document Library** for everyone to read; downloads are
   watermarked "Approved copy — valid at time of download".

**Versions, periodic review & history.** A document keeps a stable **document number** (its ID) across every
revision, plus a **version number** that advances each time it is revised. All versions sharing that number are
retained and listed newest-first in the document's **version history**, so superseded versions are never lost
and you can always see what was effective at any point. The **Document Register** lists every version for everyone
— the version in force, versions under review (for those who may see them, see *Who can do what*), and obsolete
versions with their status and version number; use the status filter (e.g. *Effective*) to see only what is in force
(the register remembers the filter you chose until you change it). To *use* a
document, take it from the **Document Library**, which shows only documents in force; an obsolete copy is
watermarked "OBSOLETE DOCUMENT - FOR REVIEW ONLY".

- **How a review is prompted.** If a document is marked for **periodic review**, a **review-due date** is set
  when it is approved. The home dashboard then flags documents whose review is **overdue** or **due within 30
  days**, so the cycle is prompted rather than relying on memory.
- **Running a review / revision.** The document's author, a Quality Manager or an Authorised Person uses **Initiate periodic review** on the
  Effective document (available once its review-due date has passed); to revise an Approved or Effective document
  at any other time, use **New Version** at the bottom of its page (a reason for change is required). Either way a
  **new version** is opened as a draft
  and runs it through Draft → Under Review → Approved/Effective again. While in draft the new version carries a
  minor number; on approval it is rounded up to the next whole version. **The previous version stays Effective
  (and in the Library) until the new version becomes Effective** — when its training is complete, or when it is
  issued manually. At that moment the previous version becomes **Obsolete** (obsolete date and retention period
  set), its trainings still open are cancelled (the new version's training replaces them), and it is kept in
  the history. While a new version is in progress the previous one is locked: it cannot be revised again until
  the new version takes over, is deleted as a draft, or is made obsolete before taking over (the previous one is
  then unlocked). The new version starts with a **copy of the training requirements**. Whoever initiates the review becomes the
  author of the new version; a manager can hand the drafting to someone else with **Reassign author**.

**Handling exceptions.**
- **Return for rework:** a reviewer can send the document back to Draft for revision (signed).
- **Reject:** a document can be rejected during review.
- **Periodic review:** see *Versions, periodic review & history* above.
- **Obsolete:** retire a document (Quality Manager or Authorised Person, with a reason, signed); this cancels any
  outstanding training for it. Only an Approved or Effective version that is not being revised can be made
  obsolete. Obsolete is final: the version cannot be edited, revised or made Effective again. The register, its Excel
  export and the document page say **Obsolete (withdrawn)** — made obsolete by hand — or **Obsolete (superseded)** —
  replaced by a newer version (the register's *Obsolete* filter finds both). A **rejected revision**
  still waiting for rework is retired with it (made Obsolete, audit-trailed) when nothing of the document stays in
  force, so the document can only come back through a signed reinstatement.
- **Reinstate a withdrawn document:** a document made obsolete by hand (*withdrawn* — not replaced by a newer
  version) can be brought back. On its latest approved version, a Quality Manager or Authorised Person clicks
  **Reinstate as New Version**, gives a reason and signs. MintQMS creates a **new draft version** under the same
  number (numbered after every earlier version), with that version's file, details and training requirements; the
  person who reinstated it is the author (*Reassign author* can hand it on). The draft then goes through the normal
  review, approval and training; the obsolete version stays obsolete, and the audit trail of both shows the
  reinstatement and the reason. Not offered on a version replaced by a newer one (revise the current version
  instead), while any version of the number is in progress or in force, or twice at the same time. To bring back
  the wording of an older version, reinstate the latest one and upload the older file into the draft, saying so in
  the reason for change.
- **Where is this document mentioned?** (everyone; *Documents → Where is a document mentioned?*, the button of the
  same name on every document page, and *Reports*). Choose a document — click the box and type part of its number or
  title; matching documents appear as you type, 20 at a time, more as you scroll — and MintQMS lists where its **number** is
  mentioned —
  1. **in other controlled documents** (number, version, title, status; drafts and documents under review included,
     obsolete versions only when *Include obsolete versions* is ticked, as history);
  2. **in files attached to records of every module**, each marked either *In use: check whether an update is
     needed* (products, materials, processes, assets, customers, services, suppliers, regulatory applications,
     licences — while current) or *Records an event: usually information only* (deviations, CAPA, changes,
     complaints, audits, risks, maintenance, trainings, batch release, pharmacovigilance; also ended records and files
     of an earlier approval cycle or supplier approval);
  3. **in master-data links** (as in *Document Links Review*).

  The whole file is searched, each file is listed once, and only the **whole number** counts (*SOP-001* is not found
  in *SOP-0010* or *SOP-001-F01*). Readable files: PDF with text, Word, Excel, PowerPoint (.docx, .xlsx, .pptx),
  OpenDocument (.odt, .ods, .odp) and CSV. **Not searched** — and counted as such, with the reason and module, in the summary
  (*Files that cannot be searched (whole system)*: the same total for every document, because these files could not
  be checked for any number) and the Excel export, which names each file: images, scanned PDFs, old .doc/.xls/.ppt files, ZIP archives, damaged or
  password-protected files. A record you may not open is listed with its number, type and status only, and the person to ask
  (*No access: ask …*): whoever is assigned to the record's current step; otherwise the record's named person (document
  author, lead auditor, risk owner, regulatory lead, licence responsible person, trainer, or who created the supplier or
  release record); otherwise the Quality Managers. Deactivated people are skipped. Filters, print and Excel (every row, plus the files not searched). **Information only:**
  the list may be incomplete (a document mentioned by title only is not found); it is not a GMP control. Each file's
  text is read once, in the background, shortly after it is uploaded — after an upgrade to 1.7.0 every existing file
  is read once (the report says when this is still in progress).
- **When making a document obsolete**, the dialog also lists (information only, nothing to confirm) the other
  documents in force or in progress and the attachments that mention it, with a link to the full list: check whether
  making it obsolete affects any of them, and tell or ask the people responsible.
- **When a new version is submitted for review and on the Approve page**, MintQMS lists the MintQMS documents the
  version mentions by number that are **not in force** — withdrawn, or not yet in force — so the references can be
  checked (information only; a mistyped number cannot be recognised).
- **Changing the training requirements of an approved or effective document** (no new version needed):
  *Change training requirements* in the Training Requirements box. A Trainer, Quality Manager or Authorised Person
  prepares the change with a reason; it takes effect only when a **Quality Manager or Authorised Person approves
  it with an electronic signature** (or it is rejected with a reason, or withdrawn). The previous lines are kept,
  so the box shows which requirements applied from which date (*Earlier changes*). Approving it proposes the
  trainings now needed (§8.2). While a change waits, Quality Managers, Authorised Persons and Trainers see it on
  **Home** and in *Training → Trainings to confirm* (document, proposed requirements, reason, who prepared it, with
  a link to the document); when assignment e-mails are on (§2.10), Quality Managers and Authorised Persons other
  than the person who prepared it get an e-mail (a link only — no document or reason).
- **Author unavailable (e.g. left the company).** A draft is editable only by its author, so work could become stranded. To hand a draft
  over cleanly, a Quality Manager or Authorised Person uses **Reassign Author** on the document (*Workflow Actions*): pick the new author, give a
  reason, and sign. Only **in-progress** documents (Draft or Under Review) can be reassigned — an
  approved/effective version's authorship is fixed — and the handover is recorded in the audit log
  (*"Author reassigned from … to …"*). Reassign to someone **other than** the intended approver to preserve
  separation of duties. Departing users are normally **deactivated, not deleted**, so existing records and
  signatures stay intact.

**Four-eyes rule (§2.9).** A document's author cannot approve it (the approval form does not open for them). Name or plan the next people with **Assign / plan** or in the signature dialog (§2.10).

**Notes.** Approval, manual issue and making a document obsolete are reserved for the Quality Manager / Authorised
Person; authors manage their own drafts. Coupling effectiveness to training completion is the core control of this
module.

---

### 8.2 Training

**Purpose & intent.** Manages training — both **read-and-understand** acknowledgements and **competency
assessments** — most often created automatically when a document is approved. Each assigned person's progress is
tracked individually and acknowledged with an electronic signature; a personal **My Training** view shows
everyone what they owe, and compliance views let managers see who is outstanding. The **Training Register**
lists each training's **Trainees** (a cancelled trainee is marked *Cancelled*); type a person's name in its
**Search** box to list every training they are or were in. People who see only their own trainings see no other
names.

**Who can do what** (Read-Only views only):

| Action | Who can do it |
|---|---|
| Create / Edit / Cancel a training; upload evidence for a trainee | Quality Manager, Regulatory Manager, Trainer, Authorised Person (not the Administrator) |
| Completion of a training | **By itself**, when its last trainee completes (no separate step) |
| **Acknowledge reading** (sign off your own training) | The **assigned trainee** (own record only) |
| **Verify competency** (confirm a competency assessment) | **Quality Manager, Trainer** (not the Administrator) — never for their own competency |
| See *Trainings to confirm*; prepare a proposal; ask for a **retraining** | Trainer, Quality Manager, Authorised Person |
| **Confirm or decline** a proposed training (signed) | **Quality Manager, Authorised Person** — never their own training |
| See the **Training Matrix** | Admin, Quality Manager, Regulatory Manager, Trainer, Authorised Person, Auditor |
| See anyone's **Training Record** (print, Excel) | Admin, Quality Manager, Regulatory Manager, Trainer, Authorised Person, Auditor — and everyone their own |
| Delete | **Administrator**, at the Quality Manager's written request |
| Administratively re-open | **Administrator**, at the Quality Manager's written request |

**Editing a training** (*Edit*, while it is not completed or cancelled): the name, description, due date and
trainer can be changed; the **document cannot** (if it is wrong, cancel the training and create a new one). The
trainee list shows each active person with their **roles**, with a role filter. **Ticking** a person adds them;
**unticking** cancels their part with a **reason** — their row stays in the record — and a person who completed the
training cannot be removed. Every addition and removal is in the training's audit trail. If everyone is removed,
the training stays open (it is not counted as completed, and its document does not become Effective by itself). A person's roles are also
shown in the training's trainee list, in *Ask for retraining*, in the approval form's *Assign Specific Users* and in
the task-assignment lists.

**Two lifecycles.**
- **Each trainee's record:** `Scheduled → In Progress → [Pending Trainer Confirmation] → Completed` (or *Failed*,
  *Cancelled*).
- **The overall training:** `Scheduled → Completed` once everyone assigned has finished.

**Step-by-step walkthrough.**
1. **Assignment.** Training is usually created automatically when a document is approved (or created manually by a
   trainer/manager). Each assigned person sees it in **Training → My Training**.
2. **Acknowledge (read-and-understand).** The trainee opens their assignment, reads the material and
   **Acknowledges Reading**, signing electronically. Their record moves to **Completed**.
3. **Competency assessment.** For competency-type training, acknowledging moves the record to **Pending Trainer
   Confirmation**; a **Trainer** (or Quality Manager) then **Verifies Competency**, marking it
   **Completed** or **Failed**.
4. **Roll-up.** When all assigned people are **Completed**, the overall training is **Completed** — and any linked
   document automatically becomes **Effective**.

**Handling exceptions.**
- **Cancel:** a training can be cancelled (→ Cancelled).
- **Failed:** a competency assessment can be recorded as not met.
- **Re-opening:** an Administrator can re-open a completed training, at the Quality Manager's written request (it
  returns to Scheduled and the completion is cleared, but the prior completion remains in the audit trail). Make the
  correction with *Edit* (for example add a trainee) and save: once every trainee has completed, the training
  completes again by itself, with a new attendance list.

**Training certificates and attendance lists.** A trainee's **training certificate** (*My Certificate*) is issued
the moment that trainee's training is completed — when they acknowledge reading, or when the trainer confirms
their competency — and not before (a failed competency attempt gets none). The **attendance list** (*Completion
Record*) is fixed the moment the whole training is completed; while the training is open it is shown live and
marked **NOT FINAL**. Both are saved exactly as issued, in the site language of that moment, with a SHA-256
checksum, and always shown from that copy: renaming a trainee, changing the organisation or logo, or changing
the language never alters them. If an Administrator re-opens the training, its attendance list is marked
superseded (kept, never deleted) and a new one is fixed when the training is completed again.

**Proposed trainings (Training → Trainings to confirm).** MintQMS proposes a training for a person and a document
when the person is active, holds a role the document's training requirements list, and has no training (completed,
running or proposed) on the document's current version — for example when a user is given a role, or a role is
added to a document's requirements. The proposed type is the requirement's full training type for a person new to
the document, or the type of the version's approval training for someone trained on an earlier version. A
**Competency Assessment** is also proposed when the person's role requires one, they have only read the current
version (Read & Acknowledge) and never completed a Competency Assessment on the document, and nothing is running —
for example after a requirement change from Read & Acknowledge to Competency Assessment — so such a gap always has
a next step waiting. Nothing starts by itself:
- the list shows **one line per document** (how many people wait, how many are prepared, the roles involved and
  since when); **Open** shows that document's proposals, to prepare and confirm its people together;
- a **Trainer**, Quality Manager or Authorised Person can **prepare** a proposal (training type, trainer, due date,
  note), one at a time or with **Prepare selected** for all ticked rows at once;
- a **Quality Manager or Authorised Person confirms** the selected proposals with an electronic signature — one
  training record is created per document, training type, trainer and due date — or **declines** them with a
  reason (a declined proposal is not proposed again for that version). The same person may prepare and confirm.
- A Competency Assessment needs a trainer before it can be confirmed.
- Quality Managers, Authorised Persons and Trainers see on **Home** how many are waiting; when assignment e-mails
  are on (§2.10), Quality Managers and Authorised Persons get one e-mail per batch of new proposals (how many and a
  link only — no names or documents).
- Trainings started from proposals do not hold back the document's Effective status (only the approval training
  does).

**Retraining.** In the Training Matrix (↻ in a person's cell), a Trainer, Quality Manager or Authorised Person can
**ask for a retraining** of one person on one document — for example after a deviation, a CAPA or a long absence:
training type (Competency Assessment by default), a reason, an optional linked record number, trainer and due date.
It appears in *Trainings to confirm* and starts once confirmed.

**Role changes and deactivation.** When a role is taken away from a person, their open trainings that came
through that role (and that no remaining role requires) are cancelled, with a note in the training's audit trail;
trainings they were chosen for by name stay. When an account is **deactivated**, all of that person's open
trainings and proposals end (they can no longer complete them, and they do not hold back a document becoming
Effective); if the account is reactivated, MintQMS proposes the role-based trainings again.

**Training Matrix (Training → Training Matrix).** Built from the live data, for audits and day-to-day follow-up:
- **By role:** every role against each document, with the full training type it requires (R&A / Competency), or
  **—** where the role needs no training on that document.
- **By person:** each active person against each document that has training requirements (its newest Approved or
  Effective version), with a coloured status: **Trained** (completed on the current version, and the full
  training type at least once), **Competency assessment needed** (the current version was read, but the
  Competency Assessment the role requires has not been done and nothing is arranged — red), **Waiting for
  confirmation** (a proposed training not yet confirmed), **In progress**, **Waiting for trainer** (read; the
  trainer has not yet confirmed competency), **Overdue**, **No training arranged** (required, nothing arranged or
  proposed — red) or **—** (not required for the person's roles; never left blank). Cells link to the training.
- Filters: role, person, document category, **document type**, a **single document** (who must be trained on it and
  where each person stands), only people with training outstanding, and **hide roles and people with nothing
  required**. Column headings show the document number, version and title, with a list of the
  documents shown below the table; the headings and the first column stay in place while scrolling.
  **Print / PDF** from the browser, or
  **Export to Excel** (role × document, person × document, a detail list, and an export-info sheet with who
  exported it and when, in the site time zone).

**Training record per person (Training → Training Records).** One page with everything about one person's training —
the "training file" an inspector asks for. Choose the person (deactivated people are listed too, marked; type any part of a name, e-mail or role in
the **Person** box to find them); the page shows, with the date, time zone and who generated it, a **summary**
(how many documents are required now and how many are in each status, how many history lines, how many proposals
wait for a decision), then:
1. **Required now** — each document in force whose requirements include one of the person's roles, with the same
   status as the Training Matrix (Trained, In progress, Overdue, Competency assessment needed…). *Only show
   outstanding* hides the trained lines.
2. **Training history** — every training the person was in, newest first, one line per attempt: type, the role it
   came through (or *Named*), status, due date, when it was read and when and by whom competency was verified (one
   column), notes (a failed attempt's notes, or why a place was cancelled), the training certificate (date and
   SHA-256) and the number of evidence files. Failed attempts and cancelled places are kept. A search box (training,
   document or notes) and a status filter narrow a long history.
3. **Proposed trainings and retraining** — each proposal with its reason, status, who decided and when, and the note.
   Proposals still waiting for a decision come first; decided ones are folded away (*Show decided proposals*) while
   any wait.
4. **Roles and account** — when the account was created, each role added or removed and by whom, activations.

The search, filters and folding change only the screen: **Print / PDF** (landscape, headings repeated on every page)
and **Export to Excel** (four sheets — the first with the summary — and the export information) always include
every line. Open it from *Training → Training
Records*, from a person's name in the Training Matrix (*By person*), or from *Settings → Users* (*Training record*).
Quality Managers, Authorised Persons, Trainers, Regulatory Managers, Auditors and the Administrator (reading only)
open anyone's record; everyone opens **their own** with **My training record** in *My Training* or the Profile.

**Notes.** A trainee can only act on **their own** assignment — no one can acknowledge training on someone else's
behalf. Trainers and Quality Managers confirm competency (never their own); a training completes by itself when its
last trainee completes — there is no separate completion step. The Administrator only deletes or re-opens a training
at the Quality Manager's written request.

**Dashboard.** *Training → Training Dashboard* lists overdue trainings and trainings due within the **training
warning period** (*Settings → System Settings*, 30 days by default), together with recently completed trainings.
Each person sees their own assignments under *Training → My Training*.

---

## 9. Reference / Master Data

This covers six registers that underpin the quality records: **Products, Materials, Processes, Assets, Services
and Customers**. They behave identically, so they are documented together.

**Purpose & intent.** Each register holds approved reference records (with their own document library) that other
records refer to — for example a deviation about a product, or a release against a product specification. Records
**lock once approved**, so approved reference data cannot be silently changed.

**Who can do what** (Read-Only views only; **approval is electronically signed**):

| Action | Who can do it |
|---|---|
| Create / Edit / Submit for review | Quality User, Quality Manager |
| Send back to draft | Quality Manager, Authorised Person |
| **Approve** (signed; the previous version becomes **Obsolete**) | **Quality Manager, Authorised Person** — not the person who submitted it for review or made the last change (four-eyes rule, §2.9) |
| Upload / remove documents on the record | Quality User, Quality Manager |
| Delete record (early states) | Administrator, at the Quality Manager's written request |

**Record lifecycle.** `Draft → Under Review → Approved → Obsolete`.

| Step | Move | Who |
|---|---|---|
| Submit for review | Draft → Under Review (records who submitted it) | QU/QM |
| Approve | Under Review → Approved (locks) | **QM/AP**, signed |
| Send back to draft | Under Review → Draft | QM/AP |
| Previous version | Approved → Obsolete, when its new revision is approved | automatic |

**Step-by-step walkthrough.**
1. **Create.** *Reference Data → (Products / Materials / …) → Create.* Enter the record's details and attach any
   controlling documents. It starts in **Draft**.
2. **Submit for review** (→ Under Review). MintQMS records who submitted it.
3. **Approve.** Another person — a Quality Manager or the Authorised Person — checks the record and **Approves**
   it with their e-mail and password; it **locks** and is stamped with the approver and date. Under the four-eyes
   rule (§2.9) the person who submitted it for review, or who made the last change, cannot approve it: this is the
   second check on the accuracy of the data (product specifications, for example, become the acceptance criteria of
   Batch Release). The Administrator, a technical role, does not approve reference data.
4. **Maintain.** Edit early-state records as needed. Editing an approved record starts a new revision; when that
   is approved, the previous version becomes **Obsolete**.

**Per-register notes.** *Products* carry specifications, strengths and types; *Customers* add a dashboard and link
to complaints; *Services, Assets, Processes* and *Materials* carry linked documents and connect to the quality
records that affect them. Behaviour is otherwise identical.

**Linked controlled documents.** A record can be linked to controlled documents (*Related Documents*; only
documents **in force** can be added). A link stays on the **version the record was approved with**: when that
document gets a new version or is withdrawn, MintQMS does **not** move the link by itself — that would change the
approved record without review. Instead:
- the record's page shows each linked version's state: **In force**, **Superseded by vX.XX** (amber, with a link to
  the version in force) or **Obsolete (withdrawn)** (red);
- *Reports → Document Links Review* lists every record (not obsolete) still linked to a superseded or withdrawn
  version, to review on a regular basis (print, Excel);
- to update a link, **revise the record** (Edit): the old link stays shown with its state in brackets; remove it and
  add the version in force. The revision is then reviewed and approved as usual. A link is never dropped without
  someone removing it, and every change of links is in the record's audit log (*Related Documents Changed* — added
  and removed versions);
- when a document is approved or made obsolete, its page lists the records linked to it (information only).

**Versioning & change history.** Each reference record carries a **version number** that advances as it is
revised — a minor increment while in draft, rounded up to the next whole number when it is re-approved. Because
an approved record is **locked**, changing one means unlocking it, editing and re-approving. Unlike controlled
documents, reference data does not keep a separate copy of each prior version; its change history is the
record's **audit log**, which captures every field-level change with who made it and when.

**Notes.** Approval is electronically signed and under the four-eyes rule; submitting and sending back are not
signed. Reference data has no task assignment (§2.10).

---

## 10. Reporting & Oversight

### 10.1 Reports

**Purpose & intent.** A read-only reporting area that draws together information across modules. No records are
changed here.

**Who can do what.** Viewing and exporting is open to Admin, Quality Manager, Quality User, Authorised Person,
Auditor, Trainer and Read-Only.

**Available reports:**
- **Management Review** — a consolidated quality overview for management-review meetings (Excel export).
- **Training Compliance** — who is up to date and who is outstanding on training (Excel export).
- **Overdue Items** — records past their due dates across modules, with who is **assigned** to each (§2.10).
- **Supporting Document Expiry** — supporting documents approaching or past expiry.
- **Document Links Review** — products, materials, processes, assets, customers and services (not obsolete) still
  linked to a document version that was superseded or withdrawn, with the version in force; optionally every link
  (print, Excel). See §9, *Linked controlled documents*.
- **Where is a document mentioned?** — the documents, attachments of every module and master-data links that mention
  a document's number (information only; print, Excel). Open to **everyone** — it lives under *Documents*. See §8.1.
- **Task Assignments** — who is responsible for the step every open record in the workflow modules with task assignment is at, and
  who is planned next: open and overdue tasks **by person** (with their oldest assignment), the tasks **no one is
  named for** by module and stage, and the full list with the task, the person, *Planned next*, the due date and an
  **Assign / plan** button that opens the record's Responsibilities dialog — filtered by module, person (or *No one
  named*) and *Overdue only* (Excel export).
  Open to Administrator, Quality Manager, Authorised Person and Auditor.

**How to use.** *Reports → (choose a report).* Apply any filters, review on screen, and use **Export** where the
report offers it.

---

### 10.2 Dashboards

**Purpose & intent.** Most modules open with a **dashboard** — an at-a-glance summary of what is open, overdue or
awaiting action — and the **Home** page aggregates highlights across the system. Dashboards are read-only.

**Who can do what.** Each dashboard follows its module's view access; the **Training dashboard** is limited to
Admin, Quality Manager, Regulatory Manager, Trainer, Authorised Person and Auditor. On **Home**, each module's cards
appear only to people who can open that module (the *Regulatory Overview* only to those with a regulatory module);
*Documents for Review* lists your own drafts (all drafts for Quality Managers, Authorised Persons and the
Administrator) and *Scheduled Trainings* the trainings you are in (all trainings for those who see the whole Training
Register). Throughout MintQMS a button or link is shown only if you may use it — none leads to "access denied".

**How to use.** Open a module and choose its **Dashboard** view, or start from **Home** for the cross-module
summary; the Home page starts with your own work (*My Tasks*, *Available Tasks*, *Coming Up*, *Raised by me* — §2.10). Use the figures to find work needing attention, then click through to the records.

---

## 11. Administration

> Administration is tightly restricted. **Only the Administrator** can create users, manage user roles and change
> system settings; other senior roles get **view-only** access to user and audit information. All administration
> pages are under the **Settings** menu.

### 11.1 Users & Roles

**Purpose & intent.** Create user accounts, view them and their sign-in history, and manage which roles each
user holds.

**Who can do what.**
- **View** the user list and a user's history: Administrator, Quality Manager, Regulatory Manager, Auditor.
- **Create a user** and **manage a user's roles** (assign/remove): **Administrator only**.
- The **Roles** list is view-only (roles are pre-defined in the system, not created through the interface).
- **Every user can see their own roles**: click your name at the top right (*Profile*) — the **My roles** box
  lists them with a short description. Only an Administrator can change them.

**How to use.** *Settings → Users.*
1. **Create a user.** Choose **Create New User**, enter the person's first and last name, a user name, their
   e-mail address and an initial password, and save. The new user must **confirm their e-mail address** before they can sign in: MintQMS
   e-mails them a confirmation link. If e-mail is not yet set up (§11.2), the confirmation page shows the link
   instead, for the Administrator to pass on.
2. **Give the user roles.** Open the user's **Manage Roles**, tick the roles they need (see §3), and save.
   Roles decide what each person can do; give each user only the roles their job needs.
3. **Review.** Open a user to see their details and sign-in history.

**Deactivating a user.** In **Manage Roles**, turn **Active** off. The person can no longer sign in, keeps their
history and signatures, and is no longer offered for any task. Any open assignments they had end (§2.10), with a
*Task Unassigned* line in each affected record's audit trail.

**Notes.** Granting/removing roles is the key access-control action and is reserved for Administrators; other
senior roles can review users and their login history but cannot change permissions.

---

### 11.2 System Settings & Release Certification Statements

**Purpose & intent.** Configure system-wide settings — including **retention periods** (which drive disposal
eligibility), password policy and cool-down periods — and the **batch-release certification statements**.

**Who can do what.**
- **System Settings:** **view** — Administrator, Quality Manager, Regulatory Manager, Authorised Person, Auditor;
  **save changes** — **Administrator only**. Changes are logged.
- **Release Certification Statements:** **view** — Administrator, Quality Manager, Auditor; **edit** —
  **Administrator only**. Changes are logged: the **Change History** box at the bottom of the page lists every
  change, newest first, with who made it, when, and the old and new wording (before the first change it says so).

**How to use.** *Settings → System Settings* to review configuration; an Administrator makes and saves changes,
which are recorded in the settings audit log. The page covers the organisation's name, address and logo; display
preferences; the **warning periods** that decide what the dashboards show as due soon (licence and certificate
expiry, maintenance, training); default resolution times; password expiry, password history and idle time-out;
the **adverse-event reporting deadlines** (calendar days after Day 0 for serious and for fatal or
life-threatening cases; defaults 15 and 7); the e-mail (SMTP) server used for account confirmation, password
resets and assignment e-mails; and retention periods.
**E-mail.** The SMTP password is stored encrypted and never shown (after restoring a database without its
data-protection keys, enter it again). **Site Web Address** is the address people use to open MintQMS; e-mails
link to records with it. **Send test e-mail to me** sends a message with the saved settings to the
Administrator's own address and reports the result (logged). **Send Assignment E-mails** (off by default; needs
the SMTP host and From address) e-mails a person when a task is assigned to them (§2.10). The **E-mail outbox**
line shows how many e-mails are waiting, sent and failed, and the last problem; a message that cannot be sent is
retried after 1, 5, 15, 60 and 240 minutes, then marked failed.
**Security Policy → Enforce Four-Eyes Rule** (on by default, also after an upgrade) applies the four-eyes rule
of §2.9. Turning it off lets one person do and approve the same work; the page then shows a GMP warning, and the
change is logged like every other setting. After an upgrade from an earlier version, a record already half-way
through may need a different person for its next acceptance or approval.
**Security Policy → Enforce Four-Eyes Rule in Pharmacovigilance** (on by default, also after an upgrade) does the
same for adverse-event approval, signal decisions and PSUR submission (§2.9), independently of the general switch:
a site whose pharmacovigilance function is one person can turn it off there (the page then shows a GVP warning)
while Quality keeps the rule. Logged like every other setting.
**Display Preferences → Site Time Zone** sets the time zone in which every date/time is shown — screens, audit
trails, exports and watermarks — and the "today" used for due and overdue flags; stored time-stamps are not
changed. Choose your site's own time zone from the full world list (a new installation starts on UTC; an
existing installation keeps the zone it was using). Release-certification statement
templates are maintained under *Settings → Release Certification Statements*.

**Display Preferences → Site Language** sets the language every screen is shown in, for every user, including
the sign-in page (English, Spanish or Portuguese (Brazil) — whichever are installed on the server, see
DEPLOYMENT.md). **Let Users Choose Their Language** is off by default: everyone then sees the site language, so
there is one configuration to validate and your procedures, training material and screenshots match the
screens. Turn it on only if users need different languages (for example an English-speaking auditor at a
Spanish-speaking site); each user then gets a language menu, and every language in use should be covered by
your validation. Both settings are Administrator-only and logged like all others. **The language never changes
stored records:** states and choices are stored as codes, audit-trail entries and signature meanings are
recorded in English, and free text is kept exactly as typed — your procedures should say which language
records are written in. **Documents the system produces are written in the site language at the moment they
are produced**, whatever language a user has chosen for their own screens: exports (detail PDF and CSV, Excel
registers and reports, the CIOMS form), the text stamped on downloaded files, and issued certificates and
attendance lists. Exports are dated copies (each one is logged in the audit trail; the record in the system
stays the master). Issued certificates and attendance lists are stored once as issued and never change
afterwards — see *Release certificates* (§6.3) and *Training* (§8.2). With the site language English, exports are
exactly as in earlier versions. **Dates on screens follow the site language** ("09 nov. 2026", "lunes, 9 de noviembre
de 2026"); numbers keep the server's format, and dates written into records, exports and PDFs keep the server's
format too.

---

### 11.3 Login History

**Purpose & intent.** A read-only record of sign-in activity, separate from the functional audit trails.

**Who can do what.** View access: Administrator, Quality Manager, Regulatory Manager, Auditor.

**How to use.** *Settings → Login History* to review who signed in and when — useful for security oversight
and inspections.

---

### 11.4 Data Disposal

**Purpose & intent.** The Data Disposal module manages **end-of-retention disposal** of records. When a record is
finalised it is stamped with a retain-until date (based on a configurable retention period for its type). After
that date it becomes eligible for disposal here. Disposal does not erase data — it is a controlled **soft
delete** (the record is retained but removed from active views), and every action is permanently logged. It is
found under **Settings → Data Disposal**, alongside the other administrative functions.

This module is **not** a record lifecycle — it is a set of controlled actions performed on records from across
**eleven** modules (CAPA, Deviation, Change, Complaint, Risk, Audit, Maintenance, Training, Document, Regulatory
Intelligence, Licences & Certifications).

**Who can do what** (Read-Only views only):

| Action | What it does | Who | Signed? |
|---|---|---|---|
| View register / audit log / export | See records eligible for disposal and the disposal history | Admin, Quality Manager, Regulatory Manager | — |
| **Set Hold** | Place a retention hold (with reason) to extend retention | Admin, Quality Manager, Regulatory Manager | — |
| **Remove Hold** | Remove a hold; starts a cool-down period before disposal | **Administrator** | **Yes** |
| **Dispose** | Soft-delete the selected eligible records | **Administrator** | **Yes** |

**Step-by-step walkthrough.**
1. **Review eligible records.** *Settings → Data Disposal* lists records past their retain-until date. Records
   under a retention hold or in a cool-down period are shown but cannot yet be disposed.
2. **Apply a hold if needed.** To keep a record longer, **Set Hold** with a documented reason. To later release
   it, **Remove Hold** — this requires your electronic signature and starts a cool-down period before the record
   becomes disposable.
3. **Dispose.** Select the eligible records and choose **Dispose Selected**. Confirm in the dialog, **enter your
   electronic signature (email + password)** and tick the authorisation box. The selected records are
   soft-deleted; any with an active hold are skipped. The disposal — and who signed it — is recorded in the
   disposal audit log.

**Handling exceptions.** Disposal is final-but-recoverable: because it is a soft delete, records can be restored
with direct database access if ever required. Records with active holds or cool-downs are automatically skipped.

**Notes.** Disposal and hold-removal are **Administrator-only** and both require an **electronic signature**;
setting a hold is open to Admin/Quality Manager/Regulatory Manager. The retention periods that drive eligibility
are configured in **Settings → System Settings**.

---

### 11.5 Setting up a new installation

After MintQMS has been installed ([DEPLOYMENT.md](../DEPLOYMENT.md)), an Administrator completes these steps
before anyone else uses it:

1. **Sign in** as `admin@trial.local` with the password chosen at installation. You are asked to set a new
   password immediately.
2. **System Settings** (*Settings → System Settings*): enter the organisation name, address and logo; set the
   site time zone; enter the e-mail (SMTP) server and sender address; review password expiry,
   idle time-out, warning periods, default resolution times and retention periods against your procedures.
3. **Release Certification Statements** (*Settings → Release Certification Statements*): review the wording used
   on batch-release certificates. The statements are stored text, supplied in English: if your site language is
   not English, replace them with your approved wording in that language (have it reviewed by a native-speaking
   regulatory professional), because the statement is printed exactly as stored on every certificate issued.
4. **Users and roles** (*Settings → Users*): create a personal account for each person (§11.1) and give each the
   roles they need (§3). Create a personal Administrator account for yourself and keep `admin@trial.local` for
   emergencies only.
5. **Reference data** (*Reference Data*): enter your products, materials, processes, assets, services and
   customers, so quality records can be linked to them (§9).
6. **Check** that a test user can sign in, that a password-reset e-mail arrives, and that a test document
   approval produces a signed PDF. *Settings → Document Signing Certificate* should say the certificate is in
   place; if it is missing, has the wrong password or has expired, the Administrator sees a red bar on Home
   (yellow from 60 days before it expires) and PDF documents cannot be approved until it is fixed (setup guide,
   section 3.4).

---

## 12. Appendices

### Appendix A — Design notes

Points of behaviour that are deliberate and worth knowing when you write procedures or validate MintQMS.

| Topic | Behaviour |
|---|---|
| Independent approval (four-eyes rule) | Enforced on the signed steps listed in §2.9 while *Enforce Four-Eyes Rule* is on (the default). The person who raised a record may approve it when someone else signed its acceptance. Pharmacovigilance follows its own switch. Batch Release (Authorised Person only), Regulatory Intelligence, Licences & Certifications and Training are not covered by this rule: there, enforce independence through role assignment and review. |
| Task assignment | Information for accountability, never a permission: it does not change who may sign. The roles offered for each step come from the same rules file as the four-eyes rule (`Resources/Workflow/workflow-rules.json`, built into the program), which the automated tests check against the real role checks. |
| Regulatory modules (PV, Regulatory Intelligence, Licences & Certifications) | Most roles can view these records; workflow actions are limited to the Regulatory Manager and Regulatory User (Quality Manager also in signal reviews and periodic reports). |
| Supplier approval | Approve, Qualify, Suspend and Cancel are limited to the Quality Manager and Authorised Person. |
| Data disposal | Viewing and setting holds: Administrator, Quality Manager, Regulatory Manager. Removing a hold and disposing: Administrator only, with an electronic signature. |
| Users and roles | Creating users and changing roles is Administrator-only; other senior roles can view. |
| The Administrator | A technical role: it does no GMP work in any module (enforced on the server for a person who holds only the Administrator role). It deletes records, re-opens closed records and disposes of data only at the Quality Manager's written request. |
| Older status values | A few status values (e.g. CAPA "Assessment"/"Accepted", Change "Accepted") exist only on records created before the current workflows. They are kept so those records still display, and are not part of the workflows described in this guide. |

### Appendix B — State-transition reference

The exact states and permitted moves per module. Where a formal state machine exists (Batch Release,
Pharmacovigilance, Regulatory Intelligence, Licences & Certifications, Documents), this is taken from that
definition and is authoritative for testing.

**Deviations:** Identification → Evaluation → Pending Acceptance → Accepted → Resolution → Approved.
Returns: Evaluation→Identification; Pending Acceptance→Evaluation; Accepted→Evaluation; Resolution→Accepted.
Admin re-open: Approved→Resolution.

**Complaints:** Received → Evaluation → Pending Acceptance → Accepted → Resolution → Closed.
Admin re-open: Closed→Resolution.

**CAPA:** Determination → Pending Assessment → Implementation → Pending Approval → Approved.
Returns: to Determination or Implementation. Admin re-open: Approved→Implementation.

**Change Control:** Proposal → Assessment → Pending Assessment → Implementation → Pending Approval → Approved.
Returns: Pending Assessment→Proposal; Pending Approval→Implementation; Implementation→Proposal. Admin re-open:
Approved→Implementation.

**Audits:** Scheduled → In Progress → Report Draft → Under Review → Approved → Closed.
Returns: Under Review→Report Draft; Approved→Under Review. Admin re-open: Closed→Approved.

**Risk:** Identification → Pending Assessment → Mitigation → Pending Review → Closed.
Returns: Pending Assessment→Identification; Pending Review→Mitigation. Admin re-open: Closed→Mitigation.

**Suppliers:** Pending → Under Assessment → Approved → Qualified. Pending → Pending Suspension / Pending
Cancellation (when the assessment recommends it); Suspend: Approved, Qualified or Pending Suspension→Suspended;
Cancel: Approved, Qualified or Pending Cancellation→Cancelled; Return to assessment: Under Assessment, Pending
Suspension or Pending Cancellation→Pending; Reactivate: Suspended→Pending; Start New Review: Approved, Qualified,
Suspended or Cancelled→Pending; Rejected.

**Maintenance:** Scheduled → In Progress → Completed → Reviewed; plus Suspended (from Scheduled, In Progress or
Completed). Send-backs to Scheduled / In Progress / Completed; Admin re-open: Reviewed→Completed. Older records
may show *Approved* (re-open: →Completed) or *Overdue* (behaves as Scheduled).

**Batch Release (state machine):** Draft → Under Review → Pending AP Decision → Certified → Released; terminal
Closed, Cancelled. From **Pending AP Decision**: → On Hold, → Certified, → Rejected, → Under Review. On Hold ↔
Under Review/Draft; Rejected → Under Review (AP override).

**Pharmacovigilance — Adverse Events (state machine):** Draft → Under Medical Review → Pending Approval →
Approved → Closed; Voided. Send-back to a prior stage; Reject from Pending Approval.

**PV Signal Review:** Open → Under Review → {Confirmed | Refuted} → Closed.

**PV Periodic Reports (PSUR):** In Preparation → Under Review → Submitted → Accepted.

**Regulatory Intelligence (state machine — full permitted moves):**
Strategy↔Preparation; Preparation→Submitted; Submitted→{Preparation, Under Review, Withdrawn};
Under Review→{Clock Stop, Approved, Conditions Active, Rejected, Withdrawn}; Clock Stop→Under Review;
Approved→{Variation Required, Renewal Due, Withdrawn, Suspended}; Conditions Active→{Approved, Withdrawn,
Suspended}; Variation Required→{Under Review, Approved}; Renewal Due→{Submitted, Withdrawn};
Suspended→{Under Review, Withdrawn}.

**Licences & Certifications (state machine — full permitted moves):**
Draft→{Applied, Not Applicable}; Applied→{Draft, Under Assessment, Withdrawn};
Under Assessment→{Applied, Issued/Active, Suspended, Withdrawn};
Issued/Active→{Renewal Due, Expired, Variation Required, Suspended, Withdrawn};
Variation Required→{Under Assessment, Issued/Active}; Renewal Due→{Applied, Expired, Suspended};
Expired→Applied; Suspended→Applied; Withdrawn→Draft; Not Applicable→Draft.

**Documents (state machine):** Draft → Under Review → Approved → Effective; plus Rejected and Obsolete.
Approved→Effective is automatic on training completion, or manual via Issue (QM/AP). When a new version becomes
Effective, the previous one goes Effective→Obsolete. Effective→new draft version (periodic review / new version).
Approved/Effective→Obsolete (QM/AP). Withdrawn document (latest approved version Obsolete, nothing of its number in
progress or in force)→new draft version by Reinstate (QM/AP, reason, signed).

**Reference data (Products, Materials, Processes, Assets, Services, Customers):** Draft → Under Review → Approved
→ Obsolete. Send back: Under Review→Draft.

**Disposal / Reports / Dashboards / Administration:** no record state machine (action sets / read-only views).

### Appendix C — Glossary

| Term | Meaning |
|---|---|
| **State / status** | A defined stage in a record's lifecycle (e.g. Draft, Approved, Closed). |
| **Transition** | A permitted move from one state to the next (e.g. "Submit for approval"). |
| **Electronic signature** | Re-entering your own login email and password to sign an action; binds signer, meaning and time. |
| **Soft delete** | "Deleting" hides a record from active views but retains it, so the history is preserved. |
| **Immutable / locked** | A finalised record whose content cannot be silently changed; it moves only via signed workflow actions. |
| **Audit trail** | The permanent, tamper-resistant history of every action on a record (who, what, when, what changed). |
| **Retain-until date** | The date a finalised record becomes eligible for disposal, set from a configurable retention period. |
| **Retention hold** | An extension that keeps a record beyond its retain-until date. |
| **Watermark** | Status/identity markings automatically stamped on controlled files when downloaded. |
| **Authorised Person (AP)** | The legally defined role that certifies batch release (PIC/S Annex 16). |
| **CAPA** | Corrective & Preventive Action. |
| **Deviation** | A departure from an approved process, procedure or specification. |
| **PSUR / PBRER** | Periodic safety report submitted to regulators. |
| **CIOMS** | An internationally recognised adverse-event reporting form. |
| **Separation of duties (SoD)** | Splitting a process so that key approvals are made by someone other than the preparer. |
| **Four-eyes rule** | MintQMS's enforced form of SoD: a review, acceptance, approval or closure must be signed by someone who did not do the work being reviewed (§2.9). |
| **Task assignment** | Naming the person responsible for a step of a record — the step it is at now, or planned for a later step; information for accountability, not a lock (§2.10). |
| **Read-Only** | A view-only access level; cannot create or change anything. |

---

*End of guide. This document is generated from a code-level review of MintQMS and reflects the application's
behaviour at the time of writing; verify against the running system during validation.*
