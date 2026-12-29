using System;
using System.Collections.Generic;
using System.Linq;
using BeaverLibrary.Api;
using Timberborn.BaseComponentSystem;
using Timberborn.Beavers;
using Timberborn.Buildings;
using Timberborn.Characters;
using Timberborn.CoreUI;
using Timberborn.Debugging;
using Timberborn.EnterableSystem;
using Timberborn.EntityPanelSystem;
using Timberborn.EntitySystem;
using Timberborn.GoodConsumingBuildingSystem;
using Timberborn.Goods;
using Timberborn.InventorySystem;
using Timberborn.Localization;
using Timberborn.TemplateSystem;
using Timberborn.WorkSystem;
using Timberborn.Workshops;
namespace BeaverLibrary
{
    // Game-side adapter for KnowledgeStats.Live. Every value is read on demand on the main thread; nothing is cached or patched.
    internal sealed class KnowledgeLive : IKnowledgeLive
    {
        private readonly KnowledgeService _service;
        internal KnowledgeLive(KnowledgeService service) { _service = service; }
        private static BL_WingAttachment[] Schools() =>
            SchoolRuntime.All.Where(b => b.IsSchool).OrderBy(b => KnowledgeService.Id(b), StringComparer.Ordinal).ToArray();
        public int StudyingNow => _service.BeaversInLibraries;
        public int LibrarySeatsUsed => _service.BeaversInLibraries;
        // shortcut: library seat capacity not read, no verified capacity member in code/src. Upgrade when one is confirmed.
        public int LibrarySeatsTotal => 0;
        public int SchoolCount => Schools().Length;
        public int KitsInSchoolNow => Schools().Sum(b => b.KidCount.Inside);
        public int MaxSchoolDays => SchoolMath.ScaledDays(6, _service.ChildhoodDays);
        public KnowledgeSchool GetSchool(int index)
        {
            var b = Schools()[index];
            var name = b.GetComponent<LabeledEntity>()?.DisplayName;
            var template = b.GetComponent<TemplateSpec>()?.TemplateName ?? "";
            var mechanical = b.GetComponent<Timberborn.MechanicalSystem.MechanicalBuilding>();
            bool? powered = mechanical == null ? (bool?)null : mechanical.ActiveAndPowered;
            if (b.External)
            {
                // Partner schools have no stock, workplace or wing count of their own; their seats follow the teachers present.
                var spec = b.PartnerSpec;
                return new KnowledgeSchool(string.IsNullOrEmpty(name) ? _service.JobNames.Get(template) : name, template, b.KidCount.Inside,
                    PartnerSchoolMath.KitCapacity(spec.KitSeats, spec.KitsPerTeacher, b.TeachersPresent), b.TeachersPresent, 0,
                    b.GroundWings, b.UpperWings, 0, powered);
            }
            // shortcut: TeachersPresent counts assigned workers, not the teacher filter used in SchoolRuntime.Refresh. Upgrade if the two must match.
            int present = b.GetComponent<Workplace>()?.AssignedWorkers.Count() ?? 0;
            int books = b.Stock?.UnreservedAmountInStock(b.StudyGoodId) ?? 0;
            return new KnowledgeSchool(string.IsNullOrEmpty(name) ? _service.JobNames.Get(template) : name, template, b.KidCount.Inside,
                b.Kits, present, b.Teachers, b.GroundWings, b.UpperWings, books, powered);
        }
        public int GetKitSchoolDays(int days)
        {
            int count = 0;
            foreach (var beaver in _service.Beavers)
                if (beaver.Valid && beaver.GetComponent<Child>() != null && beaver.GetComponent<Character>()?.Alive == true
                    && beaver.Data.SchoolDays == days) ++count;
            return count;
        }
        public string GetDisplayName(string jobTemplateName)
        {
            return _service.JobNames.Get(jobTemplateName);
        }
    }
}
