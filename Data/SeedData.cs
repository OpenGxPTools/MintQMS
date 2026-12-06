/*
This file is part of the OpenQMS.net project (https://github.com/C-realize/OpenQMS).
Copyright (C) 2022-2024  C-realize IT Services SRL (https://www.c-realize.com)

This program is offered under a commercial and under the AGPL license.
For commercial licensing, contact us at https://www.c-realize.com/contact.  For AGPL licensing, see below.

AGPL:
This program is free software: you can redistribute it and/or modify
it under the terms of the GNU Affero General Public License as published by
the Free Software Foundation, either version 3 of the License, or
(at your option) any later version.

This program is distributed in the hope that it will be useful,
but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
GNU Affero General Public License for more details.

You should have received a copy of the GNU Affero General Public License
along with this program.  If not, see http://www.gnu.org/licenses/.
*/

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OpenQMS.Authorization;
using OpenQMS.Models;

namespace OpenQMS.Data
{
    public class SeedData
    {
        public static async Task Initialize(IServiceProvider serviceProvider, string adminPw = "")
        {
            using (var context = new ApplicationDbContext(
                serviceProvider.GetRequiredService<DbContextOptions<ApplicationDbContext>>()))
            {
                var roleManager = serviceProvider.GetService<RoleManager<AppRole>>();

                // Canonical role definitions: what each role does in MintQMS and what it cannot do (plain words,
                // checked against the code; the same text is in the user guide's role table). On every
                // startup each missing role is created, and each existing role whose
                // description has drifted is reconciled to the canonical text below —
                // so the Roles page always shows the text below.
                var roleDefinitions = new (string Name, string Description)[]
                {
                    (Constants.AdministratorsRole,
                        "Technical system role: manages users, their roles and system settings, and can read every module. Does no GMP work: does not create, edit, submit, send back, accept, approve, reject, close or certify records, author documents, or run trainings. Only at the Quality Manager's written request: deletes records, re-opens closed records and disposes of data."),
                    (Constants.QualityManagerRole,
                        "Senior quality approver. Raises, progresses and approves or closes quality records (deviations, complaints, CAPAs, changes, risks, audits, maintenance, suppliers, reference data); approves documents and issues or obsoletes them; approves training-requirement changes and confirms trainings; prepares batch releases for the Authorised Person; takes part in pharmacovigilance signal reviews and periodic reports. Cannot delete records."),
                    (Constants.QualityUserRole,
                        "Quality staff. Raises and progresses quality records (deviations, complaints, CAPAs, changes, risks, maintenance work, suppliers, reference data), raises audits and prepares batch releases. Cannot approve, accept or close quality records."),
                    (Constants.RegulatoryManagerRole,
                        "Senior regulatory role. Manages regulatory intelligence, licences and certifications (including issuing, suspending and withdrawing them) and pharmacovigilance (adverse events, literature, signals, periodic reports), including approving adverse-event cases; manages training records; raises risks. Views quality records and suppliers; no access to maintenance."),
                    (Constants.RegulatoryUserRole,
                        "Regulatory and pharmacovigilance staff. Works on regulatory intelligence and pharmacovigilance records (adverse events, literature, signals, periodic reports), including approving adverse-event cases; raises risks. Views licences and certifications but cannot issue, suspend or withdraw them. Views quality records and suppliers; no access to maintenance."),
                    (Constants.AuthorisedPersonRole,
                        "The person legally responsible for certifying batches for release under the applicable GMP rules (called, for example, Authorised Person or Qualified Person, depending on the country). The only role that certifies or rejects batches and issues release certificates. Also a senior quality approver with the same approval rights as a Quality Manager for quality records (except approving audits), documents, suppliers, reference data and training."),
                    (Constants.AuditorRole,
                        "Plans and conducts audits up to Under Review, and raises and edits CAPAs and risks from findings. Views quality, regulatory and training records, reports and settings. Cannot approve or close audits or any other record."),
                    (Constants.TrainerRole,
                        "Manages training: creates and assigns trainings, verifies competency, prepares training requirements and proposed trainings, asks for retraining, and uses the Training Matrix. A Quality Manager or Authorised Person approves requirement changes and confirms trainings. Takes no approval steps on other records."),
                    (Constants.ReadOnlyRole,
                        "Views registers, dashboards and records in the modules it can open. Cannot create, change, submit, upload, approve or delete anything."),
                    (Constants.OperationsUserRole,
                        "Operations and shop-floor staff. Raises deviations, complaints, CAPAs and changes; performs and records maintenance work; enters draft batch-release records; manages supplier details. Cannot approve anything, or move deviations, complaints, CAPAs, changes or batch releases forward. No access to regulatory modules, risks, audits, reports or settings."),
                    (Constants.CommercialUserRole,
                        "Commercial and customer-facing staff. Raises deviations, complaints, CAPAs and changes, and manages supplier details. Cannot approve or advance any workflow. No access to batch release, maintenance, regulatory modules, risks, audits, reports or settings."),
                };

                foreach (var (name, description) in roleDefinitions)
                {
                    var role = await roleManager!.FindByNameAsync(name);
                    if (role == null)
                    {
                        await roleManager.CreateAsync(new AppRole { Name = name, Description = description });
                    }
                    else if (role.Description != description)
                    {
                        // Reconcile drifted description to the canonical text.
                        role.Description = description;
                        await roleManager.UpdateAsync(role);
                    }
                }

                // Ensure the system admin user exists — created only if absent and a password is provided
                var userManager = serviceProvider.GetService<UserManager<AppUser>>();
                if (userManager != null && !string.IsNullOrEmpty(adminPw))
                {
                    const string adminEmail = "admin@trial.local";
                    if (await userManager.FindByEmailAsync(adminEmail) == null)
                    {
                        var adminUser = new AppUser
                        {
                            UserName = adminEmail,
                            Email = adminEmail,
                            EmailConfirmed = true,
                            // FirstName/LastName are NOT NULL — omitting them crashes the
                            // first-boot seed (SQLite NOT NULL constraint on AspNetUsers).
                            FirstName = "System",
                            LastName = "Administrator"
                        };
                        var result = await userManager.CreateAsync(adminUser, adminPw);
                        if (result.Succeeded)
                            await userManager.AddToRoleAsync(adminUser, Constants.AdministratorsRole);
                    }
                }

                SeedDB(context, "");
            }
        }

        public static void SeedDB(ApplicationDbContext context, string adminID)
        {
            // Seed RegIntel reference data unconditionally (has its own guard)
            RISeedData.Seed(context);

            // Seed LicCert reference data unconditionally (has its own guard)
            LCSeedData.Seed(context);

            if (context.AppDocument.Any())
            {
                return;   // DB has been seeded
            }

            context.SaveChanges();
        }
    }
}
