using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
// Optional installed-game compatibility check. Reads metadata in place; never loads or copies game assemblies.
static class HookContracts
{
    internal static void Verify(string directory, string modAssembly)
    {
        int checks = 0;
        VerifyIronTeeth(directory); checks += 9;
        void Type(string assembly, string type, string[] methods, string[] fields = null)
        {
            using var stream = File.OpenRead(Path.Combine(directory, assembly + ".dll"));
            using var pe = new PEReader(stream);
            var metadata = pe.GetMetadataReader();
            var types = metadata.TypeDefinitions.Select(metadata.GetTypeDefinition)
                .Where(t => metadata.GetString(t.Namespace) + "." + metadata.GetString(t.Name) == type).ToArray();
            if (types.Length != 1) throw new Exception("Missing hook type: " + type);
            var methodNames = types[0].GetMethods().Select(h => metadata.GetString(metadata.GetMethodDefinition(h).Name)).ToArray();
            foreach (string method in methods)
            {
                if (!methodNames.Contains(method)) throw new Exception("Missing hook method: " + type + "." + method);
                ++checks;
            }
            var fieldNames = types[0].GetFields().Select(h => metadata.GetString(metadata.GetFieldDefinition(h).Name)).ToArray();
            foreach (string field in fields ?? Array.Empty<string>())
            {
                if (!fieldNames.Contains(field)) throw new Exception("Missing hook field: " + type + "." + field);
                ++checks;
            }
            if (type == "Timberborn.Beavers.BeaverFactory")
            {
                var method = types[0].GetMethods().Select(metadata.GetMethodDefinition).Single(m => metadata.GetString(m.Name) == "CreateAdultFromChild");
                var signature = metadata.GetBlobReader(method.Signature); signature.ReadSignatureHeader();
                if (signature.ReadCompressedInteger() != 1 || signature.ReadSignatureTypeCode() != SignatureTypeCode.Void)
                    throw new Exception("CreateAdultFromChild no longer has a one-argument void signature");
                ++checks;
            }
        }
        Type("Timberborn.Beavers", "Timberborn.Beavers.BeaverFactory", new[] { "CreateAdultFromChild" });
        Type("Timberborn.GameStartup", "Timberborn.GameStartup.StartingBeaversInitializer", new[] { "Initialize" });
        Type("Timberborn.EntitySystem", "Timberborn.EntitySystem.EntityService", new[] { "Instantiate" });
        Type("Timberborn.EntitySystem", "Timberborn.EntitySystem.EntityComponent", new[] { "get_EntityId" });
        Type("Timberborn.WorkSystem", "Timberborn.WorkSystem.Worker", new[] { "get_Employed", "get_Workplace" });
        Type("Timberborn.WorkSystem", "Timberborn.WorkSystem.WorkerWorkingHours", new[] { "Awake", "get_AreWorkingHours" }, new[] { "_ignoreWorkingHours" });
        Type("Timberborn.WorkSystem", "Timberborn.WorkSystem.WorkerRootBehavior", new[] { "Decide" }, new[] { "_workerWorkingHours", "_workRefuser", "_communityServiceBehavior" });
        Type("Timberborn.WorkSystem", "Timberborn.WorkSystem.WorkRefuser", new[] { "get_RefusesWork" });
        Type("Timberborn.BehaviorSystem", "Timberborn.BehaviorSystem.Decision", new[] { "ReleaseNow" });
        Type("Timberborn.WorkSystem", "Timberborn.WorkSystem.Workplace", new[] { "get_AssignedWorkers" });
        Type("Timberborn.WorkSystem", "Timberborn.WorkSystem.WorkingHoursManager", new[] { "get_EndHours" });
        Type("Timberborn.Workshops", "Timberborn.Workshops.Manufactory", new[] { "get_CurrentRecipe" });
        Type("Timberborn.Workshops", "Timberborn.Workshops.RecipeSpec", new[] { "get_CycleDurationInHours", "get_Products" });
        Type("Timberborn.Goods", "Timberborn.Goods.GoodAmountSpec", new[] { "get_Id", "get_Amount" });
        Signature(directory, "Timberborn.BonusSystem", "Timberborn.BonusSystem.BonusManager", "AddBonus", "Void", "String", "Single");
        Signature(directory, "Timberborn.BonusSystem", "Timberborn.BonusSystem.BonusManager", "RemoveBonus", "Void", "String", "Single");
        Signature(directory, "Timberborn.WorkSystem", "Timberborn.WorkSystem.WorkerWorkingHours", "get_AreWorkingHours", "Boolean");
        Signature(directory, "Timberborn.WorkSystem", "Timberborn.WorkSystem.WorkerRootBehavior", "Decide", "Timberborn.BehaviorSystem.Decision", "Timberborn.BehaviorSystem.BehaviorAgent");
        Signature(directory, "Timberborn.Workshops", "Timberborn.Workshops.Manufactory", "get_CurrentRecipe", "Timberborn.Workshops.RecipeSpec");
        Signature(directory, "Timberborn.Workshops", "Timberborn.Workshops.RecipeSpec", "get_CycleDurationInHours", "Single");
        Signature(directory, "Timberborn.Workshops", "Timberborn.Workshops.RecipeSpec", "get_Products", "System.Collections.Immutable.ImmutableArray`1<Timberborn.Goods.GoodAmountSpec>");
        checks += 7;
        Signature(directory, "Timberborn.Carrying", "Timberborn.Carrying.GoodCarrierSpec", "get_BaseLiftingCapacity", "Int32");
        Signature(directory, "Timberborn.NeedApplication", "Timberborn.NeedApplication.WorkshopRandomNeedApplier", "TryApplyRandomNeedToWorker", "Void", "Timberborn.WorkSystem.Worker");
        Signature(directory, "Timberborn.NeedApplication", "Timberborn.NeedApplication.EffectProbabilityService", "GetEffectProbability", "Single", "Timberborn.NeedApplication.NeedApplierEffectSpec", "String");
        Signature(directory, "Timberborn.NeedApplication", "Timberborn.NeedApplication.NeedApplierEffectSpec", "get_NeedId", "String");
        Signature(directory, "Timberborn.GameFactionSystem", "Timberborn.GameFactionSystem.FactionNeedService", "GetBeaverOrBotNeedById", "Timberborn.NeedSpecs.NeedSpec", "String");
        Signature(directory, "Timberborn.BaseComponentSystem", "Timberborn.BaseComponentSystem.BaseComponent", "GetComponent", "!!0", genericArity: 1);
        Signature(directory, "Timberborn.BlueprintSystem", "Timberborn.BlueprintSystem.ComponentSpec", "HasSpec", "Boolean", genericArity: 1);
        Signature(directory, "Timberborn.EntityPanelSystem", "Timberborn.EntityPanelSystem.EntityPanel", "UpdateEntityBadge", "Void");
        Field(directory, "Timberborn.NeedApplication", "Timberborn.NeedApplication.EffectProbabilityService", "_factionNeedService", "Timberborn.GameFactionSystem.FactionNeedService");
        Field(directory, "Timberborn.EntityPanelSystem", "Timberborn.EntityPanelSystem.EntityPanel", "_shownEntity", "Timberborn.EntitySystem.EntityComponent");
        Field(directory, "Timberborn.EntityPanelSystem", "Timberborn.EntityPanelSystem.EntityPanel", "_entityNameText", "UnityEngine.UIElements.Label");
        Field(directory, "Timberborn.EntityPanelSystem", "Timberborn.EntityPanelSystem.EntityPanel", "_loc", "Timberborn.Localization.ILoc");
        Type("Timberborn.NeedApplication", "Timberborn.NeedApplication.InjurableNeedSpec", new[] { ".ctor" });
        checks += 12;
        Type("Timberborn.WorkSystem", "Timberborn.WorkSystem.Workplace", new[] { "add_WorkerAssigned", "remove_WorkerAssigned", "add_WorkerUnassigned", "remove_WorkerUnassigned" });
        Type("Timberborn.EnterableSystem", "Timberborn.EnterableSystem.Enterable", new[] { "add_EntererAdded", "remove_EntererAdded", "add_EntererRemoved", "remove_EntererRemoved" });
        Type("Timberborn.Buildings", "Timberborn.Buildings.PausableBuilding", new[] { "get_Paused" });
        Type("Timberborn.Workshops", "Timberborn.Workshops.LackOfResourcesStatus", Array.Empty<string>(), new[] { "_lackOfResourcesStatusToggle" });
        Type("Timberborn.Workshops", "Timberborn.Workshops.NoRecipeStatus", Array.Empty<string>(), new[] { "_noRecipeStatusToggle" });
        Type("Timberborn.WorkSystem", "Timberborn.WorkSystem.WorkingHoursManager", new[] { "get_AreWorkingHours", "get_WorkedPartOfDay" });
        Type("Timberborn.GoodConsumingBuildingSystem", "Timberborn.GoodConsumingBuildingSystem.GoodConsumingBuilding", new[] { "get_Inventory", "PostInitializeEntity" }, new[] { "_suppliesLeft" });
        Type("Timberborn.InventorySystem", "Timberborn.InventorySystem.Inventory", new[] { "UnreservedAmountInStock", "TakeConsumed", "add_InventoryStockChanged", "remove_InventoryStockChanged" });
        Type("Timberborn.Goods", "Timberborn.Goods.GoodAmount", new[] { ".ctor" });
        Type("Timberborn.EntitySystem", "Timberborn.EntitySystem.IPostInitializableEntity", new[] { "PostInitializeEntity" });
        Signature(directory, "Timberborn.InventorySystem", "Timberborn.InventorySystem.Inventory", "TakeConsumed", "Void", "Timberborn.Goods.GoodAmount");
        Signature(directory, "Timberborn.InventorySystem", "Timberborn.InventorySystem.Inventory", "UnreservedAmountInStock", "Int32", "String");
        Signature(directory, "Timberborn.InventorySystem", "Timberborn.InventorySystem.Inventory", "add_InventoryStockChanged", "Void", "System.EventHandler`1<Timberborn.InventorySystem.InventoryStockChangedEventArgs>");
        Signature(directory, "Timberborn.InventorySystem", "Timberborn.InventorySystem.Inventory", "remove_InventoryStockChanged", "Void", "System.EventHandler`1<Timberborn.InventorySystem.InventoryStockChangedEventArgs>");
        Signature(directory, "Timberborn.GoodConsumingBuildingSystem", "Timberborn.GoodConsumingBuildingSystem.GoodConsumingBuilding", "get_Inventory", "Timberborn.InventorySystem.Inventory");
        Signature(directory, "Timberborn.Goods", "Timberborn.Goods.GoodAmount", ".ctor", "Void", "String", "Int32");
        checks += 6;
        // Phase 5 additions: exact signatures for runtime hooks and event-driven school reads/writes.
        Signature(directory, "Timberborn.BlockSystem", "Timberborn.BlockSystem.BlockObject", "TransformCoordinates", "UnityEngine.Vector3Int", "UnityEngine.Vector3Int");
        foreach (string member in new[] { "get_IsFinished", "get_IsPreview" })
            Signature(directory, "Timberborn.BlockSystem", "Timberborn.BlockSystem.BlockObject", member, "Boolean");
        Signature(directory, "Timberborn.BlockSystem", "Timberborn.BlockSystem.BlockObject", "MarkAsFinished", "Void");
        Signature(directory, "Timberborn.WorkSystem", "Timberborn.WorkSystem.Workplace", "get_MaxWorkers", "Int32");
        Signature(directory, "Timberborn.WorkSystem", "Timberborn.WorkSystem.Workplace", "get_DesiredWorkers", "Int32");
        Signature(directory, "Timberborn.WorkSystem", "Timberborn.WorkSystem.Workplace", "DecreaseDesiredWorkers", "Void");
        Signature(directory, "Timberborn.EnterableSystem", "Timberborn.EnterableSystem.Enterable", "get_Capacity", "Int32");
        Signature(directory, "Timberborn.EnterableSystem", "Timberborn.EnterableSystem.Enterable", "get_EnterersInside", "System.Collections.Generic.IEnumerable`1<Timberborn.EnterableSystem.Enterer>");
        Signature(directory, "Timberborn.EnterableSystem", "Timberborn.EnterableSystem.Enterer", "get_CurrentBuilding", "Timberborn.EnterableSystem.Enterable");
        Signature(directory, "Timberborn.NeedSystem", "Timberborn.NeedSystem.NeedManager", "HasNeed", "Boolean", "String");
        Signature(directory, "Timberborn.NeedSystem", "Timberborn.NeedSystem.NeedManager", "EnableNeed", "Void", "String");
        Signature(directory, "Timberborn.NeedSystem", "Timberborn.NeedSystem.NeedManager", "DisableNeed", "Void", "String");
        Signature(directory, "Timberborn.Attractions", "Timberborn.Attractions.AttractionNeedBehavior", "ActionPosition", "System.Nullable`1<UnityEngine.Vector3>", "Timberborn.NeedSystem.NeedManager");
        Signature(directory, "Timberborn.Attractions", "Timberborn.Attractions.Attraction", "GetEfficiencyAdjustedEffects", "Void", "System.Collections.Generic.List`1<Timberborn.Effects.ContinuousEffect>");
        Signature(directory, "Timberborn.Effects", "Timberborn.Effects.ContinuousEffect", "get_NeedId", "String");
        Signature(directory, "Timberborn.GoodConsumingBuildingSystem", "Timberborn.GoodConsumingBuildingSystem.GoodConsumingBuilding", "Tick", "Void");
        Type("Timberborn.WorkSystem", "Timberborn.WorkSystem.WaitInsideIdlyWorkplaceBehavior", new[] { "Awake", "Decide" });
        checks += 17;
        Signature(directory, "Timberborn.WorkSystem", "Timberborn.WorkSystem.WaitInsideIdlyWorkplaceBehavior", "Decide", "Timberborn.BehaviorSystem.Decision", "Timberborn.BehaviorSystem.BehaviorAgent");
        ++checks;
        Signature(directory, "Timberborn.Buildings", "Timberborn.Buildings.PausableBuilding", "add_PausedChanged", "Void", "System.EventHandler");
        Signature(directory, "Timberborn.Buildings", "Timberborn.Buildings.PausableBuilding", "remove_PausedChanged", "Void", "System.EventHandler");
        checks += 2;
        if (modAssembly != null)
        {
            using var stream = File.OpenRead(modAssembly); using var pe = new PEReader(stream); var metadata = pe.GetMetadataReader();
            foreach (var reference in metadata.AssemblyReferences)
                if (metadata.GetString(metadata.GetAssemblyReference(reference).Name).StartsWith("ModSettings.", StringComparison.Ordinal))
                    throw new Exception("Main assembly must work without Mod Settings");
            foreach (var handle in metadata.MemberReferences)
            {
                string name = metadata.GetString(metadata.GetMemberReference(handle).Name);
                if (new[] { "set_WorkedPartOfDay", "set_EndHours" }.Contains(name))
                    throw new Exception("Mod must not mutate the global shift: " + name);
            }
            var api = metadata.TypeDefinitions.Select(metadata.GetTypeDefinition).Single(t => metadata.GetString(t.Namespace) == "BeaverLibrary.Api" && metadata.GetString(t.Name) == "IKnowledgeStats");
            if ((api.Attributes & System.Reflection.TypeAttributes.Interface) == 0 || (api.Attributes & System.Reflection.TypeAttributes.Public) == 0)
                throw new Exception("IKnowledgeStats must be a public interface in the main assembly");
            var apiMembers = api.GetMethods().Select(metadata.GetMethodDefinition).Select(m => metadata.GetString(m.Name)).ToArray();
            foreach (var name in new[] { "get_ApiVersion", "get_Revision", "get_SnapshotHour", "GetLevelBands", "GetStatCount", "get_JobCount", "GetJobTemplateName", "get_KeystoneCount", "GetKeystone", "GetDailyTotals" })
                if (!apiMembers.Contains(name)) throw new Exception("Missing public stats API member: " + name);
            checks += 3;
        }
        Console.WriteLine($"PASS: {checks} installed-game metadata contracts and gated gameplay assembly checks (no game execution)");
    }

    private static void Signature(string directory, string assembly, string type, string name, string result, params string[] arguments) =>
        Signature(directory, assembly, type, name, result, 0, arguments);
    private static void Signature(string directory, string assembly, string type, string name, string result, int genericArity, params string[] arguments)
    {
        using var stream = File.OpenRead(Path.Combine(directory, assembly + ".dll"));
        using var pe = new PEReader(stream); var metadata = pe.GetMetadataReader();
        var definition = metadata.TypeDefinitions.Select(metadata.GetTypeDefinition)
            .Single(t => metadata.GetString(t.Namespace) + "." + metadata.GetString(t.Name) == type);
        foreach (var method in definition.GetMethods().Select(metadata.GetMethodDefinition))
        {
            if (metadata.GetString(method.Name) != name) continue;
            var reader = metadata.GetBlobReader(method.Signature);
            var header = reader.ReadSignatureHeader();
            int arity = header.IsGeneric ? reader.ReadCompressedInteger() : 0;
            if (!header.IsInstance || arity != genericArity || reader.ReadCompressedInteger() != arguments.Length) continue;
            if (ReadType(metadata, ref reader) != result) continue;
            var parameters = new string[arguments.Length];
            for (int i = 0; i < parameters.Length; ++i) parameters[i] = ReadType(metadata, ref reader);
            if (parameters.SequenceEqual(arguments)) return;
        }
        throw new Exception("Changed hook signature: " + type + "." + name);
    }
    private static void VerifyIronTeeth(string directory)
    {
        Signature(directory, "Timberborn.Beavers", "Timberborn.Beavers.BeaverFactory", "CreateAdultFromChild", "Void", "Timberborn.Beavers.Child");
        Signature(directory, "Timberborn.Beavers", "Timberborn.Beavers.BeaverFactory", "CreateNewbornChild", "Void", "UnityEngine.Vector3", "Object");
        Signature(directory, "Timberborn.Characters", "Timberborn.Characters.Character", "get_FirstName", "String");
        Field(directory, "Timberborn.LifeSystem", "Timberborn.LifeSystem.LifeService", "_daysOfChildhood", "Int32");
        Calls(directory, "Timberborn.Reproduction", "Timberborn.Reproduction.BreedingPod", "FinishGrowthCycle", "Timberborn.Reproduction.NewbornSpawner", "SpawnChild");
        Calls(directory, "Timberborn.Reproduction", "Timberborn.Reproduction.NewbornSpawner", "SpawnChild", "Timberborn.Beavers.BeaverFactory", "CreateNewbornChild");
        Calls(directory, "Timberborn.Beavers", "Timberborn.Beavers.BeaverFactory", "CreateNewbornChild", "Timberborn.Beavers.BeaverFactory", "CreateChild");
        Calls(directory, "Timberborn.Beavers", "Timberborn.Beavers.BeaverFactory", "Load", "Timberborn.Beavers.ChildSpec", "<template>");
        // The factory creates Child through its own shared template; both factions use BeaverChild.blueprint.
        Calls(directory, "Timberborn.Beavers", "Timberborn.Beavers.Child", "GrowUp", "Timberborn.Beavers.BeaverFactory", "CreateAdultFromChild");
    }
    private static void Calls(string directory, string assembly, string type, string method, string targetType, string targetMethod)
    {
        using var pe = new PEReader(File.OpenRead(Path.Combine(directory, assembly + ".dll")));
        var md = pe.GetMetadataReader();
        var opcodes = typeof(System.Reflection.Emit.OpCodes).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.FieldType == typeof(System.Reflection.Emit.OpCode)).Select(f => (System.Reflection.Emit.OpCode)f.GetValue(null)).ToDictionary(o => unchecked((ushort)o.Value));
        string TypeName(EntityHandle handle)
        {
            if (handle.Kind == HandleKind.TypeReference) { var t = md.GetTypeReference((TypeReferenceHandle)handle); return md.GetString(t.Namespace) + "." + md.GetString(t.Name); }
            if (handle.Kind == HandleKind.TypeDefinition) { var t = md.GetTypeDefinition((TypeDefinitionHandle)handle); return md.GetString(t.Namespace) + "." + md.GetString(t.Name); }
            return "";
        }
        var definition = md.TypeDefinitions.Select(md.GetTypeDefinition).Single(t => md.GetString(t.Namespace) + "." + md.GetString(t.Name) == type);
        foreach (var m in definition.GetMethods().Select(md.GetMethodDefinition).Where(m => md.GetString(m.Name) == method && m.RelativeVirtualAddress != 0))
        {
            var il = pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes();
            for (int i = 0; i < il.Length;)
            {
                ushort code = il[i++]; if (code == 0xfe) code = (ushort)(0xfe00 | il[i++]);
                var op = opcodes[code];
                if (op.OperandType == System.Reflection.Emit.OperandType.InlineMethod)
                {
                    var h = System.Reflection.Metadata.Ecma335.MetadataTokens.EntityHandle(BitConverter.ToInt32(il, i));
                    if (h.Kind == HandleKind.MethodSpecification && targetMethod == "<template>")
                    {
                        var generic = md.GetMethodSpecification((MethodSpecificationHandle)h);
                        var reader = md.GetBlobReader(generic.Signature); reader.ReadSignatureHeader();
                        if (reader.ReadCompressedInteger() == 1 && ReadType(md, ref reader) == targetType) return;
                    }
                    if (h.Kind == HandleKind.MethodDefinition)
                    {
                        var called = md.GetMethodDefinition((MethodDefinitionHandle)h);
                        if (md.GetString(called.Name) == targetMethod && TypeName(called.GetDeclaringType()) == targetType) return;
                    }
                    if (h.Kind == HandleKind.MemberReference)
                    {
                        var called = md.GetMemberReference((MemberReferenceHandle)h);
                        if (md.GetString(called.Name) == targetMethod && TypeName(called.Parent) == targetType) return;
                    }
                }
                switch (op.OperandType)
                {
                    case System.Reflection.Emit.OperandType.InlineNone: break;
                    case System.Reflection.Emit.OperandType.ShortInlineBrTarget:
                    case System.Reflection.Emit.OperandType.ShortInlineI:
                    case System.Reflection.Emit.OperandType.ShortInlineVar: ++i; break;
                    case System.Reflection.Emit.OperandType.InlineVar: i += 2; break;
                    case System.Reflection.Emit.OperandType.InlineI8:
                    case System.Reflection.Emit.OperandType.InlineR: i += 8; break;
                    case System.Reflection.Emit.OperandType.InlineSwitch: int count = BitConverter.ToInt32(il, i); i += 4 + count * 4; break;
                    default: i += 4; break;
                }
            }
        }
        throw new Exception("Changed IT kit creation contract: " + type + "." + method + " -> " + targetType + "." + targetMethod);
    }
    private static void Field(string directory, string assembly, string type, string name, string expected)
    {
        using var stream = File.OpenRead(Path.Combine(directory, assembly + ".dll"));
        using var pe = new PEReader(stream); var metadata = pe.GetMetadataReader();
        var definition = metadata.TypeDefinitions.Select(metadata.GetTypeDefinition)
            .Single(t => metadata.GetString(t.Namespace) + "." + metadata.GetString(t.Name) == type);
        var field = definition.GetFields().Select(metadata.GetFieldDefinition).Single(f => metadata.GetString(f.Name) == name);
        var reader = metadata.GetBlobReader(field.Signature); reader.ReadSignatureHeader();
        if (ReadType(metadata, ref reader) != expected) throw new Exception("Changed hook field: " + type + "." + name);
    }
    private static string ReadType(MetadataReader metadata, ref BlobReader reader)
    {
        var code = reader.ReadSignatureTypeCode();
        if (code == SignatureTypeCode.GenericMethodParameter) return "!!" + reader.ReadCompressedInteger();
        if (code == SignatureTypeCode.TypeHandle)
        {
            var handle = reader.ReadTypeHandle();
            if (handle.Kind == HandleKind.TypeReference)
            {
                var type = metadata.GetTypeReference((TypeReferenceHandle)handle);
                return metadata.GetString(type.Namespace) + "." + metadata.GetString(type.Name);
            }
            var definition = metadata.GetTypeDefinition((TypeDefinitionHandle)handle);
            return metadata.GetString(definition.Namespace) + "." + metadata.GetString(definition.Name);
        }
        if (code == SignatureTypeCode.GenericTypeInstance)
        {
            string type = ReadType(metadata, ref reader); int count = reader.ReadCompressedInteger();
            var arguments = new string[count];
            for (int i = 0; i < count; ++i) arguments[i] = ReadType(metadata, ref reader);
            return type + "<" + string.Join(",", arguments) + ">";
        }
        return code.ToString();
    }
}
