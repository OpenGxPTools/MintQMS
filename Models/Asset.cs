/*
This file is part of the OpenQMS.net project (https://github.com/C-realize/OpenQMS).
Copyright (C) 2022-2025  C-realize IT Services SRL (https://www.c-realize.com)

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

using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;

namespace OpenQMS.Models
{
    public class Asset
    {
        public Asset()
        {
            this.Changes = new HashSet<Change>();
        }

        public int Id { get; set; }
        [Display(Name = "ID")]
        public string AssetId { get; set; }
        public string? GeneratedFrom { get; set; }
        [Display(Name = "Name")]
        public string Name { get; set; }
        [Display(Name = "Description")]
        public string Description { get; set; }
        [Display(Name = "Version")]
        public decimal Version { get; set; }
        [Display(Name = "Edited By")]
        public string? EditedBy { get; set; }
        [Display(Name = "Edited On")]
        public DateTime EditedOn { get; set; }
        [Display(Name = "Approved By")]
        public string? ApprovedBy { get; set; }
        [Display(Name = "Approved On")]
        public DateTime? ApprovedOn { get; set; }
        /// <summary>Who submitted the record for review (the four-eyes rule keeps them out of its approval).</summary>
        public string? SubmittedBy { get; set; }
        public DateTime? SubmittedOn { get; set; }
        public bool IsLocked { get; set; }
        public bool IsDeleted { get; set; } = false;
        public string? DeletedBy { get; set; }
        public DateTime? DeletedOn { get; set; }
        public string? ExportFilePath { get; set; }
        public int? ProcessId { get; set; }
        [ForeignKey("ProcessId")]
        public virtual Process? Process { get; set; }
        public virtual ICollection<AssetProcess>? LinkedProcesses { get; set; }
        public virtual ICollection<Change>? Changes { get; set; }
        public virtual ICollection<Deviation>? Deviations { get; set; }
        public virtual ICollection<Capa>? Capas { get; set; }
        public virtual ICollection<AssetDocument>? Documents { get; set; }
        public virtual ICollection<AssetLinkedDocument>? RelatedDocuments { get; set; }
        [Display(Name = "Status")]
        public AssetStatus Status { get; set; }
        public AssetCategory? Category { get; set; }

        public enum AssetStatus
        {
            Draft,
            Approved,
            Obsolete,
            [Display(Name = "Under Review")]
            UnderReview
        }

        public enum AssetCategory
        {
            [Display(Name = "Manufacturing Equipment")]
            ManufacturingEquipment,
            [Display(Name = "Packaging Equipment")]
            PackagingEquipment,
            [Display(Name = "Laboratory Equipment")]
            LaboratoryEquipment,
            [Display(Name = "Measuring & Monitoring Equipment")]
            MeasuringMonitoringEquipment,
            [Display(Name = "Utilities / Plant Systems")]
            UtilitiesPlantSystems,
            [Display(Name = "Facility / Infrastructure")]
            FacilityInfrastructure,
            [Display(Name = "Computerised System / Software")]
            ComputerisedSystemSoftware,
            [Display(Name = "IT Hardware")]
            ITHardware,
            [Display(Name = "Sterilisation Equipment")]
            SterilisationEquipment,
            [Display(Name = "Cleaning Equipment")]
            CleaningEquipment,
            [Display(Name = "Storage Equipment")]
            StorageEquipment,
            [Display(Name = "Environmental Monitoring Equipment")]
            EnvironmentalMonitoringEquipment,
            [Display(Name = "Material Handling Equipment")]
            MaterialHandlingEquipment,
            [Display(Name = "Safety Equipment")]
            SafetyEquipment,
            [Display(Name = "Tooling / Fixtures")]
            ToolingFixtures,
            [Display(Name = "Test / Inspection Equipment")]
            TestInspectionEquipment
        }
    }
}
