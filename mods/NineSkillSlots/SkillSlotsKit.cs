using System.Reflection;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.FieldTypes;
using UAssetAPI.Kismet.Bytecode;
using UAssetAPI.Kismet.Bytecode.Expressions;
using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.PropertyTypes.Structs;
using UAssetAPI.UnrealTypes;
using UAssetAPI.Unversioned;

namespace E33ModEditor.Core;

/// <summary>
/// Expands the equipped-skill cap from 6 to 9 by adding a third 3-skill
/// battle-wheel column and a third 3-slot row/column in the skill menu.
///
/// Data-side cap is <c>FL_GameConstants.GetMaxSkillsCount()</c>, which is
/// <c>GetSkillsPerColumn() * 2</c>. Changing the multiplier to 3 yields 9
/// without touching combat, save serialization or the gradient-attack wheel.
/// </summary>
public static class SkillSlotsKit
{
    public const string Toggle = "SkillSlots";
    public const int NewMaxSkills = 9;

    private const string Content = "Sandfall/Content";
    private const string ConstantsStem = "FL_GameConstants";
    private const string WheelStem = "WBP_HUD_SkillWheel";
    private const string MenuStem = "WBP_GM_AssignedSkills";
    private const string PanelStem = "WBP_GM_SkillsPanel";

    private const string ConstantsRel = Content + "/Gameplay/FL_GameConstants.uasset";
    private const string WheelRel = Content + "/UI/Widgets/HUD_Battle/SubWidget/Battle/SkillWheel/WBP_HUD_SkillWheel.uasset";
    private const string MenuRel = Content + "/UI/Widgets/InGame_Menu/Skill_Panel/WBP_GM_AssignedSkills.uasset";
    private const string PanelRel = Content + "/UI/Widgets/InGame_Menu/Skill_Panel/WBP_GM_SkillsPanel.uasset";

    public sealed record Result(int Edits, string ModDir, IReadOnlyList<string> PackedFiles);

    public static Result Build(string modDir, string? packName = null, bool install = false)
    {
        modDir = Path.GetFullPath(modDir);
        var repoMod = Path.GetFullPath(Path.Combine(EditorPaths.RepoRoot, "work", "mod"));
        if (string.Equals(modDir, repoMod, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("skill-slots refuses to wipe work/mod; use work/mod_skill9 or another scratch directory.");
        var gameMods = Path.GetFullPath(EditorPaths.ModsDir);
        if (Directory.Exists(gameMods) &&
            modDir.StartsWith(gameMods + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("skill-slots refuses to stage inside the game's ~mods directory.");
        if (Directory.Exists(modDir)) Directory.Delete(modDir, true);
        Directory.CreateDirectory(modDir);
        int edits = Apply(modDir);
        Verify(modDir);
        var name = packName ?? "SkillSlots9_P";
        var packed = new Retoc().PackCombined(modDir, name, outputDir: EditorPaths.ExportDir, install: install);
        return new Result(edits, modDir, packed);
    }

    public static int Apply(string modDir)
    {
        Directory.CreateDirectory(modDir);
        Stage(ConstantsStem, ConstantsRel, modDir);
        Stage(WheelStem, WheelRel, modDir);
        Stage(MenuStem, MenuRel, modDir);

        int edits = 0;
        edits += PatchMaxSkills(modDir);
        edits += PatchWheel(modDir);
        edits += PatchMenu(modDir);
        return edits;
    }

    private static string Stage(string stem, string rel, string modDir)
    {
        var src = FindVanilla(stem + ".uasset")
            ?? throw new FileNotFoundException(
                $"{stem}.uasset not found in work/tables, work/party5/vanilla or extracted. " +
                "Extract vanilla assets first; the kit deliberately avoids work/mod.");
        var dest = Path.Combine(modDir, rel);
        if (!File.Exists(dest)) FileCopy.AssetPair(src, dest);
        return dest;
    }

    private static string? FindVanilla(string fileName)
    {
        var repo = EditorPaths.RepoRoot;
        foreach (var root in new[]
                 {
                     Path.Combine(repo, "work", "party5", "vanilla"),
                     Path.Combine(repo, "work", "tables"),
                     Path.Combine(repo, "extracted"),
                 })
        {
            if (!Directory.Exists(root)) continue;
            var hit = Directory.EnumerateFiles(root, fileName, SearchOption.AllDirectories).FirstOrDefault();
            if (hit is not null) return hit;
        }
        return null;
    }

    private static UAsset Open(string path)
    {
        var map = DataTableEditor.Mappings;
        return map is not null
            ? new UAsset(path, EngineVersion.VER_UE5_4, map)
            : new UAsset(path, EngineVersion.VER_UE5_4);
    }

    private static void Write(UAsset asset, string path) => asset.Write(path);

    private static int PatchMaxSkills(string modDir)
    {
        var src = FindVanilla(ConstantsStem + ".uasset")
            ?? throw new FileNotFoundException(ConstantsStem);
        var path = Path.Combine(modDir, ConstantsRel);
        var asset = Open(src);
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "GetMaxSkillsCount")
            ?? throw new InvalidDataException("FL_GameConstants.GetMaxSkillsCount missing");
        int hits = 0;
        uint off = 0;
        foreach (var stmt in fn.ScriptBytecode!)
            stmt.Visit(asset, ref off, (expr, _) =>
            {
                if (expr is EX_IntConst ic && ic.Value == 2)
                {
                    ic.Value = 3;
                    hits++;
                }
            });
        if (hits != 1)
            throw new InvalidDataException($"GetMaxSkillsCount: expected one multiplier 2, found {hits}");
        Write(asset, path);
        return 1;
    }

    private static int PatchWheel(string modDir)
    {
        var src = FindVanilla(WheelStem + ".uasset")
            ?? throw new FileNotFoundException(WheelStem);
        var path = Path.Combine(modDir, WheelRel);
        var asset = Open(src);
        int edits = AddWheelThirdColumn(asset);
        Write(asset, path);
        return edits;
    }

    private static int PatchMenu(string modDir)
    {
        var src = FindVanilla(MenuStem + ".uasset")
            ?? throw new FileNotFoundException(MenuStem);
        var path = Path.Combine(modDir, MenuRel);
        // Prime child widget schemas from the vanilla tree before editing.
        foreach (var dep in new[] { "WBP_GM_SkillElementShort", "WBP_GM_SkillsList" })
        {
            var p = FindVanilla(dep + ".uasset");
            if (p is not null) _ = Open(p);
        }
        var asset = Open(src);
        int edits = ExpandAssignedSkillsMenu(asset);
        Write(asset, path);
        return edits;
    }

    // ───────────────────────────── helpers ─────────────────────────────

    private static PropertyData CloneProp(PropertyData source)
    {
        var clone = (PropertyData)source.Clone();
        if (source is StructPropertyData st)
            ((StructPropertyData)clone).Value = st.Value.Select(CloneProp).ToList();
        else if (source is ArrayPropertyData arr)
            ((ArrayPropertyData)clone).Value = arr.Value.Select(CloneProp).ToArray();
        else if (source is MapPropertyData map)
        {
            var target = (MapPropertyData)clone;
            target.Value.Clear();
            foreach (var kv in map.Value)
                target.Value.Add(CloneProp(kv.Key), CloneProp(kv.Value));
        }
        return clone;
    }

    private static object ShallowClone(object o) =>
        o.GetType().GetMethod("MemberwiseClone",
            BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(o, null)!;

    private static FProperty CloneClassProperty(UAsset asset, ClassExport cls, string templateName, string newName)
    {
        var tpl = (cls.LoadedProperties ?? Array.Empty<FProperty>())
            .FirstOrDefault(p => p.Name.ToString() == templateName)
            ?? throw new InvalidDataException($"class property template {templateName} missing");
        var clone = (FProperty)ShallowClone(tpl);
        clone.Name = FName.FromString(asset, newName);
        cls.LoadedProperties = (cls.LoadedProperties ?? Array.Empty<FProperty>()).Append(clone).ToArray();
        return clone;
    }

    /// <summary>
    /// UAssetAPI serializes cooked CDO/property headers through the usmap.
    /// When a Blueprint class gains new member properties, the matching usmap
    /// schema must gain them too or the class default object is written invalid
    /// (AsyncLoading2 ObjectSerializationError at launch).
    /// </summary>
    private static void EnsureUsmapProperty(UAsset asset, string className, string propertyName, UsmapPropertyType type)
    {
        var mappings = asset.Mappings;
        if (mappings is null) return;
        var schema = mappings.GetSchemaFromName(className, asset, throwExceptions: false);
        if (schema is null) return;
        if (schema.Properties.Values.Any(p => p.Name == propertyName)) return;
        schema.AddOrReplaceProperty(propertyName, schema.PropCount, new UsmapPropertyData(type));
    }

    private static KismetExpression CloneK(KismetExpression e) => MayhemFixKit.CloneKismet(e);

    private static EX_InstanceVariable InstanceVar(UAsset asset, string name, KismetExpression template)
    {
        var clone = (EX_InstanceVariable)CloneK(template);
        var path = clone.Variable?.New?.Path;
        if (path is null || path.Length == 0)
            clone.Variable = new KismetPropertyPointer(new FFieldPath(
                new[] { FName.FromString(asset, name) }, new FPackageIndex(0)));
        else
        {
            var np = path.ToArray();
            np[^1] = FName.FromString(asset, name);
            clone.Variable = new KismetPropertyPointer(new FFieldPath(
                np, clone.Variable!.New!.ResolvedOwner));
        }
        return clone;
    }

    private static EX_LocalVariable LocalVar(UAsset asset, FunctionExport fn, string name, KismetExpression template)
    {
        var clone = (EX_LocalVariable)CloneK(template);
        clone.Variable = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, name) },
            FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));
        return clone;
    }

    private static void AddLocalBool(UAsset asset, FunctionExport fn, string name)
    {
        if (fn.LoadedProperties?.Any(p => p.Name.ToString() == name) == true) return;
        var tpl = (fn.LoadedProperties ?? Array.Empty<FProperty>()).FirstOrDefault(p => p is FBoolProperty)
            ?? throw new InvalidDataException($"no bool local template in {fn.ObjectName}");
        var clone = (FProperty)ShallowClone(tpl);
        clone.Name = FName.FromString(asset, name);
        fn.LoadedProperties = (fn.LoadedProperties ?? Array.Empty<FProperty>()).Append(clone).ToArray();
    }

    private static EX_Context Call(UAsset asset, KismetExpression obj, string function,
        params KismetExpression[] parameters)
    {
        return new EX_Context
        {
            ObjectExpression = obj,
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, function),
                Parameters = parameters,
            },
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            Offset = 0,
            PropertyType = 0,
        };
    }

    private static EX_Context CallVirtual(UAsset asset, KismetExpression obj, string function,
        params KismetExpression[] parameters)
    {
        return new EX_Context
        {
            ObjectExpression = obj,
            ContextExpression = new EX_VirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, function),
                Parameters = parameters,
            },
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            Offset = 0,
            PropertyType = 0,
        };
    }

    private static EX_LetBool LetBool(KismetExpression variable, KismetExpression value) =>
        new() { VariableExpression = variable, AssignmentExpression = value };

    private static EX_Return Ret() => new() { ReturnExpression = new EX_Nothing() };

    private static void UpdateOffsets(UAsset asset, FunctionExport fn) =>
        MayhemFixKit.RecalcContextSkips(asset, fn);

    // ───────────────────────────── verification ─────────────────────────────

    public static void Verify(string modDir)
    {
        var errors = new List<string>();
        try
        {
            var c = Open(Path.Combine(modDir, ConstantsRel));
            var fn = c.Exports.OfType<FunctionExport>().First(f => f.ObjectName.ToString() == "GetMaxSkillsCount");
            var vals = new List<int>();
            uint o = 0;
            foreach (var s in fn.ScriptBytecode!) s.Visit(c, ref o, (e, _) => { if (e is EX_IntConst i) vals.Add(i.Value); });
            if (!vals.Contains(3)) errors.Add("GetMaxSkillsCount multiplier 3 missing");
        }
        catch (Exception ex) { errors.Add("FL_GameConstants: " + ex.Message); }

        try
        {
            var w = Open(Path.Combine(modDir, WheelRel));
            if (!w.Exports.OfType<NormalExport>().Any(e => e.ObjectName.ToString() == "WBP_HUD_SkillList-Third"))
                errors.Add("wheel third skill list missing");
            var cls = w.Exports.OfType<ClassExport>().First();
            if (!cls.LoadedProperties.Any(p => p.Name.ToString() == "HasThirdColumn"))
                errors.Add("wheel HasThirdColumn property missing");
            if (!cls.LoadedProperties.Any(p => p.Name.ToString() == "IsThirdColumnActive"))
                errors.Add("wheel IsThirdColumnActive property missing");
            var hb = w.Exports.OfType<NormalExport>().FirstOrDefault(e => e.ObjectName.ToString() == "HorizontalBox_0");
            var hs = hb?.Data.OfType<ArrayPropertyData>().FirstOrDefault(p => p.Name.ToString() == "Slots");
            if (hs is null || hs.Value.Length != 4) errors.Add("wheel third column is not in HorizontalBox_0");
        }
        catch (Exception ex) { errors.Add("WBP_HUD_SkillWheel: " + ex.Message); }

        try
        {
            var m = Open(Path.Combine(modDir, MenuRel));
            if (m.Exports.OfType<NormalExport>().Count(e => e.ObjectName.ToString() is "Skill6" or "Skill7" or "Skill8") != 3)
                errors.Add("menu Skill6..8 widgets missing");
            var cls = m.Exports.OfType<ClassExport>().First();
            var initFn = m.Exports.OfType<FunctionExport>().FirstOrDefault(f => f.ObjectName.ToString() == "InitializeSlotsData");
            bool hasLookup = false;
            if (initFn?.ScriptBytecode is not null)
            {
                foreach (var stmt in initFn.ScriptBytecode)
                    MayhemFixKit.Walk(new[] { stmt }, e =>
                    {
                        if (e is EX_VirtualFunction vf && vf.VirtualFunctionName.ToString() == "GetChildAt") hasLookup = true;
                        if (e is EX_LocalVariable lv && lv.Variable?.New?.Path?.Any(n => n.ToString() == "ExtraSlotSkill8") == true) hasLookup = true;
                    });
            }
            if (!hasLookup) errors.Add("menu GetChildAt extra-slot lookup missing");
            var grid = m.Exports.OfType<NormalExport>().FirstOrDefault(e => e.ObjectName.ToString() == "UniformGridPanel_0");
            var gs = grid?.Data.OfType<ArrayPropertyData>().FirstOrDefault(p => p.Name.ToString() == "Slots");
            if (gs is null || gs.Value.Length != 9) errors.Add("menu grid does not have 9 slots");
            var cb = m.Exports.OfType<NormalExport>().FirstOrDefault(e => e.ObjectName.ToString() == "ComponentDelegateBinding_0");
            var cbs = cb?.Data.OfType<ArrayPropertyData>().FirstOrDefault(p => p.Name.ToString() == "ComponentDelegateBindings");
            if (cbs is null || cbs.Value.Length < 18) errors.Add("menu delegate bindings missing for Skill6..8");
        }
        catch (Exception ex) { errors.Add("WBP_GM_AssignedSkills: " + ex.Message); }

        if (errors.Count > 0)
            throw new InvalidDataException("SkillSlots verify failed:\n - " + string.Join("\n - ", errors));
        Console.WriteLine("[skill9] verified: max 9, third battle column, 9 menu slots");
    }

    // Implemented below in partial sections.
    private static int AddWheelThirdColumn(UAsset asset)
    {
        var cls = asset.Exports.OfType<ClassExport>()
            .FirstOrDefault(c => c.ObjectName.ToString() == "WBP_HUD_SkillWheel_C")
            ?? throw new InvalidDataException("WBP_HUD_SkillWheel_C missing");
        var hbox = asset.Exports.OfType<NormalExport>()
            .FirstOrDefault(e => e.ObjectName.ToString() == "HorizontalBox_0")
            ?? throw new InvalidDataException("HorizontalBox_0 missing");
        var right = asset.Exports.OfType<NormalExport>()
            .FirstOrDefault(e => e.ObjectName.ToString() == "WBP_HUD_SkillList-Right")
            ?? throw new InvalidDataException("WBP_HUD_SkillList-Right missing");
        var rightSlot = asset.Exports.OfType<NormalExport>()
            .FirstOrDefault(e => e.ObjectName.ToString() == "HorizontalBoxSlot_2")
            ?? throw new InvalidDataException("HorizontalBoxSlot_2 missing");
        var slots = hbox.Data.OfType<ArrayPropertyData>().FirstOrDefault(p => p.Name.ToString() == "Slots")
            ?? throw new InvalidDataException("HorizontalBox_0.Slots missing");

        int edits = 0;
        if (!asset.Exports.OfType<NormalExport>().Any(e => e.ObjectName.ToString() == "WBP_HUD_SkillList-Third"))
        {
            var third = (NormalExport)right.Clone();
            third.ObjectName = FName.FromString(asset, "WBP_HUD_SkillList-Third");
            third.Data = right.Data.Select(CloneProp).ToList();
            int thirdIndex = asset.Exports.Count;
            asset.Exports.Add(third);

            var slot = (NormalExport)rightSlot.Clone();
            slot.ObjectName = FName.FromString(asset, "HorizontalBoxSlot_Third");
            slot.Data = rightSlot.Data.Select(CloneProp).ToList();
            SetObj(slot, "Parent", asset.Exports.IndexOf(hbox) + 1);
            SetObj(slot, "Content", thirdIndex + 1);
            int slotIndex = asset.Exports.Count;
            asset.Exports.Add(slot);
            SetObj(third, "Slot", slotIndex + 1);

            var elem = (ObjectPropertyData)slots.Value[0].Clone();
            elem.Value = FPackageIndex.FromExport(slotIndex);
            slots.Value = slots.Value.Append(elem).ToArray();

            CloneClassProperty(asset, cls, "WBP_HUD_SkillList-Right", "WBP_HUD_SkillList-Third");
            edits++;
        }
        if (!cls.LoadedProperties.Any(p => p.Name.ToString() == "HasThirdColumn"))
        {
            CloneClassProperty(asset, cls, "HasTwoColumns", "HasThirdColumn");
            edits++;
        }
        if (!cls.LoadedProperties.Any(p => p.Name.ToString() == "IsThirdColumnActive"))
        {
            CloneClassProperty(asset, cls, "IsLeftColumnActive", "IsThirdColumnActive");
            edits++;
        }
        EnsureUsmapProperty(asset, "WBP_HUD_SkillWheel_C", "WBP_HUD_SkillList-Third", UsmapPropertyType.ObjectProperty);
        EnsureUsmapProperty(asset, "WBP_HUD_SkillWheel_C", "HasThirdColumn", UsmapPropertyType.BoolProperty);
        EnsureUsmapProperty(asset, "WBP_HUD_SkillWheel_C", "IsThirdColumnActive", UsmapPropertyType.BoolProperty);

        edits += PatchWheelLoad(asset);
        edits += PatchWheelColumns(asset);
        return edits;
    }

    private static int PatchWheelColumns(UAsset asset)
    {
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "ExecuteUbergraph_WBP_HUD_SkillWheel")
            ?? throw new InvalidDataException("WBP_HUD_SkillWheel ubergraph missing");
        var stmts = fn.ScriptBytecode!.ToList();
        foreach (var local in new[]
                 {
                     "Temp_bool_Variable_Third",
                     "CallFunc_BooleanAND_ReturnValue_Third",
                     "CallFunc_BooleanAND_ReturnValue_Third2",
                     "CallFunc_BooleanAND_ReturnValue_Third3",
                     "CallFunc_BooleanAND_ReturnValue_Third4",
                     "CallFunc_Not_PreBool_ReturnValue_Third",
                     "CallFunc_Not_PreBool_ReturnValue_Third2",
                 })
            AddLocalBool(asset, fn, local);

        var all = stmts.SelectMany(e => { var l = new List<KismetExpression>(); MayhemFixKit.Walk(new[] { e }, x => l.Add(x)); return l; }).ToList();
        var boolTpl = all.OfType<EX_LocalVariable>().First(lv => lv.Variable?.New?.Path?.Any(n => n.ToString().StartsWith("Temp_bool_", StringComparison.Ordinal)) == true);
        var intTpl = all.OfType<EX_InstanceVariable>().First(iv => iv.Variable?.New?.Path?.Any(n => n.ToString() == "IsLeftColumnActive") == true);
        var updateCallTpl = all.OfType<EX_LocalVirtualFunction>().First(v => v.VirtualFunctionName.ToString() == "UpdateEnabledInputColumn");
        var highlightCallTpl = all.OfType<EX_LocalVirtualFunction>().First(v => v.VirtualFunctionName.ToString() == "HighlightColumn");
        var andTpl = all.OfType<EX_CallMath>().First(cm => cm.StackNode is not null && cm.StackNode.IsImport() &&
            asset.Imports[Math.Abs(cm.StackNode.Index) - 1].ObjectName.ToString() == "BooleanAND");
        var notTpl = all.OfType<EX_CallMath>().First(cm => cm.StackNode is not null && cm.StackNode.IsImport() &&
            asset.Imports[Math.Abs(cm.StackNode.Index) - 1].ObjectName.ToString() == "Not_PreBool");
        var jumpTpl = all.OfType<EX_JumpIfNot>().First();
        var retTpl = stmts.Last(s => s is EX_Return);

        var thirdList = InstanceVar(asset, "WBP_HUD_SkillList-Third", intTpl);
        var leftList = InstanceVar(asset, "WBP_HUD_SkillList-Left", intTpl);
        var rightList = InstanceVar(asset, "WBP_HUD_SkillList-Right", intTpl);
        var hasThird = InstanceVar(asset, "HasThirdColumn", intTpl);
        var isThird = InstanceVar(asset, "IsThirdColumnActive", intTpl);
        var isLeft = InstanceVar(asset, "IsLeftColumnActive", intTpl);
        var isInput = InstanceVar(asset, "IsInputEnabled", intTpl);

        EX_LocalVariable L(string n) => LocalVar(asset, fn, n, boolTpl);
        EX_CallMath Not(KismetExpression e) { var c = (EX_CallMath)CloneK(notTpl); c.Parameters = new[] { e }; return c; }
        EX_CallMath And(KismetExpression a, KismetExpression b) { var c = (EX_CallMath)CloneK(andTpl); c.Parameters = new[] { a, b }; return c; }
        EX_Context ListCall(EX_InstanceVariable list, string fnName, KismetExpression arg) =>
            Call(asset, (EX_InstanceVariable)CloneK(list), fnName, arg);

        var blocks = new List<List<KismetExpression>>();

        // Reset left / right.
        blocks.Add(new List<KismetExpression>
        {
            LetBool((EX_InstanceVariable)CloneK(isThird), new EX_False()),
            CallHighlight(true),
            (EX_Return)CloneK(retTpl),
        });
        blocks.Add(new List<KismetExpression>
        {
            LetBool((EX_InstanceVariable)CloneK(isThird), new EX_False()),
            CallHighlight(false),
            (EX_Return)CloneK(retTpl),
        });

        // Highlight third column; otherwise fall through to the vanilla block.
        var highlightThird = new List<KismetExpression>
        {
            LetBool(L("Temp_bool_Variable_Third"), (EX_InstanceVariable)CloneK(isThird)),
        };
        var hJump = (EX_JumpIfNot)CloneK(jumpTpl);
        hJump.BooleanExpression = L("Temp_bool_Variable_Third");
        hJump.CodeOffset = 3320;
        // Always reduce the third list first; the third-active path re-expands it.
        highlightThird.Add(ListCall(thirdList, "SetReducedWithAnim", new EX_True()));
        highlightThird.Add(hJump);
        highlightThird.Add(LetBool((EX_InstanceVariable)CloneK(isLeft), new EX_False()));
        highlightThird.Add(ListCall(leftList, "SetReducedWithAnim", new EX_True()));
        highlightThird.Add(ListCall(rightList, "SetReducedWithAnim", new EX_True()));
        highlightThird.Add(ListCall(thirdList, "SetReducedWithAnim", new EX_False()));
        highlightThird.Add(Call(asset, (EX_InstanceVariable)CloneK(thirdList), "SetExpandedWithAnim", new EX_True()));
        highlightThird.Add((EX_LocalVirtualFunction)CloneK(updateCallTpl));
        highlightThird.Add((EX_Return)CloneK(retTpl));
        blocks.Add(highlightThird);

        // Enable exactly one column's three face-button bindings.
        var update = new List<KismetExpression>
        {
            LetBool(L("CallFunc_BooleanAND_ReturnValue_Third"), And((EX_InstanceVariable)CloneK(isLeft), (EX_InstanceVariable)CloneK(isInput))),
            LetBool(L("CallFunc_Not_PreBool_ReturnValue_Third"), Not((EX_InstanceVariable)CloneK(isLeft))),
            LetBool(L("CallFunc_Not_PreBool_ReturnValue_Third2"), Not((EX_InstanceVariable)CloneK(isThird))),
            LetBool(L("CallFunc_BooleanAND_ReturnValue_Third2"), And(L("CallFunc_Not_PreBool_ReturnValue_Third"), L("CallFunc_Not_PreBool_ReturnValue_Third2"))),
            LetBool(L("CallFunc_BooleanAND_ReturnValue_Third3"), And(L("CallFunc_BooleanAND_ReturnValue_Third2"), (EX_InstanceVariable)CloneK(isInput))),
            LetBool(L("CallFunc_BooleanAND_ReturnValue_Third4"), And((EX_InstanceVariable)CloneK(isThird), (EX_InstanceVariable)CloneK(isInput))),
            ListCall(leftList, "SetButtonsInputEnabled", L("CallFunc_BooleanAND_ReturnValue_Third")),
            ListCall(rightList, "SetButtonsInputEnabled", L("CallFunc_BooleanAND_ReturnValue_Third3")),
            ListCall(thirdList, "SetButtonsInputEnabled", L("CallFunc_BooleanAND_ReturnValue_Third4")),
            (EX_Return)CloneK(retTpl),
        };
        blocks.Add(update);

        // Toggle: 2-column behaviour stays vanilla; 3-column cycles left -> right -> third -> left.
        var toggle = new List<KismetExpression>
        {
            LetBool(L("Temp_bool_Variable_Third"), (EX_InstanceVariable)CloneK(hasThird)),
        };
        var tJump = (EX_JumpIfNot)CloneK(jumpTpl);
        tJump.BooleanExpression = L("Temp_bool_Variable_Third");
        tJump.CodeOffset = 2876;
        toggle.Add(tJump);
        toggle.Add(LetBool(L("Temp_bool_Variable_Third"), (EX_InstanceVariable)CloneK(isLeft)));
        var tLeft = (EX_JumpIfNot)CloneK(jumpTpl);
        tLeft.BooleanExpression = L("Temp_bool_Variable_Third");
        tLeft.CodeOffset = 0; // fixed after block sizes are known
        toggle.Add(tLeft);
        toggle.Add(LetBool((EX_InstanceVariable)CloneK(isLeft), new EX_False()));
        toggle.Add(LetBool((EX_InstanceVariable)CloneK(isThird), new EX_False()));
        toggle.Add(CallHighlight(false));
        toggle.Add((EX_Return)CloneK(retTpl));
        var tCheckThird = new List<KismetExpression>
        {
            LetBool(L("Temp_bool_Variable_Third"), (EX_InstanceVariable)CloneK(isThird)),
        };
        var tThird = (EX_JumpIfNot)CloneK(jumpTpl);
        tThird.BooleanExpression = L("Temp_bool_Variable_Third");
        tThird.CodeOffset = 0;
        tCheckThird.Add(tThird);
        tCheckThird.Add(LetBool((EX_InstanceVariable)CloneK(isThird), new EX_False()));
        tCheckThird.Add(CallHighlight(true));
        tCheckThird.Add((EX_Return)CloneK(retTpl));
        var tGoThird = new List<KismetExpression>
        {
            LetBool((EX_InstanceVariable)CloneK(isThird), new EX_True()),
            CallHighlight(false),
            (EX_Return)CloneK(retTpl),
        };

        // Lay blocks out at the end of the ubergraph.
        int finalReturn = stmts.FindLastIndex(s => s is EX_Return);
        uint baseOffset = 0;
        for (int i = 0; i < finalReturn; i++) baseOffset += (uint)stmts[i].GetSize(asset);
        uint cur = baseOffset;
        var offsets = new uint[4];
        for (int i = 0; i < blocks.Count; i++)
        {
            offsets[i] = cur;
            cur += (uint)blocks[i].Sum(x => x.GetSize(asset));
        }
        uint toggleStart = cur;
        uint firstPartSize = (uint)toggle.Sum(x => x.GetSize(asset));
        uint checkThirdOffset = toggleStart + firstPartSize;
        uint goThirdOffset = checkThirdOffset + (uint)tCheckThird.Sum(x => x.GetSize(asset));
        tLeft.CodeOffset = checkThirdOffset;
        tThird.CodeOffset = goThirdOffset;
        toggle.AddRange(tCheckThird);
        toggle.AddRange(tGoThird);

        var allBlocks = new List<KismetExpression>();
        allBlocks.AddRange(blocks[0]);
        allBlocks.AddRange(blocks[1]);
        allBlocks.AddRange(blocks[2]);
        allBlocks.AddRange(blocks[3]);
        allBlocks.AddRange(toggle);

        stmts.InsertRange(finalReturn, allBlocks);
        fn.ScriptBytecode = stmts.ToArray();

        SetEntry(asset, "ResetColumnToLeft", offsets[0]);
        SetEntry(asset, "ResetColumnToRight", offsets[1]);
        SetEntry(asset, "HighlightColumn", offsets[2]);
        SetEntry(asset, "UpdateEnabledInputColumn", offsets[3]);
        SetEntry(asset, "BndEvt__WBP_HUD_SkillWheel_WBP_ButtonBinding_ToggleColumn_K2Node_ComponentBoundEvent_6_OnReleased__DelegateSignature", toggleStart);
        UpdateOffsets(asset, fn);
        return 5;

        EX_LocalVirtualFunction CallHighlight(bool left)
        {
            var c = (EX_LocalVirtualFunction)CloneK(highlightCallTpl);
            c.Parameters = new KismetExpression[] { left ? new EX_True() : new EX_False() };
            return c;
        }
    }

    private static void SetEntry(UAsset asset, string function, uint offset)
    {
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == function)
            ?? throw new InvalidDataException(function + " missing");
        bool hit = false;
        uint off = 0;
        foreach (var stmt in fn.ScriptBytecode!)
            stmt.Visit(asset, ref off, (e, _) =>
            {
                if (e is EX_LocalFinalFunction lf && lf.Parameters?.Length == 1 &&
                    lf.Parameters[0] is EX_IntConst ic)
                {
                    ic.Value = (int)offset;
                    hit = true;
                }
            });
        if (!hit) throw new InvalidDataException(function + " has no ExecuteUbergraph entry");
    }

    private static int PatchWheelLoad(UAsset asset)
    {
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "LoadSkillListData")
            ?? throw new InvalidDataException("LoadSkillListData missing");
        var stmts = fn.ScriptBytecode!.ToList();
        var templateInstance = stmts.SelectMany(e => { var l = new List<KismetExpression>(); MayhemFixKit.Walk(new[] { e }, x => l.Add(x)); return l; })
            .OfType<EX_InstanceVariable>()
            .FirstOrDefault(iv => iv.Variable?.New?.Path?.Any(n => n.ToString() == "HasTwoColumns") == true)
            ?? throw new InvalidDataException("HasTwoColumns instance template missing");
        var templateLocal = stmts.SelectMany(e => { var l = new List<KismetExpression>(); MayhemFixKit.Walk(new[] { e }, x => l.Add(x)); return l; })
            .OfType<EX_LocalVariable>()
            .FirstOrDefault(lv => lv.Variable?.New?.Path?.Any(n => n.ToString() == "CallFunc_EqualEqual_IntInt_ReturnValue") == true)
            ?? throw new InvalidDataException("EqualEqual local template missing");
        var equalTpl = stmts.SelectMany(e => { var l = new List<KismetExpression>(); MayhemFixKit.Walk(new[] { e }, x => l.Add(x)); return l; })
            .OfType<EX_CallMath>()
            .FirstOrDefault(cm => cm.StackNode is not null && cm.StackNode.IsImport() &&
                asset.Imports[Math.Abs(cm.StackNode.Index) - 1].ObjectName.ToString() == "EqualEqual_IntInt")
            ?? throw new InvalidDataException("EqualEqual_IntInt call template missing");
        var statsTpl = stmts.SelectMany(e => { var l = new List<KismetExpression>(); MayhemFixKit.Walk(new[] { e }, x => l.Add(x)); return l; })
            .OfType<EX_LocalVariable>()
            .FirstOrDefault(lv => lv.Variable?.New?.Path?.Any(n => n.ToString() == "CharacterStats") == true)
            ?? throw new InvalidDataException("CharacterStats local missing");
        var arrTpl = stmts.SelectMany(e => { var l = new List<KismetExpression>(); MayhemFixKit.Walk(new[] { e }, x => l.Add(x)); return l; })
            .OfType<EX_LocalVariable>()
            .FirstOrDefault(lv => lv.Variable?.New?.Path?.Any(n => n.ToString() == "Temp_wildcard_Variable") == true)
            ?? throw new InvalidDataException("Temp array local missing");

        var thirdIv = InstanceVar(asset, "WBP_HUD_SkillList-Third", templateInstance);
        var hasThirdIv = InstanceVar(asset, "HasThirdColumn", templateInstance);
        var eqLocal = LocalVar(asset, fn, "CallFunc_EqualEqual_IntInt_ReturnValue", templateLocal);
        var statsLocal = LocalVar(asset, fn, "CharacterStats", statsTpl);
        var arrLocal = LocalVar(asset, fn, "Temp_wildcard_Variable", arrTpl);
        var chunkLocal = LocalVar(asset, fn, "Temp_int_Variable",
            stmts.SelectMany(e => { var l = new List<KismetExpression>(); MayhemFixKit.Walk(new[] { e }, x => l.Add(x)); return l; })
                .OfType<EX_LocalVariable>()
                .First(lv => lv.Variable?.New?.Path?.Any(n => n.ToString() == "Temp_int_Variable") == true));

        // At entry: HasThirdColumn=false; third list collapsed.
        var startBlock = new List<KismetExpression>
        {
            LetBool(hasThirdIv, new EX_False()),
            CallVirtual(asset, thirdIv, "SetVisibility", new EX_ByteConst { Value = 1 }),
        };
        int insertAt = 2; // after PushExecutionFlow + ChunkFirstValidIndex=-1
        uint insertOffset = 28; // end of stmt #1
        int oldCount = stmts.Count;
        stmts.InsertRange(insertAt, startBlock);
        uint startSize = (uint)startBlock.Sum(x => x.GetSize(asset));
        MayhemFixKit.ShiftAbsolute(asset, fn, insertOffset, startSize, null);

        // Third chunk branch: if Temp_int_Variable == 2, load third list and pop.
        var equal = (EX_CallMath)CloneK(equalTpl);
        equal.Parameters = new KismetExpression[] { CloneK(chunkLocal), new EX_IntConst { Value = 2 } };
        var branch = new List<KismetExpression>
        {
            LetBool(eqLocal, equal),
        };
        var thirdLoad = new List<KismetExpression>
        {
            LetBool(hasThirdIv, new EX_True()),
            CallVirtual(asset, thirdIv, "SetVisibility", new EX_ByteConst { Value = 0 }),
            Call(asset, thirdIv, "LoadSkillsData", statsLocal, arrLocal),
            new EX_PopExecutionFlow(),
        };
        uint branchSize = (uint)branch.Sum(x => x.GetSize(asset));
        uint thenSize = (uint)thirdLoad.Sum(x => x.GetSize(asset));
        var jump = new EX_JumpIfNot { BooleanExpression = eqLocal, CodeOffset = 0 };
        branch.Add(jump);
        uint blockSize = (uint)branch.Sum(x => x.GetSize(asset)) + thenSize;
        uint thirdInsertOffset = 2425 + startSize;
        branch.AddRange(thirdLoad);
        uint insertedSize = (uint)branch.Sum(x => x.GetSize(asset));

        // Existing #78 begins at 2425; find it in the current statement list by the old offset.
        uint off = 0;
        int idx78 = -1;
        for (int i = 0; i < stmts.Count; i++)
        {
            if (off == thirdInsertOffset) { idx78 = i; break; }
            off += (uint)stmts[i].GetSize(asset);
        }
        if (idx78 < 0) throw new InvalidDataException("LoadSkillListData third insertion point not found");
        var oldJumps = new List<EX_JumpIfNot>();
        foreach (var st in stmts)
        {
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_JumpIfNot j && j.CodeOffset == thirdInsertOffset) oldJumps.Add(j);
            });
        }
        stmts.InsertRange(idx78, branch);
        MayhemFixKit.ShiftAbsolute(asset, fn, thirdInsertOffset, insertedSize, null);
        jump.CodeOffset = thirdInsertOffset + insertedSize;
        foreach (var j in oldJumps) j.CodeOffset = thirdInsertOffset;

        fn.ScriptBytecode = stmts.ToArray();
        UpdateOffsets(asset, fn);
        return 1;
    }

    /// <summary>Appends Skill6..8 to every 6-element Skill0..5 MakeArray in a function.</summary>
    private static int ExpandSkillSetArrays(UAsset asset, FunctionExport fn)
    {
        int edits = 0;
        var targets = new List<(EX_SetArray Array, uint Offset)>();
        uint off = 0;
        foreach (var stmt in fn.ScriptBytecode!)
        {
            if (stmt is EX_SetArray sa && IsSkillSlotArray(sa))
                targets.Add((sa, off));
            off += (uint)stmt.GetSize(asset);
        }
        foreach (var (sa, offset) in targets.OrderByDescending(t => t.Offset))
        {
            var oldSize = (uint)sa.GetSize(asset);
            var template = sa.Elements[^1];
            for (int n = 6; n <= 8; n++)
            {
                var clone = CloneK(template);
                RenameSkillContext(asset, clone, "Skill5", "Skill" + n);
                sa.Elements = sa.Elements.Append(clone).ToArray();
            }
            var delta = (uint)sa.GetSize(asset) - oldSize;
            MayhemFixKit.ShiftAbsolute(asset, fn, offset, delta, null);
            edits++;
        }
        return edits;
    }

    private static bool IsSkillSlotArray(EX_SetArray sa)
    {
        if (sa.Elements.Length != 6) return false;
        int hits = 0;
        foreach (var e in sa.Elements)
        {
            MayhemFixKit.Walk(new[] { e }, x =>
            {
                if (x is EX_InstanceVariable iv &&
                    iv.Variable?.New?.Path?.Any(n => n.ToString().StartsWith("Skill", StringComparison.Ordinal)) == true)
                    hits++;
            });
        }
        return hits >= 6;
    }

    private static void RenameSkillContext(UAsset asset, KismetExpression e, string from, string to)
    {
        MayhemFixKit.Walk(new[] { e }, x =>
        {
            if (x is EX_InstanceVariable iv && iv.Variable?.New?.Path is { Length: > 0 } p &&
                p[^1].ToString() == from)
            {
                var np = p.ToArray();
                np[^1] = FName.FromString(asset, to);
                iv.Variable = new KismetPropertyPointer(new FFieldPath(
                    np, iv.Variable!.New!.ResolvedOwner));
            }
            if (x is EX_Context ctx && ctx.RValuePointer?.New?.Path is { Length: > 0 } rp &&
                rp[^1].ToString() == from)
            {
                var np = rp.ToArray();
                np[^1] = FName.FromString(asset, to);
                ctx.RValuePointer = new KismetPropertyPointer(new FFieldPath(
                    np, ctx.RValuePointer.New!.ResolvedOwner));
            }
        });
    }

    private static int ExpandAssignedSkillsMenu(UAsset asset)
    {
        var cls = asset.Exports.OfType<ClassExport>()
            .FirstOrDefault(c => c.ObjectName.ToString() == "WBP_GM_AssignedSkills_C")
            ?? throw new InvalidDataException("WBP_GM_AssignedSkills_C missing");
        var panel = asset.Exports.OfType<NormalExport>()
            .FirstOrDefault(e => e.ObjectName.ToString() == "UniformGridPanel_0")
            ?? throw new InvalidDataException("UniformGridPanel_0 missing");
        var skill5 = asset.Exports.OfType<NormalExport>()
            .FirstOrDefault(e => e.ObjectName.ToString() == "Skill5")
            ?? throw new InvalidDataException("Skill5 missing");
        var slot5 = asset.Exports.OfType<NormalExport>()
            .FirstOrDefault(e => e.ObjectName.ToString() == "UniformGridSlot_5")
            ?? throw new InvalidDataException("UniformGridSlot_5 missing");
        var slots = panel.Data.OfType<ArrayPropertyData>().FirstOrDefault(p => p.Name.ToString() == "Slots")
            ?? throw new InvalidDataException("UniformGridPanel_0.Slots missing");

        int edits = 0;
        int panelIndex = asset.Exports.IndexOf(panel) + 1;
        for (int n = 6; n <= 8; n++)
        {
            string skillName = "Skill" + n;
            if (asset.Exports.OfType<NormalExport>().Any(e => e.ObjectName.ToString() == skillName))
                continue;

            var skill = (NormalExport)skill5.Clone();
            skill.ObjectName = FName.FromString(asset, skillName);
            skill.Data = skill5.Data.Select(CloneProp).ToList();
            SetInt(skill, "SlotIndex", n);
            int skillExport = asset.Exports.Count;
            asset.Exports.Add(skill);

            var slot = (NormalExport)slot5.Clone();
            slot.ObjectName = FName.FromString(asset, "UniformGridSlot_" + n);
            slot.Data = slot5.Data.Select(CloneProp).ToList();
            SetInt(slot, "Row", n - 6);
            SetInt(slot, "Column", 2);
            SetObj(slot, "Parent", panelIndex);
            SetObj(slot, "Content", skillExport + 1);
            int slotExport = asset.Exports.Count;
            asset.Exports.Add(slot);
            SetObj(skill, "Slot", slotExport + 1);

            var elem = (ObjectPropertyData)slots.Value[0].Clone();
            elem.Value = FPackageIndex.FromExport(slotExport);
            slots.Value = slots.Value.Append(elem).ToArray();

            edits++;
        }

        var init = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "InitializeSlotsData")
            ?? throw new InvalidDataException("InitializeSlotsData missing");
        var refresh = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "RefreshSlotData")
            ?? throw new InvalidDataException("RefreshSlotData missing");
        edits += AddExtraSlotLookups(asset, init);
        edits += AddExtraSlotLookups(asset, refresh);
        edits += PatchMenuSelection(asset, init, refresh);
        if (Environment.GetEnvironmentVariable("E33_SKILL9_SKIP_HANDLERS") != "1")
            edits += PatchMenuHandlers(asset, cls);
        UpdateOffsets(asset, init);
        UpdateOffsets(asset, refresh);
        return edits;
    }

    private static EX_Context GetChildCall(UAsset asset, int childIndex)
    {
        var root = new EX_Context
        {
            ObjectExpression = new EX_Self(),
            ContextExpression = new EX_VirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetRootWidget"),
                Parameters = Array.Empty<KismetExpression>(),
            },
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
        };
        return new EX_Context
        {
            ObjectExpression = root,
            ContextExpression = new EX_VirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetChildAt"),
                Parameters = new KismetExpression[] { new EX_IntConst { Value = childIndex } },
            },
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
        };
    }

    private static EX_LocalVariable AddLocalObject(UAsset asset, FunctionExport fn, string name,
        KismetExpression localTemplate)
    {
        if (fn.LoadedProperties?.Any(p => p.Name.ToString() == name) != true)
        {
            var tpl = (fn.LoadedProperties ?? Array.Empty<FProperty>()).FirstOrDefault(p => p is FObjectProperty)
                ?? throw new InvalidDataException($"no object local template in {fn.ObjectName}");
            var clone = (FProperty)ShallowClone(tpl);
            clone.Name = FName.FromString(asset, name);
            fn.LoadedProperties = (fn.LoadedProperties ?? Array.Empty<FProperty>()).Append(clone).ToArray();
        }
        return LocalVar(asset, fn, name, localTemplate);
    }

    private static FProperty AddLocalDelegate(UAsset asset, FunctionExport fn, string name)
    {
        if (fn.LoadedProperties?.Any(p => p.Name.ToString() == name) == true)
            return fn.LoadedProperties.First(p => p.Name.ToString() == name);
        var shortPath = FindVanilla("WBP_GM_AssignedSkillsShort.uasset")
            ?? throw new FileNotFoundException("WBP_GM_AssignedSkillsShort.uasset");
        var shortAsset = Open(shortPath);
        var fnShort = shortAsset.Exports.OfType<FunctionExport>()
            .First(f => f.ObjectName.ToString() == "ExecuteUbergraph_WBP_GM_AssignedSkillsShort");
        var tpl = fnShort.LoadedProperties.FirstOrDefault(p => p is FDelegateProperty)
            ?? throw new InvalidDataException("delegate local template missing");
        var clone = (FProperty)ShallowClone(tpl);
        clone.Name = FName.FromString(asset, name);
        if (clone is FDelegateProperty del)
        {
            int pkgImport = asset.Imports.FindIndex(i => i.ObjectName.ToString() == "WBP_GM_SkillElementShort" && i.ClassName.ToString() == "Package");
            if (pkgImport >= 0)
            {
                int sigIndex = asset.Imports.Count;
                asset.Imports.Add(new Import("/Script/CoreUObject", "Function",
                    FPackageIndex.FromImport(pkgImport), "OnSkillElementShortClicked__DelegateSignature", false, asset));
                del.SignatureFunction = FPackageIndex.FromImport(sigIndex);
            }
            else del.SignatureFunction = new FPackageIndex(0);
        }
        fn.LoadedProperties = (fn.LoadedProperties ?? Array.Empty<FProperty>()).Append(clone).ToArray();
        return clone;
    }

    private static EX_Context WidgetProperty(UAsset asset, KismetExpression obj, string property, int classImportIndex)
    {
        return new EX_Context
        {
            ObjectExpression = obj,
            ContextExpression = new EX_InstanceVariable
            {
                Variable = new KismetPropertyPointer(new FFieldPath(
                    new[] { FName.FromString(asset, property) },
                    FPackageIndex.FromImport(classImportIndex))),
            },
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
        };
    }

    private static int AddExtraSlotLookups(UAsset asset, FunctionExport fn)
    {
        var stmts = fn.ScriptBytecode!.ToList();
        var allExprs = stmts.SelectMany(e => { var l = new List<KismetExpression>(); MayhemFixKit.Walk(new[] { e }, x => l.Add(x)); return l; }).ToList();
        var localTpl = allExprs.OfType<EX_LocalVariable>().First();
        var panelTpl = allExprs.OfType<EX_InstanceVariable>().First();
        var names = new[] { "ExtraSlotSkill6", "ExtraSlotSkill7", "ExtraSlotSkill8" };
        var locals = names.Select((n, i) => (Name: n, Var: AddLocalObject(asset, fn, n, localTpl))).ToList();

        var lookups = new List<KismetExpression>();
        for (int i = 0; i < locals.Count; i++)
        {
            lookups.Add(new EX_LetObj
            {
                VariableExpression = CloneK(locals[i].Var),
                AssignmentExpression = GetChildCall(asset, 6 + i),
            });
            lookups.Add(Call(asset, (EX_LocalVariable)CloneK(locals[i].Var), "Load Skill Data", new EX_NoObject()));
        }

        uint insertOffset = (uint)stmts[0].GetSize(asset);
        stmts.InsertRange(1, lookups);
        MayhemFixKit.ShiftAbsolute(asset, fn, insertOffset, (uint)lookups.Sum(x => x.GetSize(asset)), null);
        fn.ScriptBytecode = stmts.ToArray();

        int edits = lookups.Count;
        if (Environment.GetEnvironmentVariable("E33_SKILL9_SKIP_SLOT_ARRAYS") != "1")
            edits += AppendSkillArrayLocals(asset, fn, locals.Select(l => l.Var).ToList());
        UpdateOffsets(asset, fn);
        return edits;
    }

    private static int AppendSkillArrayLocals(UAsset asset, FunctionExport fn, List<EX_LocalVariable> locals)
    {
        int edits = 0;
        var targets = new List<(EX_SetArray Array, uint Offset)>();
        uint off = 0;
        foreach (var stmt in fn.ScriptBytecode!)
        {
            if (stmt is EX_SetArray sa && IsSkillSlotArray(sa))
                targets.Add((sa, off));
            off += (uint)stmt.GetSize(asset);
        }
        foreach (var (sa, offset) in targets.OrderByDescending(t => t.Offset))
        {
            var oldSize = (uint)sa.GetSize(asset);
            foreach (var local in locals)
                sa.Elements = sa.Elements.Append(CloneK(local)).ToArray();
            var delta = (uint)sa.GetSize(asset) - oldSize;
            MayhemFixKit.ShiftAbsolute(asset, fn, offset, delta, null);
            edits++;
        }
        return edits;
    }

    private static int PatchMenuSelection(UAsset asset, FunctionExport init, FunctionExport refresh)
    {
        int edits = 0;
        // InitializeSlotsData: preselect slot 7 (index 6). Refresh advances from there.
        var initStmts = init.ScriptBytecode!.ToList();
        var selFnInit = asset.Exports.OfType<FunctionExport>().First(f => f.ObjectName.ToString() == "SetSelectedSlotIndex");
        var selLetInit = selFnInit.ScriptBytecode!.OfType<EX_Let>().First(l =>
            l.Value?.New?.Path?.Any(n => n.ToString() == "SelectedSlotIndex") == true);
        var setInit = (EX_Let)CloneK(selLetInit);
        setInit.Expression = new EX_IntConst { Value = 6 };
        int retIdx = initStmts.FindLastIndex(x => x is EX_Return);
        uint retOff = 0;
        for (int i = 0; i < retIdx; i++) retOff += (uint)initStmts[i].GetSize(asset);
        initStmts.Insert(retIdx, setInit);
        MayhemFixKit.ShiftAbsolute(asset, init, retOff, (uint)setInit.GetSize(asset), null);
        init.ScriptBytecode = initStmts.ToArray();
        edits++;

        // RefreshSlotData: after loading any slot, advance selection to the next slot.
        var rstmts = refresh.ScriptBytecode!.ToList();
        var allR = rstmts.SelectMany(e => { var l = new List<KismetExpression>(); MayhemFixKit.Walk(new[] { e }, x => l.Add(x)); return l; }).ToList();
        var slotLocal = allR.OfType<EX_LocalVariable>().First(lv => lv.Variable?.New?.Path?.Any(n => n.ToString() == "SlotIndex") == true);
        var addTpl = asset.Exports.OfType<FunctionExport>()
            .SelectMany(f => f.ScriptBytecode ?? Array.Empty<KismetExpression>())
            .SelectMany(e => { var l = new List<KismetExpression>(); MayhemFixKit.Walk(new[] { e }, x => l.Add(x)); return l; })
            .OfType<EX_CallMath>()
            .First(cm => cm.StackNode is { } sn && sn.IsImport() &&
                         sn.ToImport(asset).ObjectName.ToString() == "Add_IntInt");
        var add = (EX_CallMath)CloneK(addTpl);
        add.Parameters = new KismetExpression[] { CloneK(slotLocal), new EX_IntConst { Value = 1 } };
        var selFn = asset.Exports.OfType<FunctionExport>().First(f => f.ObjectName.ToString() == "SetSelectedSlotIndex");
        var selLet = selFn.ScriptBytecode!.OfType<EX_Let>().First(l =>
            l.Value?.New?.Path?.Any(n => n.ToString() == "SelectedSlotIndex") == true);
        var let = (EX_Let)CloneK(selLet);
        let.Expression = add;
        int rret = rstmts.FindLastIndex(x => x is EX_Return);
        uint roff = 0;
        for (int i = 0; i < rret; i++) roff += (uint)rstmts[i].GetSize(asset);
        var block = new List<KismetExpression> { let };
        var blockSize = (uint)block.Sum(x => x.GetSize(asset));
        rstmts.InsertRange(rret, block);
        MayhemFixKit.ShiftAbsolute(asset, refresh, roff, blockSize, null);
        refresh.ScriptBytecode = rstmts.ToArray();
        UpdateOffsets(asset, init);
        UpdateOffsets(asset, refresh);
        edits++;
        return edits;
    }

    private static int PatchMenuHandlers(UAsset asset, ClassExport cls)
    {
        var uber = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "ExecuteUbergraph_WBP_GM_AssignedSkills")
            ?? throw new InvalidDataException("WBP_GM_AssignedSkills ubergraph missing");
        var clickTpl = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString().Contains("Skill5") &&
                                 f.ObjectName.ToString().Contains("OnSkillElementShortClicked"))
            ?? throw new InvalidDataException("click handler template missing");
        var focusTpl = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString().Contains("Skill5") &&
                                 f.ObjectName.ToString().Contains("OnSkillElementShortFocused"))
            ?? throw new InvalidDataException("focus handler template missing");
        var bindingExp = asset.Exports.OfType<NormalExport>()
            .FirstOrDefault(e => e.ObjectName.ToString() == "ComponentDelegateBinding_0")
            ?? throw new InvalidDataException("ComponentDelegateBinding_0 missing");
        var bindings = bindingExp.Data.OfType<ArrayPropertyData>().FirstOrDefault(p => p.Name.ToString() == "ComponentDelegateBindings")
            ?? throw new InvalidDataException("ComponentDelegateBindings missing");

        var all = uber.ScriptBytecode!.SelectMany(e => { var l = new List<KismetExpression>(); MayhemFixKit.Walk(new[] { e }, x => l.Add(x)); return l; }).ToList();
        var clickCallTpl = all.OfType<EX_CallMulticastDelegate>().First(c =>
            c.Delegate is EX_InstanceVariable iv && iv.Variable?.New?.Path?.Any(n => n.ToString() == "OnSkillSlotClicked") == true);
        var focusCallTpl = all.OfType<EX_CallMulticastDelegate>().First(c =>
            c.Delegate is EX_InstanceVariable iv && iv.Variable?.New?.Path?.Any(n => n.ToString() == "OnSkillSlotFocused") == true &&
            c.Parameters.Length == 2 && c.Parameters[0] is EX_InstanceVariable pv &&
            pv.Variable?.New?.Path?.Any(n => n.ToString() == "Skill5") == true);
        var validLetTpl = all.OfType<EX_LetBool>().First(lb =>
            lb.VariableExpression is EX_LocalVariable lv && lv.Variable?.New?.Path?.Any(n => n.ToString() == "CallFunc_IsValid_ReturnValue_5") == true);
        var retTpl = uber.ScriptBytecode.Last(s => s is EX_Return);
        var focusBindTpl = bindings.Value.OfType<StructPropertyData>()
            .First(b => FieldName(b, "DelegatePropertyName") == "OnSkillElementShortFocused" &&
                        FieldName(b, "ComponentPropertyName") == "Skill5");
        var clickBindTpl = bindings.Value.OfType<StructPropertyData>()
            .First(b => FieldName(b, "DelegatePropertyName") == "OnSkillElementShortClicked" &&
                        FieldName(b, "ComponentPropertyName") == "Skill5");

        int finalReturn = uber.ScriptBytecode.ToList().FindLastIndex(s => s is EX_Return);
        var stmts = uber.ScriptBytecode.ToList();
        uint baseOffset = 0;
        for (int i = 0; i < finalReturn; i++) baseOffset += (uint)stmts[i].GetSize(asset);
        uint cur = baseOffset;
        var blocks = new List<KismetExpression>();
        var offsets = new (uint Click, uint Focus)[3];

        for (int n = 6; n <= 8; n++)
        {
            string clickName = $"BndEvt__WBP_GM_AssignedSkills_Skill{n}_K2Node_ComponentBoundEvent_{20 + n * 2}_OnSkillElementShortClicked__DelegateSignature";
            string focusName = $"BndEvt__WBP_GM_AssignedSkills_Skill{n}_K2Node_ComponentBoundEvent_{21 + n * 2}_OnSkillElementShortFocused__DelegateSignature";

            var click = CloneFunction(asset, clickTpl, clickName);
            var focus = CloneFunction(asset, focusTpl, focusName);
            int clickIdx = asset.Exports.Count;
            asset.Exports.Add(click);
            int focusIdx = asset.Exports.Count;
            asset.Exports.Add(focus);
            AddFunctionToClass(asset, cls, click, clickIdx);
            AddFunctionToClass(asset, cls, focus, focusIdx);

            var widgetLocal = LocalVar(asset, uber, "ExtraSlotWidget",
                all.OfType<EX_LocalVariable>().First());
            var clickBlock = new List<KismetExpression>
            {
                new EX_LetObj
                {
                    VariableExpression = CloneK(widgetLocal),
                    AssignmentExpression = GetChildCall(asset, n),
                },
                ClickCall(clickCallTpl, widgetLocal),
                (EX_Return)CloneK(retTpl),
            };
            offsets[n - 6].Click = cur;
            cur += (uint)clickBlock.Sum(x => x.GetSize(asset));
            offsets[n - 6].Focus = cur;
            var focusBlock = new List<KismetExpression>
            {
                new EX_LetObj
                {
                    VariableExpression = CloneK(widgetLocal),
                    AssignmentExpression = GetChildCall(asset, n),
                },
                CloneK(validLetTpl),
                FocusCall(focusCallTpl, widgetLocal),
                (EX_Return)CloneK(retTpl),
            };
            cur += (uint)focusBlock.Sum(x => x.GetSize(asset));
            blocks.AddRange(clickBlock);
            blocks.AddRange(focusBlock);

            // bindings
            var fb = (StructPropertyData)CloneProp(focusBindTpl);
            SetNameProp(asset, fb, "ComponentPropertyName", "Skill" + n);
            SetNameProp(asset, fb, "FunctionNameToBind", focusName);
            bindings.Value = bindings.Value.Append(fb).ToArray();
            var cb = (StructPropertyData)CloneProp(clickBindTpl);
            SetNameProp(asset, cb, "ComponentPropertyName", "Skill" + n);
            SetNameProp(asset, cb, "FunctionNameToBind", clickName);
            bindings.Value = bindings.Value.Append(cb).ToArray();
        }

        stmts.InsertRange(finalReturn, blocks);
        uber.ScriptBytecode = stmts.ToArray();
        for (int n = 6; n <= 8; n++)
        {
            string clickName = $"BndEvt__WBP_GM_AssignedSkills_Skill{n}_K2Node_ComponentBoundEvent_{20 + n * 2}_OnSkillElementShortClicked__DelegateSignature";
            string focusName = $"BndEvt__WBP_GM_AssignedSkills_Skill{n}_K2Node_ComponentBoundEvent_{21 + n * 2}_OnSkillElementShortFocused__DelegateSignature";
            SetEntry(asset, clickName, offsets[n - 6].Click);
            SetEntry(asset, focusName, offsets[n - 6].Focus);
        }
        UpdateOffsets(asset, uber);
        return 18; // 6 functions + 6 bindings + 6 array slots (roughly)
    }

    private static FunctionExport CloneFunction(UAsset asset, FunctionExport tpl, string name)
    {
        var clone = (FunctionExport)tpl.Clone();
        clone.ObjectName = FName.FromString(asset, name);
        clone.LoadedProperties = (tpl.LoadedProperties ?? Array.Empty<FProperty>())
            .Select(p => (FProperty)ShallowClone(p)).ToArray();
        clone.ScriptBytecode = (tpl.ScriptBytecode ?? Array.Empty<KismetExpression>())
            .Select(CloneK).ToArray();
        clone.Data = tpl.Data.Select(CloneProp).ToList();
        return clone;
    }

    private static void AddFunctionToClass(UAsset asset, ClassExport cls, FunctionExport fn, int exportIndex)
    {
        cls.FuncMap.Add(fn.ObjectName, FPackageIndex.FromExport(exportIndex));
        cls.Children = (cls.Children ?? Array.Empty<FPackageIndex>())
            .Append(FPackageIndex.FromExport(exportIndex)).ToArray();
    }

    private static EX_CallMulticastDelegate ClickCall(EX_CallMulticastDelegate tpl, KismetExpression skill)
    {
        var c = (EX_CallMulticastDelegate)CloneK(tpl);
        c.Parameters = new KismetExpression[] { skill };
        return c;
    }

    private static EX_CallMulticastDelegate FocusCall(EX_CallMulticastDelegate tpl, KismetExpression skill)
    {
        var c = (EX_CallMulticastDelegate)CloneK(tpl);
        c.Parameters = new KismetExpression[] { skill, c.Parameters[1] };
        return c;
    }

    private static string FieldName(StructPropertyData st, string name) =>
        st.Value.FirstOrDefault(p => p.Name.ToString() == name) is NamePropertyData n ? n.Value.ToString() : "";

    private static void SetNameProp(UAsset asset, StructPropertyData st, string name, string value)
    {
        var p = st.Value.FirstOrDefault(x => x.Name.ToString() == name) as NamePropertyData
            ?? throw new InvalidDataException("binding field " + name + " missing");
        p.Value = FName.FromString(asset, value);
    }

    private static void SetInt(NormalExport exp, string name, int value)
    {
        if (exp.Data.FirstOrDefault(p => p.Name.ToString() == name) is IntPropertyData p) { p.Value = value; return; }
        exp.Data.Add(new IntPropertyData(FName.FromString(exp.Asset, name)) { Value = value });
    }

    private static void SetObj(NormalExport exp, string name, int exportIndex)
    {
        var value = FPackageIndex.FromRawIndex(exportIndex);
        if (exp.Data.FirstOrDefault(p => p.Name.ToString() == name) is ObjectPropertyData p) { p.Value = value; return; }
        exp.Data.Add(new ObjectPropertyData(FName.FromString(exp.Asset, name)) { Value = value });
    }
}
