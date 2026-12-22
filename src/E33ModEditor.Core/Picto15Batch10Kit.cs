using System.Reflection;
using Newtonsoft.Json.Linq;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.FieldTypes;
using UAssetAPI.Kismet.Bytecode;
using UAssetAPI.Kismet.Bytecode.Expressions;
using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.PropertyTypes.Structs;
using UAssetAPI.UnrealTypes;

namespace E33ModEditor.Core;

/// <summary>
/// Batch 10 of the 1.5 picto update: Free Aim / targeting / encounter / AP
/// specials. Eight rows are built from real vanilla Blueprint donors; five
/// families without a safe vanilla hook are parked (see <see cref="Parked"/>).
/// </summary>
public static class Picto15Batch10Kit
{
    public const string BatchName = "Batch 10 — Free Aim / targeting / encounter / AP specials";

    public static readonly Pictos15Support.PictoSpec[] Specs =
    {
        new("FinisherShot", "Finisher Shot",
            "At exactly 1 AP, Free Aim shots deal 100% more Break damage.",
            10, 2, new[] { "FreeAim", "Break" }, "BP_LU_Weapon_Attack_DamageUpButNoAPGain"),
        new("OverchargedShots", "Overcharged Shots",
            "Free Aim spends all your AP and deals Lightning damage. Each AP spent increases damage by 20%, compounding.",
            25, 2, new[] { "FreeAim", "Damage", "Element" }, "BP_LU_Weapon_Attack_DamageUpButNoAPGain"),
        new("GiantSpecialist", "Giant Specialist",
            "Deal 10% more damage to bosses, but 50% less damage to regular enemies.",
            5, 2, new[] { "Damage" }, "BP_LU_25PercentMoreDamageOnBurnEnemies"),
        new("RegularSpecialist", "Regular Specialist",
            "Deal 10% more damage to regular enemies, but 50% less damage to bosses.",
            5, 1, new[] { "Damage" }, "BP_LU_25PercentMoreDamageOnBurnEnemies"),
        new("StackedOdds", "Stacked Odds",
            "When outnumbered by Nevrons, deal 10% more damage per extra Nevron. When you outnumber Nevrons, deal 10% less damage per extra ally.",
            40, 4, new[] { "Damage" }, "BP_LU_Teamwork"),
        new("EfficientFighter", "Cheap Skate",
            "Using a Skill costing 4 AP or less while at 8 or more AP grants 1 AP.",
            3, 1, new[] { "AP" }, "BP_LU_InflictMarkIfLess4Ap"),
        new("Executioner", "Executioner",
            "Free Aim shots instantly kill non-boss enemies below 30% Health.",
            5, 3, new[] { "FreeAim", "Death", "Damage" }, "BP_LU_FreeAimDamage+25"),
        new("Overdrive", "Overdrive",
            "Skills deal 30% more damage, but cost 50% more AP.",
            25, 2, new[] { "AP", "Damage" }, "BP_LU_APDiscount"),
    };

    public static IEnumerable<(string Id, string DisplayName)> CreatedPictos =>
        Specs.Select(s => (s.Id, s.DisplayName));

    /// <summary>Exact first story Lampmaster fight row (Stone Wave Cliffs, Act 1).</summary>
    public const string OverchargedShotsEnemy = "SC_LampMaster";
    public const string OverchargedShotsId = "OverchargedShots";

    public static readonly string[] Parked =
    {
        "Bodyguard — no safe vanilla hook for the proposed 50% redirect chance or once-per-turn redirected-hit AP gain; vanilla Egide interception redirects 100% of protected allies' attacks deterministically and exposes no redirect event or chance roll.",
        "Quickdraw — requires a real-time aim-mode entry timestamp and once-per-turn Free Aim damage window; no vanilla passive or ShooterComponent hook records aim-entry time or supports the 1-second window without risky shared input/shooter surgery.",
        "Suppressive Fire — requires a Free Aim miss/no-hit event; vanilla FreeAim projectiles expose only hit callbacks (OnFreeAimHit / OnFreeAimProjectileHit), with no miss callback to trigger the 3% all-enemy Slow.",
        "Opening Gambit — per-battle dynamic skill-cost state (first skill free, later skills x4/3) cannot be expressed safely with the static skill-cost modifier stack (re-notifying reapplies/duplicates modifiers) and would require patching the shared SkillState asset outside the safe per-picto clone workflow.",
        "Erase Me — parked: BP_jRPG_Character_Battle_Base.KickCharacterFromBattle is BlueprintCallable and BP_EnemyBattle_Simon calls it, but from an enemy skill action mid-turn; the only automatic passive hook (BPI_OnBattleStart) runs during battle-start roster/buff setup and has no vanilla precedent for synchronously mutating PlayerCharacters there. Vanilla also has no all-allies ApplyBuff helper (only single-ally Sandfall_ApplyBuffToAlly and all-enemy Sandfall_ApplyBuffToAllEnemies), no single vanilla buff combining +33% damage dealt with -10% damage received or stack-count-scaled permanent stacking, and solo/all-EraseMe ordering would depend on BattleManager.CheckBattleEnd during the kick; those custom-buff, ally-loop and fail-safe paths cannot be made safe without untested roster/buff-graph surgery.",
    };

    // ───────────────────────────── Apply ─────────────────────────────

    public static int Apply(string modDir)
    {
        int n = 0;

        CreatePicto(modDir, Spec(0), asset => PatchFinisherShot(asset));
        n++;

        CreatePicto(modDir, Spec(1), asset => PatchOverchargedShots(asset));
        CreateHelperBp(modDir, "BP_LU_SkillsConversionToPhysical", "BP_LU_OverchargedShots_Element",
            PatchOverchargedShotsElement, "Overcharged Shots", "Free Aim damage becomes Lightning.");
        SetBattleBuffs(modDir, Spec(1).Id, new[]
        {
            (Pictos15Support.PassiveGameDir + "/BP_LU_OverchargedShots",
                "BP_LU_OverchargedShots_C"),
            (Pictos15Support.PassiveGameDir + "/BP_LU_OverchargedShots_Element",
                "BP_LU_OverchargedShots_Element_C"),
        });
        n++;
        PinExclusiveDrops(modDir);

        CreatePicto(modDir, Spec(2), asset => PatchSpecialistDamage(asset, giant: true));
        n++;
        CreatePicto(modDir, Spec(3), asset => PatchSpecialistDamage(asset, giant: false));
        n++;

        CreatePicto(modDir, Spec(4), asset => PatchStackedOdds(asset));
        n++;

        CreatePicto(modDir, Spec(5), asset => PatchEfficientFighter(asset));
        n++;
        CreatePicto(modDir, Spec(6), asset => PatchExecutioner(asset));
        n++;

        CreatePicto(modDir, Spec(7), asset => PatchOverdriveCost(asset));
        CreateHelperBp(modDir, "BP_LU_FreeAimDamage+25", "BP_LU_Overdrive_Damage",
            PatchOverdriveDamage, "Overdrive", "Skills deal 30% more damage.");
        SetBattleBuffs(modDir, Spec(7).Id, new[]
        {
            (Pictos15Support.PassiveGameDir + "/BP_LU_Overdrive",
                "BP_LU_Overdrive_C"),
            (Pictos15Support.PassiveGameDir + "/BP_LU_Overdrive_Damage",
                "BP_LU_Overdrive_Damage_C"),
        });
        n++;

        return n;
    }

    private static Pictos15Support.PictoSpec Spec(int i) => Specs[i];

    // ───────────────────────────── creation ─────────────────────────────

    private static UAsset OpenSource(string srcStem)
    {
        var src = FileCopy.FindTablesAsset(srcStem + ".uasset");
        if (srcStem == "BP_LU_SkillsConversionToPhysical")
        {
            var preferred = Path.Combine(EditorPaths.RepoRoot, "work", "tables", "LuminaPassives",
                "Sandfall", "Content", "Gameplay", "Lumina", "Passives_Weapons", srcStem + ".uasset");
            if (File.Exists(preferred)) src = preferred;
        }
        if (src is null)
        {
            PictosCreateKit.EnsureExtracted(srcStem);
            src = FileCopy.FindTablesAsset(srcStem + ".uasset");
        }
        return src is not null
            ? PictosCreateKit.OpenAsset(src)
            : throw new FileNotFoundException("donor BP not found: " + srcStem);
    }

    private static void CreatePicto(string modDir, Pictos15Support.PictoSpec spec, Action<UAsset> patch)
    {
        var bpStem = "BP_LU_" + spec.Id;
        var asset = OpenSource(spec.SourceBp);
        var dest = Path.Combine(modDir, Pictos15Support.PassiveDir, bpStem + ".uasset");
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        PictosCreateKit.RetargetPackage(asset, dest, spec.SourceBp, bpStem);
        patch(asset);
        Pictos15Support.RetargetCdoDisplay(asset, spec.Id, spec.DisplayName, spec.Description);
        asset.Write(dest);
        Pictos15Support.RegisterRows(modDir, spec);
    }

    private static void CreateHelperBp(string modDir, string srcStem, string dstStem,
        Action<UAsset> patch, string displayName, string description)
    {
        var asset = OpenSource(srcStem);
        var dest = Path.Combine(modDir, Pictos15Support.PassiveDir, dstStem + ".uasset");
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        PictosCreateKit.RetargetPackage(asset, dest, srcStem, dstStem);
        patch(asset);
        Pictos15Support.SetCdoText(asset, displayName, description);
        asset.Write(dest);
    }

    private static void SetBattleBuffs(string modDir, string id,
        IReadOnlyList<(string Pkg, string Cls)> buffs)
    {
        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset")
            ?? throw new FileNotFoundException("DT_PassiveEffects");
        var pe = new DataTableEditor(pePath);
        if (!pe.TryGetRow(id, out var row))
            throw new InvalidDataException("DT_PassiveEffects row missing: " + id);
        Pictos15Support.SetBattleBuffs(pe, row, buffs);
        pe.Save(pePath);
    }

    // ───────────────────────────── helpers ─────────────────────────────

    private static FunctionExport Fn(UAsset asset, string name) =>
        asset.Exports.OfType<FunctionExport>().FirstOrDefault(f => f.ObjectName.ToString() == name)
        ?? throw new InvalidDataException($"{asset.Exports.FirstOrDefault()?.ObjectName}: function {name} not found");

    private static FunctionExport FnPrefix(UAsset asset, string prefix) =>
        asset.Exports.OfType<FunctionExport>().FirstOrDefault(f => f.ObjectName.ToString().StartsWith(prefix, StringComparison.Ordinal))
        ?? throw new InvalidDataException($"{asset.Exports.FirstOrDefault()?.ObjectName}: function prefix {prefix} not found");

    private static string PtrLast(KismetPropertyPointer? p) =>
        p?.New?.Path is { Length: > 0 } path ? path[^1].ToString() : "";

    private static string LocalName(KismetExpression? e) =>
        e switch
        {
            EX_LocalVariable lv => PtrLast(lv.Variable),
            EX_LocalOutVariable lo => PtrLast(lo.Variable),
            EX_InstanceVariable iv => PtrLast(iv.Variable),
            EX_StructMemberContext sm => PtrLast(sm.StructMemberExpression),
            _ => "",
        };

    private static KismetPropertyPointer LocalPtr(UAsset asset, FunctionExport fn, string name) =>
        new(new FFieldPath(new[] { FName.FromString(asset, name) },
            FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));

    private static KismetPropertyPointer ClonePtr(KismetPropertyPointer? p) =>
        new(new FFieldPath((p?.New?.Path ?? Array.Empty<FName>()).ToArray(),
            p?.New?.ResolvedOwner ?? FPackageIndex.FromRawIndex(0)));

    private static EX_LocalVariable Var(KismetPropertyPointer p) => new() { Variable = ClonePtr(p) };
    private static EX_LocalOutVariable OutVar(KismetPropertyPointer p) => new() { Variable = ClonePtr(p) };

    private static KismetPropertyPointer ClonePtr(KismetPropertyPointer? p, UAsset asset,
        string? newLast = null, FPackageIndex? newOwner = null)
    {
        var path = (p?.New?.Path ?? Array.Empty<FName>())
            .Select(n => FName.FromString(asset, n.ToString())).ToArray();
        if (newLast is not null)
        {
            if (path.Length == 0) path = new[] { FName.FromString(asset, newLast) };
            else path[^1] = FName.FromString(asset, newLast);
        }
        var owner = newOwner ?? p?.New?.ResolvedOwner ?? FPackageIndex.FromRawIndex(0);
        return new KismetPropertyPointer(new FFieldPath(path, owner));
    }

    private static void EnsureName(UAsset asset, string name)
    {
        var names = asset.GetNameMapIndexList();
        if (!names.Any(n => n?.Value == name)) asset.AddNameReference(FString.FromString(name));
    }

    private static FProperty? FindTemplate(UAsset asset, FunctionExport fn, Func<FProperty, bool> match)
    {
        bool NotParm(FProperty p) => (p.PropertyFlags & EPropertyFlags.CPF_Parm) == 0;
        var own = (fn.LoadedProperties ?? Array.Empty<FProperty>()).FirstOrDefault(p => NotParm(p) && match(p));
        if (own is not null) return own;
        foreach (var f in asset.Exports.OfType<FunctionExport>())
        {
            var p = (f.LoadedProperties ?? Array.Empty<FProperty>()).FirstOrDefault(x => NotParm(x) && match(x));
            if (p is not null) return p;
        }
        return null;
    }

    private static KismetPropertyPointer EnsureLocal(UAsset asset, FunctionExport fn, string name,
        Func<FProperty, bool> match)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (props.Any(p => p.Name.ToString() == name))
            return LocalPtr(asset, fn, name);
        var tpl = FindTemplate(asset, fn, match)
            ?? FindTemplate(asset, fn, p => !(p is FBoolProperty) && !(p is FObjectProperty) && p.ElementSize == 4);
        if (tpl is null)
            throw new InvalidDataException($"{fn.ObjectName}: no local template for {name}");
        var prop = (FProperty)tpl.GetType()
            .GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(tpl, null)!;
        prop.Name = FName.FromString(asset, name);
        prop.PropertyFlags = EPropertyFlags.CPF_None;
        prop.RepIndex = 0;
        prop.ArrayDim = EArrayDim.TArray;
        props.Add(prop);
        fn.LoadedProperties = props.ToArray();
        return LocalPtr(asset, fn, name);
    }

    private static KismetPropertyPointer EnsureIntLocal(UAsset asset, FunctionExport fn, string name) =>
        EnsureTypedLocal(asset, fn, name,
            p => p.SerializedType.ToString() == "IntProperty" && p.ElementSize == 4,
            () => new FGenericProperty
            {
                SerializedType = FName.FromString(asset, "IntProperty"),
                ElementSize = 4,
            });

    private static KismetPropertyPointer EnsureDoubleLocal(UAsset asset, FunctionExport fn, string name) =>
        EnsureTypedLocal(asset, fn, name,
            p => p.SerializedType.ToString() == "DoubleProperty" && p.ElementSize == 8,
            () => new FGenericProperty
            {
                SerializedType = FName.FromString(asset, "DoubleProperty"),
                ElementSize = 8,
            });

    private static KismetPropertyPointer EnsureBoolLocal(UAsset asset, FunctionExport fn, string name) =>
        EnsureTypedLocal(asset, fn, name,
            p => p is FBoolProperty,
            () => new FBoolProperty
            {
                SerializedType = FName.FromString(asset, "BoolProperty"),
                ElementSize = 1,
                FieldSize = 1,
                ByteOffset = 0,
                ByteMask = 1,
                FieldMask = 255,
                NativeBool = true,
            });

    private static KismetPropertyPointer EnsureObjectLocal(UAsset asset, FunctionExport fn, string name,
        FPackageIndex? propertyClass = null)
    {
        var existing = (fn.LoadedProperties ?? Array.Empty<FProperty>())
            .FirstOrDefault(p => p.Name.ToString() == name);
        if (existing is null)
        {
            var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
            var op = new FObjectProperty
            {
                Name = FName.FromString(asset, name),
                SerializedType = FName.FromString(asset, "ObjectProperty"),
                ElementSize = 8,
                ArrayDim = EArrayDim.TArray,
                PropertyFlags = EPropertyFlags.CPF_None,
                RepIndex = 0,
                PropertyClass = propertyClass ?? FPackageIndex.FromRawIndex(0),
            };
            props.Add(op);
            fn.LoadedProperties = props.ToArray();
        }
        else if (propertyClass is not null && existing is FObjectProperty eop)
        {
            eop.PropertyClass = propertyClass;
        }
        return LocalPtr(asset, fn, name);
    }

    private static KismetPropertyPointer EnsureTypedLocal(UAsset asset, FunctionExport fn, string name,
        Func<FProperty, bool> match, Func<FProperty> factory)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (props.Any(p => p.Name.ToString() == name))
            return LocalPtr(asset, fn, name);
        var tpl = FindTemplate(asset, fn, match);
        FProperty prop;
        if (tpl is not null)
        {
            prop = (FProperty)tpl.GetType()
                .GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(tpl, null)!;
        }
        else
        {
            prop = factory();
        }
        prop.Name = FName.FromString(asset, name);
        prop.PropertyFlags = EPropertyFlags.CPF_None;
        prop.RepIndex = 0;
        prop.ArrayDim = EArrayDim.TArray;
        props.Add(prop);
        fn.LoadedProperties = props.ToArray();
        return LocalPtr(asset, fn, name);
    }

    private static FPackageIndex EnsureClassImport(UAsset asset, string packagePath, string cls)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
            if (asset.Imports[i].ObjectName.ToString() == cls) return FPackageIndex.FromImport(i);
        return LuneSkillsKit.EnsureObjectImport(asset, packagePath, cls, "BlueprintGeneratedClass", "/Script/Engine");
    }

    private static FPackageIndex EnsureEngineFunction(UAsset asset, string library, string functionName)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() != functionName || !imp.OuterIndex.IsImport()) continue;
            if (asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1].ObjectName.ToString() == library)
                return FPackageIndex.FromImport(i);
        }
        int tmpl = -1;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (!imp.OuterIndex.IsImport()) continue;
            if (asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1].ObjectName.ToString() != library) continue;
            if (imp.ClassName.ToString() != "Function") continue;
            tmpl = i;
            break;
        }
        if (tmpl >= 0)
        {
            var src = asset.Imports[tmpl];
            EnsureName(asset, functionName);
            return asset.AddImport(new Import(src.ClassPackage.ToString(), "Object",
                src.OuterIndex, functionName, false, asset));
        }
        FPackageIndex? enginePkg = null, lib = null;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == "/Script/Engine" && imp.ClassName.ToString() == "Package")
                enginePkg = FPackageIndex.FromImport(i);
            if (imp.ObjectName.ToString() == library && imp.ClassName.ToString() == "Class")
                lib = FPackageIndex.FromImport(i);
        }
        enginePkg ??= asset.AddImport(new Import("/Script/CoreUObject", "Package",
            FPackageIndex.FromRawIndex(0), "/Script/Engine", false, asset));
        lib ??= asset.AddImport(new Import("/Script/CoreUObject", "Class", enginePkg, library, false, asset));
        EnsureName(asset, functionName);
        return asset.AddImport(new Import("/Script/CoreUObject", "Object", lib, functionName, false, asset));
    }

    /// <summary>
    /// Native function whitelist. UAssetAPI happily serializes any import
    /// name, so a typo (e.g. Max_DoubleDouble, which does not exist in
    /// KismetMathLibrary — vanilla uses FMax) would only fail in-game. Both
    /// creation (MathFn/EngineFn) and Verify reject names/libraries outside
    /// this table.
    /// </summary>
    private static readonly Dictionary<string, HashSet<string>> ValidNativeFunctions = new(StringComparer.Ordinal)
    {
        ["KismetMathLibrary"] = new(StringComparer.Ordinal)
        {
            "SelectFloat", "SelectInt", "Conv_IntToDouble", "Conv_Int64ToDouble", "Conv_DoubleToFloat",
            "Add_DoubleDouble", "Subtract_DoubleDouble", "Multiply_DoubleDouble", "Divide_DoubleDouble",
            "EqualEqual_ByteByte", "NotEqual_ByteByte", "EqualEqual_IntInt", "EqualEqual_DoubleDouble",
            "NotEqual_DoubleDouble", "Greater_IntInt", "GreaterEqual_IntInt", "Less_IntInt",
            "LessEqual_IntInt", "Greater_DoubleDouble", "GreaterEqual_DoubleDouble", "Less_DoubleDouble",
            "LessEqual_DoubleDouble", "BooleanAND", "BooleanOR", "Not_PreBool", "FMax", "FMin",
            "Add_IntInt", "Subtract_IntInt", "EqualEqual_ObjectObject",
        },
        ["KismetSystemLibrary"] = new(StringComparer.Ordinal)
        {
            "SetIntPropertyByName", "SetBoolPropertyByName", "IsValid",
        },
        ["KismetArrayLibrary"] = new(StringComparer.Ordinal)
        {
            "Array_Length", "Array_Get", "Array_Add", "Array_RemoveItem", "Array_GetByRef",
            "Array_Contains", "Array_IsValidIndex",
        },
        ["GameplayStatics"] = new(StringComparer.Ordinal) { "SpawnObject" },
        ["BlueprintMapLibrary"] = new(StringComparer.Ordinal) { "Map_Values", "Map_Find" },
        ["SandfallBlueprintHelpers"] = new(StringComparer.Ordinal) { "GetDataTableRowFromName" },
        ["ModifierStack_Float"] = new(StringComparer.Ordinal) { "AddModifier" },
    };

    private static FPackageIndex MathFn(UAsset asset, string name)
    {
        if (!ValidNativeFunctions["KismetMathLibrary"].Contains(name))
            throw new InvalidDataException("invalid KismetMathLibrary function: " + name);
        try { return LuneSkillsKit.EnsureKismetMathFn(asset, name); }
        catch (InvalidDataException)
        {
            return EnsureEngineFunction(asset, "KismetMathLibrary", name);
        }
    }

    private static FPackageIndex EngineFn(UAsset asset, string library, string functionName)
    {
        if (!ValidNativeFunctions.TryGetValue(library, out var allowed) || !allowed.Contains(functionName))
            throw new InvalidDataException($"invalid {library} function: {functionName}");
        return EnsureEngineFunction(asset, library, functionName);
    }

    private static KismetExpression CallMath(UAsset asset, string fn, params KismetExpression[] args) =>
        new EX_CallMath { StackNode = MathFn(asset, fn), Parameters = args };

    private static EX_Context CallVF(UAsset asset, KismetExpression receiver, string name,
        params KismetExpression[] parameters)
    {
        EnsureName(asset, name);
        return new EX_Context
        {
            ObjectExpression = receiver,
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, name),
                Parameters = parameters,
            },
        };
    }

    private static EX_Context ReadProp(UAsset asset, KismetExpression receiver, KismetPropertyPointer ptr) =>
        new()
        {
            ObjectExpression = receiver,
            RValuePointer = ClonePtr(ptr, asset),
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(ptr, asset) },
        };

    private static T FindExpr<T>(IEnumerable<KismetExpression> stmts, Func<T, bool> match) where T : KismetExpression
    {
        T? hit = null;
        MayhemFixKit.Walk(stmts, e =>
        {
            if (hit is null && e is T t && match(t)) hit = t;
        });
        return hit ?? throw new InvalidDataException("expected kismet expression not found: " + typeof(T).Name);
    }

    private static T FindStmt<T>(FunctionExport fn, Func<T, bool> match) where T : KismetExpression =>
        fn.ScriptBytecode!.OfType<T>().FirstOrDefault(match)
        ?? throw new InvalidDataException($"{fn.ObjectName}: expected statement {typeof(T).Name} not found");

    private static KismetPropertyPointer DamageReasonPtr(UAsset asset)
    {
        EnsureName(asset, "DamageReason");
        var owner = EnsureClassImport(asset, "/Game/Gameplay/Battle/BP_BattleDamages", "BP_BattleDamages_C");
        return new KismetPropertyPointer(new FFieldPath(new[] { FName.FromString(asset, "DamageReason") }, owner));
    }

    // ───────────────────────────── Finisher Shot ─────────────────────────────

    private static void PatchFinisherShot(UAsset asset)
    {
        // ProcessAPChange: remember whether this Free Aim shot was fired at 1 AP.
        // The hit resolves after AP payment, so the flag must be captured on the
        // AP deduction event (reason 6), not read at damage time.
        var apFn = Fn(asset, "ProcessAPChange");
        var newAp = LocalPtr(asset, apFn, "NewAPAmount");
        var prevAp = LocalPtr(asset, apFn, "PreviousAPAmount");
        var reason = LocalPtr(asset, apFn, "ChangeReason");
        var hasChanged = LocalPtr(asset, apFn, "HasChanged");
        var changedValue = LocalPtr(asset, apFn, "ChangedValue");
        var reasonCond = EnsureBoolLocal(asset, apFn, "FinisherIsFreeAimAp");
        var prevOne = EnsureBoolLocal(asset, apFn, "FinisherPrevApOne");
        EnsureName(asset, "StackCount");
        var buffInstClass = EnsureClassImport(asset,
            "/Game/Gameplay/Buffs/BP_BattleBuffInstance", "BP_BattleBuffInstance_C");
        KismetPropertyPointer StackCountPtr() => new(new FFieldPath(
            new[] { FName.FromString(asset, "StackCount") }, buffInstClass));
        // Direct property write on Self (no reflection lookup / new class field).
        var setFlag = new EX_Let
        {
            Value = ClonePtr(StackCountPtr(), asset),
            Variable = new EX_InstanceVariable { Variable = StackCountPtr() },
            Expression = CallMath(asset, "SelectInt", new EX_IntConst { Value = 1 }, new EX_IntConst { Value = 2 }, Var(prevOne)),
        };
        var skip = new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = Var(reasonCond) };
        var apStmts = new List<KismetExpression>
        {
            // Preserve the base BuffInstance contract: default to no AP rewrite.
            new EX_LetBool { VariableExpression = OutVar(hasChanged), AssignmentExpression = new EX_False() },
            new EX_Let { Value = ClonePtr(changedValue), Variable = OutVar(changedValue), Expression = Var(newAp) },
            new EX_LetBool
            {
                VariableExpression = Var(reasonCond),
                AssignmentExpression = CallMath(asset, "EqualEqual_ByteByte", Var(reason), new EX_ByteConst { Value = 6 }),
            },
            skip,
            new EX_LetBool
            {
                VariableExpression = Var(prevOne),
                AssignmentExpression = CallMath(asset, "EqualEqual_IntInt", Var(prevAp), new EX_IntConst { Value = 1 }),
            },
            setFlag,
            new EX_Return { ReturnExpression = new EX_Nothing() },
            new EX_EndOfScript(),
        };
        apFn.ScriptBytecode = apStmts.ToArray();
        uint off = 0, target = 0;
        foreach (var s in apStmts)
        {
            if (s is EX_Return) target = off;
            off += (uint)s.GetSize(asset);
        }
        skip.CodeOffset = target;
        MayhemFixKit.RecalcContextSkips(asset, apFn);
        PartyFiveKit.VerifyJumps(asset, apFn);

        // ProcessDealtRawDamages: Free Aim Break damage ×2 when the shot was
        // fired at exactly 1 AP, plus the standard passive proc notification.
        var fn = Fn(asset, "ProcessDealtRawDamages");
        var bd = LocalPtr(asset, fn, "BattleDamages");
        var outPtr = LocalPtr(asset, fn, "Out");
        var flagLocal = EnsureIntLocal(asset, fn, "FinisherShotFlag");
        var reasonLocal = EnsureBoolLocal(asset, fn, "FinisherIsFreeAim");
        var flagEq = EnsureBoolLocal(asset, fn, "FinisherFlagOne");
        var cond = EnsureBoolLocal(asset, fn, "FinisherCond");
        EnsureName(asset, "Finisher Shot");
        // Read the inherited StackCount property directly from Self.
        var getStack = new EX_Let
        {
            Value = ClonePtr(flagLocal),
            Variable = Var(flagLocal),
            Expression = new EX_InstanceVariable { Variable = StackCountPtr() },
        };
        var reasonRead = ReadProp(asset, OutVar(bd), DamageReasonPtr(asset));
        var addBreak = CallVF(asset, OutVar(bd), "AddBreakBarDamageMultiplier",
            new EX_DoubleConst { Value = 2.0 }, new EX_StringConst { Value = "Finisher Shot" });
        var libCdo = EnsureCdoImport(asset,
            "/Game/jRPGTemplate/Blueprints/Basics/FL_jRPG_CustomFunctionLibrary",
            "FL_jRPG_CustomFunctionLibrary_C",
            "Default__FL_jRPG_CustomFunctionLibrary_C");
        var notify = CallVF(asset, new EX_ObjectConst { Value = libCdo }, "NotifyLuminaPassiveEffectBuff",
            new EX_Self(), new EX_Self());
        var skip2 = new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = Var(cond) };
        var stmts = new List<KismetExpression>
        {
            getStack,
            new EX_LetBool
            {
                VariableExpression = Var(reasonLocal),
                AssignmentExpression = CallMath(asset, "EqualEqual_ByteByte", reasonRead, new EX_ByteConst { Value = 3 }),
            },
            new EX_LetBool
            {
                VariableExpression = Var(flagEq),
                AssignmentExpression = CallMath(asset, "EqualEqual_IntInt", Var(flagLocal), new EX_IntConst { Value = 1 }),
            },
            new EX_LetBool
            {
                VariableExpression = Var(cond),
                AssignmentExpression = CallMath(asset, "BooleanAND", Var(reasonLocal), Var(flagEq)),
            },
            skip2,
            addBreak,
            notify,
            new EX_LetBool { VariableExpression = OutVar(outPtr), AssignmentExpression = new EX_False() },
            new EX_Return { ReturnExpression = new EX_Nothing() },
            new EX_EndOfScript(),
        };
        fn.ScriptBytecode = stmts.ToArray();
        uint off2 = 0, outOff = 0;
        foreach (var s in stmts)
        {
            if (s is EX_LetBool lb && LocalName(lb.VariableExpression) == "Out") outOff = off2;
            off2 += (uint)s.GetSize(asset);
        }
        skip2.CodeOffset = outOff;
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    private static FPackageIndex EnsureCdoImport(UAsset asset, string packagePath, string className, string cdoName)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
            if (asset.Imports[i].ObjectName.ToString() == cdoName)
                return FPackageIndex.FromImport(i);
        EnsureClassImport(asset, packagePath, className);
        FPackageIndex? pkg = null;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == packagePath && imp.ClassName.ToString() == "Package")
            {
                pkg = FPackageIndex.FromImport(i);
                break;
            }
        }
        pkg ??= asset.AddImport(new Import("/Script/CoreUObject", "Package",
            FPackageIndex.FromRawIndex(0), packagePath, false, asset));
        return asset.AddImport(new Import(packagePath, className, pkg, cdoName, false, asset));
    }

    // ───────────────────────────── Overcharged Shots ─────────────────────────────

    private static void PatchOverchargedShots(UAsset asset)
    {
        // ProcessAPChange: on the regular Free Aim AP deduction (reason 6),
        // store N = PreviousAPAmount in StackCount and consume all AP.
        var apFn = Fn(asset, "ProcessAPChange");
        var prevAp = LocalPtr(asset, apFn, "PreviousAPAmount");
        var reason = LocalPtr(asset, apFn, "ChangeReason");
        var hasChanged = LocalPtr(asset, apFn, "HasChanged");
        var changedValue = LocalPtr(asset, apFn, "ChangedValue");
        var eqCond = EnsureBoolLocal(asset, apFn, "OverchargedIsFreeAimAp");
        EnsureName(asset, "StackCount");
        EnsureName(asset, "SetIntPropertyByName");
        EnsureName(asset, "FreeAim Shot");
        var setStackFn = EngineFn(asset, "KismetSystemLibrary", "SetIntPropertyByName");
        var setStackCall = new EX_CallMath
        {
            StackNode = setStackFn,
            Parameters = new KismetExpression[]
            {
                new EX_Self(),
                new EX_NameConst { Value = FName.FromString(asset, "StackCount") },
                Var(prevAp),
            },
        };
        var skip = new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = Var(eqCond) };
        var apStmts = new List<KismetExpression>
        {
            new EX_LetBool
            {
                VariableExpression = Var(eqCond),
                AssignmentExpression = CallMath(asset, "EqualEqual_ByteByte", Var(reason), new EX_ByteConst { Value = 6 }),
            },
            skip,
            setStackCall,
            new EX_LetBool { VariableExpression = OutVar(hasChanged), AssignmentExpression = new EX_True() },
            new EX_Let { Value = changedValue, Variable = OutVar(changedValue), Expression = new EX_IntConst { Value = 0 } },
            new EX_Return { ReturnExpression = new EX_Nothing() },
            new EX_EndOfScript(),
        };
        apFn.ScriptBytecode = apStmts.ToArray();
        uint off = 0, targetOff = 0;
        foreach (var s in apStmts)
        {
            if (s is EX_Return) targetOff = off;
            off += (uint)s.GetSize(asset);
        }
        skip.CodeOffset = targetOff;
        MayhemFixKit.RecalcContextSkips(asset, apFn);
        PartyFiveKit.VerifyJumps(asset, apFn);

        // ProcessDealtRawDamages: Free Aim damage ×1.2^StackCount, direct multiplier.
        var fn = Fn(asset, "ProcessDealtRawDamages");
        var bd = LocalPtr(asset, fn, "BattleDamages");
        var outPtr = LocalPtr(asset, fn, "Out");
        var stackLocal = EnsureIntLocal(asset, fn, "OverchargedStack");
        var reasonLocal = EnsureBoolLocal(asset, fn, "OverchargedIsFreeAim");
        EnsureName(asset, "GetStackCount");
        var getStackStmt = new EX_LocalVirtualFunction
        {
            VirtualFunctionName = FName.FromString(asset, "GetStackCount"),
            Parameters = new KismetExpression[] { Var(stackLocal) },
        };
        var reasonRead = ReadProp(asset, OutVar(bd), DamageReasonPtr(asset));
        KismetExpression powExpr = new EX_DoubleConst { Value = 1.0 };
        for (int n = 21; n >= 1; n--)
        {
            powExpr = new EX_CallMath
            {
                StackNode = MathFn(asset, "SelectFloat"),
                Parameters = new KismetExpression[]
                {
                    new EX_DoubleConst { Value = Math.Pow(1.2, n) },
                    powExpr,
                    new EX_CallMath
                    {
                        StackNode = MathFn(asset, "EqualEqual_IntInt"),
                        Parameters = new KismetExpression[] { Var(stackLocal), new EX_IntConst { Value = n } },
                    },
                },
            };
        }
        // AP is capped at 21 in normal play, but clamp >21 to the 1.2^21
        // ceiling instead of falling through to the 1.0 fallback.
        powExpr = new EX_CallMath
        {
            StackNode = MathFn(asset, "SelectFloat"),
            Parameters = new KismetExpression[]
            {
                new EX_DoubleConst { Value = Math.Pow(1.2, 21) },
                powExpr,
                new EX_CallMath
                {
                    StackNode = MathFn(asset, "Greater_IntInt"),
                    Parameters = new KismetExpression[] { Var(stackLocal), new EX_IntConst { Value = 21 } },
                },
            },
        };
        var newStmts = new List<KismetExpression>
        {
            getStackStmt,
            new EX_LetBool
            {
                VariableExpression = Var(reasonLocal),
                AssignmentExpression = CallMath(asset, "EqualEqual_ByteByte", reasonRead, new EX_ByteConst { Value = 3 }),
            },
        };
        var skip2 = new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = Var(reasonLocal) };
        newStmts.Add(skip2);
        AddDamageModifierBlock(asset, fn, newStmts, type: 2, multiplierExpr: powExpr);
        newStmts.Add(new EX_LetBool { VariableExpression = OutVar(outPtr), AssignmentExpression = new EX_False() });
        newStmts.Add(new EX_Return { ReturnExpression = new EX_Nothing() });
        newStmts.Add(new EX_EndOfScript());
        fn.ScriptBytecode = newStmts.ToArray();
        // JumpIfNot skips the whole modifier block to Out=false.
        uint off2 = 0;
        foreach (var s in newStmts)
        {
            if (s is EX_LetBool lb && LocalName(lb.VariableExpression) == "Out") { skip2.CodeOffset = off2; break; }
            off2 += (uint)s.GetSize(asset);
        }
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    private static void PatchOverchargedShotsElement(UAsset asset)
    {
        var fn = Fn(asset, "ProcessAttackElement");
        var stmts = fn.ScriptBytecode!;
        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);
        var cm = FindExpr<EX_CallMath>(stmts, c => c.StackNode.IsImport()
            && asset.Imports[Math.Abs(c.StackNode.Index) - 1].ObjectName.ToString() == "EqualEqual_ByteByte"
            && c.Parameters.Length == 2 && c.Parameters[1] is EX_ByteConst bc && bc.Value == 1);
        ((EX_ByteConst)cm.Parameters[1]).Value = 3;
        RemapFunctionAndUber(asset, fn, oldStarts,
            Enumerable.Range(0, stmts.Length).ToArray(), fn, isUber: false);
        bool patched = false;
        foreach (var exp in asset.Exports.OfType<NormalExport>())
            if (exp.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal))
                foreach (var p in exp.Data)
                    if (p is EnumPropertyData e && e.Name.ToString() == "NewElement")
                    { e.Value = new FName(asset, "NewEnumerator2"); patched = true; }
        if (!patched) throw new InvalidDataException("OverchargedShots element: NewElement not found");
    }

    // ───────────────────────────── damage modifier helper ─────────────────────────────

    private static void AddDamageModifierBlock(UAsset asset, FunctionExport fn,
        List<KismetExpression> target, byte type, KismetExpression multiplierExpr)
    {
        var oldStmts = fn.ScriptBytecode!;
        var typeTpl = FindStmt<EX_Let>(fn, l => LocalName(l.Variable).Contains("Type_17_"));
        var valueTpl = FindStmt<EX_Let>(fn, l => LocalName(l.Variable).Contains("Value_8_"));
        var affTpl = FindStmt<EX_LetBool>(fn, l => LocalName(l.VariableExpression).StartsWith("AffectsBaseDamages_"));
        var reasonTpl = FindStmt<EX_Let>(fn, l => LocalName(l.Variable).StartsWith("Reason_6_"));
        var addTpl = FindStmt<EX_Context>(fn, c => c.ContextExpression is EX_LocalVirtualFunction vf
            && vf.VirtualFunctionName.ToString() == "AddDamageModifier");
        var notifyTpl = FindExpr<EX_Context>(oldStmts, c => c.ContextExpression is EX_LocalVirtualFunction vf
            && vf.VirtualFunctionName.ToString() == "NotifyLuminaPassiveEffectBuff");
        var typeLet = (EX_Let)MayhemFixKit.CloneKismet(typeTpl);
        typeLet.Expression = new EX_ByteConst { Value = type };
        var valueLet = (EX_Let)MayhemFixKit.CloneKismet(valueTpl);
        valueLet.Expression = multiplierExpr;
        target.Add(typeLet);
        target.Add(valueLet);
        target.Add((EX_LetBool)MayhemFixKit.CloneKismet(affTpl));
        target.Add((EX_Let)MayhemFixKit.CloneKismet(reasonTpl));
        target.Add((EX_Context)MayhemFixKit.CloneKismet(addTpl));
        target.Add((EX_Context)MayhemFixKit.CloneKismet(notifyTpl));
    }

    // ───────────────────────────── Giant / Regular Specialist ─────────────────────────────

    /// <summary>
    /// Boss partition shared by Giant Specialist, Regular Specialist and
    /// Executioner, mirroring Batch 02's boss gate: a target is a boss when
    /// <c>AC_jRPG_CharacterBattleStats.IsBoss</c> is true OR its archetype is
    /// one of these seven assets. This catches Elite/Strong/Petank rows that
    /// carry IsBoss=true without an archetype path. Every other target
    /// (including non-IsBoss Elite/Strong/Petank) counts as regular.
    /// </summary>
    private static readonly string[] BossArchetypePaths =
    {
        "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_Boss.BP_DataAsset_Archetype_Boss",
        "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_Boss_NoAchievement.BP_DataAsset_Archetype_Boss_NoAchievement",
        "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_Alpha.BP_DataAsset_Archetype_Alpha",
        "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_SuperBoss.BP_DataAsset_Archetype_SuperBoss",
        "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_OPBoss.BP_DataAsset_Archetype_OPBoss",
        "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_HardOnly_Boss.BP_DataAsset_Archetype_HardOnly_Boss",
        "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_HardOnly_OPBoss.BP_DataAsset_Archetype_HardOnly_OPBoss",
    };

    /// <summary>Append target-stat reads and return the combined IsBoss/archetype boolean.</summary>
    private static KismetExpression BuildBossGate(UAsset asset, FunctionExport fn,
        KismetPropertyPointer targetLocal, List<KismetExpression> stmts, string prefix)
    {
        var statsClass = EnsureClassImport(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats",
            "AC_jRPG_CharacterBattleStats_C");
        EnsureName(asset, "IsBoss");
        EnsureName(asset, "IsOfArchetype");
        var isBossPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "IsBoss") }, statsClass));
        var isBossLocal = EnsureBoolLocal(asset, fn, prefix + "IsBoss");
        stmts.Add(new EX_LetBool
        {
            VariableExpression = Var(isBossLocal),
            AssignmentExpression = ReadProp(asset, Var(targetLocal), isBossPtr),
        });
        KismetExpression boss = Var(isBossLocal);
        for (int i = 0; i < BossArchetypePaths.Length; i++)
        {
            var local = EnsureBoolLocal(asset, fn, prefix + "Arch" + i);
            stmts.Add(new EX_LetBool
            {
                VariableExpression = Var(local),
                AssignmentExpression = new EX_Context
                {
                    ObjectExpression = Var(targetLocal),
                    RValuePointer = ClonePtr(local),
                    ContextExpression = new EX_LocalVirtualFunction
                    {
                        VirtualFunctionName = FName.FromString(asset, "IsOfArchetype"),
                        Parameters = new KismetExpression[]
                        {
                            new EX_SoftObjectConst { Value = new EX_StringConst { Value = BossArchetypePaths[i] } },
                        },
                    },
                },
            });
            boss = CallMath(asset, "BooleanOR", boss, Var(local));
        }
        return boss;
    }

    private static void PatchSpecialistDamage(UAsset asset, bool giant)
    {
        var fn = Fn(asset, "ProcessDealtRawDamages");
        var bd = LocalPtr(asset, fn, "BattleDamages");
        var outPtr = LocalPtr(asset, fn, "Out");
        var targetLocal = LocalPtr(asset, fn, "CallFunc_GetTargetCharacter_NewParam");
        EnsureName(asset, "GetTargetCharacter");
        var getTarget = CallVF(asset, OutVar(bd), "GetTargetCharacter", Var(targetLocal));
        var stmts = new List<KismetExpression> { getTarget };
        var boss = BuildBossGate(asset, fn, targetLocal, stmts, "SpecialistBoss");
        var valueExpr = new EX_CallMath
        {
            StackNode = MathFn(asset, "SelectFloat"),
            Parameters = new KismetExpression[]
            {
                new EX_DoubleConst { Value = giant ? 1.10 : 0.50 },
                new EX_DoubleConst { Value = giant ? 0.50 : 1.10 },
                boss,
            },
        };
        AddDamageModifierBlock(asset, fn, stmts, type: 2, multiplierExpr: valueExpr);
        stmts.Add(new EX_LetBool { VariableExpression = OutVar(outPtr), AssignmentExpression = new EX_False() });
        stmts.Add(new EX_Return { ReturnExpression = new EX_Nothing() });
        stmts.Add(new EX_EndOfScript());
        fn.ScriptBytecode = stmts.ToArray();
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    // ───────────────────────────── Stacked Odds ─────────────────────────────

    private static void PatchStackedOdds(UAsset asset)
    {
        var fn = Fn(asset, "ProcessDealtRawDamages");
        var old = fn.ScriptBytecode!;
        var bmRef = FindExpr<EX_Context>(old, c =>
            c.ContextExpression is EX_InstanceVariable iv && PtrLast(iv.Variable) == "BattleManagerReference");
        var bmCls = EnsureClassImport(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_BattleManager", "AC_jRPG_BattleManager_C");
        EnsureName(asset, "Enemies");
        EnsureName(asset, "PlayerCharacters");
        var playersPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "PlayerCharacters") }, bmCls));
        var enemyPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "Enemies") }, bmCls));
        var enemyRead = ReadProp(asset, (KismetExpression)MayhemFixKit.CloneKismet(bmRef), enemyPtr);
        var playerReadClone = ReadProp(asset, (KismetExpression)MayhemFixKit.CloneKismet(bmRef), playersPtr);
        var lenCtxTpl = FindExpr<EX_Context>(old, c => c.ContextExpression is EX_FinalFunction ff
            && ff.StackNode != null && ff.StackNode.IsImport()
            && asset.Imports[Math.Abs(ff.StackNode.Index) - 1].ObjectName.ToString() == "Array_Length");
        var eLocal = EnsureIntLocal(asset, fn, "StackedOddsEnemies");
        var nLocal = EnsureIntLocal(asset, fn, "StackedOddsAllies");
        EX_Context MakeLen(EX_Context tpl, KismetExpression array, KismetPropertyPointer resultLocal)
        {
            var c = (EX_Context)MayhemFixKit.CloneKismet(tpl);
            c.RValuePointer = ClonePtr(resultLocal);
            var ff = (EX_FinalFunction)c.ContextExpression;
            ff.Parameters = new KismetExpression[] { array };
            return c;
        }
        var lenE = MakeLen(lenCtxTpl, enemyRead, eLocal);
        var lenN = MakeLen(lenCtxTpl, playerReadClone, nLocal);
        var outPtr = LocalPtr(asset, fn, "Out");
        KismetExpression ed = new EX_CallMath { StackNode = MathFn(asset, "Conv_IntToDouble"), Parameters = new[] { Var(eLocal) } };
        KismetExpression nd = new EX_CallMath { StackNode = MathFn(asset, "Conv_IntToDouble"), Parameters = new[] { Var(nLocal) } };
        KismetExpression nsafe = CallMath(asset, "FMax", nd, new EX_DoubleConst { Value = 1.0 });
        KismetExpression esafe = CallMath(asset, "FMax", ed, new EX_DoubleConst { Value = 1.0 });
        KismetExpression pos = CallMath(asset, "Add_DoubleDouble", new EX_DoubleConst { Value = 1.0 },
            CallMath(asset, "Multiply_DoubleDouble",
                CallMath(asset, "Divide_DoubleDouble", ed, nsafe), new EX_DoubleConst { Value = 0.10 }));
        KismetExpression neg = CallMath(asset, "Subtract_DoubleDouble", new EX_DoubleConst { Value = 1.0 },
            CallMath(asset, "Multiply_DoubleDouble",
                CallMath(asset, "Divide_DoubleDouble", nd, esafe), new EX_DoubleConst { Value = 0.10 }));
        KismetExpression formula = new EX_CallMath
        {
            StackNode = MathFn(asset, "SelectFloat"),
            Parameters = new KismetExpression[]
            {
                pos, neg, CallMath(asset, "GreaterEqual_DoubleDouble", ed, nd),
            },
        };
        KismetExpression guardE = new EX_CallMath
        {
            StackNode = MathFn(asset, "SelectFloat"),
            Parameters = new KismetExpression[]
            {
                formula, new EX_DoubleConst { Value = 1.0 },
                CallMath(asset, "Greater_DoubleDouble", ed, new EX_DoubleConst { Value = 0.0 }),
            },
        };
        KismetExpression valueExpr = new EX_CallMath
        {
            StackNode = MathFn(asset, "SelectFloat"),
            Parameters = new KismetExpression[]
            {
                guardE, new EX_DoubleConst { Value = 1.0 },
                CallMath(asset, "Greater_DoubleDouble", nd, new EX_DoubleConst { Value = 0.0 }),
            },
        };
        var stmts = new List<KismetExpression>
        {
            new EX_Let { Value = ClonePtr(eLocal), Variable = Var(eLocal), Expression = lenE },
            new EX_Let { Value = ClonePtr(nLocal), Variable = Var(nLocal), Expression = lenN },
        };
        AddDamageModifierBlock(asset, fn, stmts, type: 2, multiplierExpr: valueExpr);
        stmts.Add(new EX_LetBool { VariableExpression = OutVar(outPtr), AssignmentExpression = new EX_False() });
        stmts.Add(new EX_Return { ReturnExpression = new EX_Nothing() });
        stmts.Add(new EX_EndOfScript());
        fn.ScriptBytecode = stmts.ToArray();
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    // ───────────────────────────── Cheap Skate (ID: EfficientFighter) ─────────────────────────────

    /// <summary>
    /// Wraps the vanilla OnSkillPreExecution skill-cost gate with
    /// <c>TargetCharacterStats.GetCurrentAP() &gt;= 8</c> and moves the donor's
    /// cost gate from 3 to 4 AP, then replaces the donor's per-enemy Mark loop
    /// with <c>GainAP(1, 9)</c> on the wearer. The display name is Cheap Skate;
    /// the internal ID remains EfficientFighter for save compatibility.
    /// Timing: OnSkillPreExecution fires before AP is paid, and the check uses
    /// effective GetSkillCost() &lt;= 4. It fires on every qualifying Skill
    /// (not once/turn); 0-cost Skills can therefore loop (GainAP 1 / cost 0)
    /// up to the game's 21 AP cap. The original donor Mark loop bytecode
    /// (statements 2..19, unreachable after the condition rewrite) is deleted
    /// and all live ubergraph entry/jump offsets are remapped.
    /// </summary>
    private static void PatchEfficientFighter(UAsset asset)
    {
        var uber = FnPrefix(asset, "ExecuteUbergraph_");
        var orig = uber.ScriptBytecode!.ToList();
        var oldStarts = PartyFiveKit.StatementStarts(asset, orig);
        int oldCount = orig.Count;
        int origBoolAnd = orig.FindIndex(s => s is EX_LetBool lb
            && LocalName(lb.VariableExpression) == "CallFunc_BooleanAND_ReturnValue");
        if (origBoolAnd < 20) throw new InvalidDataException("EfficientFighter: condition block not found");
        if (orig[2] is not EX_PushExecutionFlow || orig[3] is not EX_LetObj
            || orig[15] is not EX_PopExecutionFlow || orig[19] is not EX_Jump)
            throw new InvalidDataException("EfficientFighter: donor Mark loop shape changed");
        bool markedSpawn = false;
        MayhemFixKit.Walk(new[] { orig[3] }, e =>
        {
            if (e is EX_ObjectConst oc && oc.Value.IsImport()
                && asset.Imports[Math.Abs(oc.Value.Index) - 1].ObjectName.ToString() == "BP_BattleBuff_Marked_C")
                markedSpawn = true;
        });
        if (!markedSpawn) throw new InvalidDataException("EfficientFighter: donor Mark loop not found");

        // Raise the donor's effective skill-cost gate from 3 AP to 4 AP.
        bool costPatched = false;
        foreach (var st in orig)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (costPatched || e is not EX_CallMath cm) return;
                if (ImportObjName(asset, cm.StackNode) != "LessEqual_IntInt") return;
                if (cm.Parameters.Length != 2 || cm.Parameters[1] is not EX_IntConst ic) return;
                if (ic.Value != 3) return;
                ic.Value = 4;
                costPatched = true;
            });
        if (!costPatched)
            throw new InvalidDataException("EfficientFighter: skill-cost <=3 gate not found");

        // Keep the donor's passive-proc notification (the Lumina popup/feedback
        // that says the picto fired). The dead Mark loop containing its original
        // occurrence is deleted below, so clone it now and re-insert it on the
        // successful AP-gain branch.
        var notifyTpl = orig.OfType<EX_Context>().FirstOrDefault(c =>
            c.ContextExpression is EX_LocalVirtualFunction nvf
            && nvf.VirtualFunctionName.ToString() == "NotifyLuminaPassiveEffectBuff")
            ?? throw new InvalidDataException("EfficientFighter: donor NotifyLuminaPassiveEffectBuff not found");
        var notify = new EX_Context
        {
            ObjectExpression = (KismetExpression)MayhemFixKit.CloneKismet(notifyTpl.ObjectExpression!),
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = (KismetExpression)MayhemFixKit.CloneKismet(notifyTpl.ContextExpression!),
        };

        // Drop the dead donor Mark loop (statements 2..19) up front.
        const int deleteStart = 2, deleteEnd = 19, removed = deleteEnd - deleteStart + 1;
        var stmts = new List<KismetExpression>(orig.Take(deleteStart));
        stmts.AddRange(orig.Skip(deleteEnd + 1));

        int boolAndIdx = origBoolAnd - removed;
        if (stmts[boolAndIdx] is not EX_LetBool andLet || andLet.VariableExpression is not EX_LocalVariable andVar)
            throw new InvalidDataException("EfficientFighter: AND local missing");
        int popIdx = boolAndIdx + 1;
        if (stmts[popIdx] is not EX_PopExecutionFlowIfNot || stmts[popIdx + 2] is not EX_Jump)
            throw new InvalidDataException("EfficientFighter: unexpected callback flow shape");
        EnsureName(asset, "TargetCharacterStats");
        var buffClass = EnsureClassImport(asset,
            "/Game/Gameplay/Buffs/BP_BattleBuffInstance", "BP_BattleBuffInstance_C");
        var targetStats = new EX_InstanceVariable
        {
            Variable = new KismetPropertyPointer(new FFieldPath(
                new[] { FName.FromString(asset, "TargetCharacterStats") }, buffClass)),
        };
        var currentAp = EnsureDoubleLocal(asset, uber, "CallFunc_GetCurrentAP_AP");
        var apOk = EnsureBoolLocal(asset, uber, "CheapSkateApAtLeast8");
        EnsureName(asset, "GetCurrentAP");
        EnsureName(asset, "GainAP");
        var getAp = new EX_Context
        {
            ObjectExpression = (EX_InstanceVariable)MayhemFixKit.CloneKismet(targetStats),
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetCurrentAP"),
                Parameters = new KismetExpression[] { Var(currentAp) },
            },
        };
        var apCheck = new EX_LetBool
        {
            VariableExpression = Var(apOk),
            AssignmentExpression = CallMath(asset, "GreaterEqual_DoubleDouble", Var(currentAp), new EX_DoubleConst { Value = 8.0 }),
        };
        var andBoth = new EX_LetBool
        {
            VariableExpression = new EX_LocalVariable { Variable = ClonePtr(andVar.Variable) },
            AssignmentExpression = CallMath(asset, "BooleanAND",
                new EX_LocalVariable { Variable = ClonePtr(andVar.Variable) }, Var(apOk)),
        };
        var gainAp = CallVF(asset, (EX_InstanceVariable)MayhemFixKit.CloneKismet(targetStats), "GainAP",
            new EX_IntConst { Value = 1 }, new EX_ByteConst { Value = 9 });
        stmts.InsertRange(boolAndIdx + 1, new KismetExpression[] { getAp, apCheck, andBoth });
        int newGetAll = popIdx + 4;
        int newJump = popIdx + 5;
        stmts[newGetAll] = gainAp;
        stmts[newJump] = new EX_PopExecutionFlow();
        uber.ScriptBytecode = stmts.ToArray();

        var map = new int[oldCount];
        for (int i = 0; i < oldCount; i++)
        {
            if (i < deleteStart) map[i] = i;
            else if (i <= deleteEnd) map[i] = deleteStart;
            else if (i <= origBoolAnd) map[i] = i - removed;
            else if (i == origBoolAnd + 1) map[i] = i - removed + 3;
            else map[i] = i - removed + 3;
        }
        RemapFunctionAndUber(asset, uber, oldStarts, map, uber, isUber: true);

        // Fire the passive notification right after the successful GainAP, then
        // fall through to the existing PopExecutionFlow + Return.
        var finalStmts = uber.ScriptBytecode!.ToList();
        int gainIdx = finalStmts.FindIndex(s => ExprHasCall(asset, s, "GainAP"));
        if (gainIdx < 0 || gainIdx + 1 >= finalStmts.Count
            || finalStmts[gainIdx + 1] is not EX_PopExecutionFlow)
            throw new InvalidDataException("EfficientFighter: GainAP branch shape changed");
        var finalStarts = PartyFiveKit.StatementStarts(asset, finalStmts);
        uint insertOffset = finalStarts[gainIdx + 1];
        uint notifySize = (uint)notify.GetSize(asset);
        finalStmts.Insert(gainIdx + 1, notify);
        foreach (var st in finalStmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                switch (e)
                {
                    case EX_Jump j when j.CodeOffset >= insertOffset:
                        j.CodeOffset += notifySize; break;
                    case EX_JumpIfNot jn when jn.CodeOffset >= insertOffset:
                        jn.CodeOffset += notifySize; break;
                    case EX_PushExecutionFlow pf when pf.PushingAddress >= insertOffset:
                        pf.PushingAddress += notifySize; break;
                    case EX_SwitchValue sv:
                        if (sv.EndGotoOffset >= insertOffset) sv.EndGotoOffset += notifySize;
                        for (int c = 0; c < sv.Cases.Length; c++)
                            if (sv.Cases[c].NextOffset >= insertOffset)
                                sv.Cases[c].NextOffset += notifySize;
                        break;
                }
            });
        uber.ScriptBytecode = finalStmts.ToArray();
        var uberIndex = FPackageIndex.FromExport(asset.Exports.IndexOf(uber));
        foreach (var other in asset.Exports.OfType<FunctionExport>())
        {
            if (ReferenceEquals(other, uber) || other.ScriptBytecode is null) continue;
            MayhemFixKit.Walk(other.ScriptBytecode, e =>
            {
                if (e is EX_LocalFinalFunction lf && lf.StackNode != null
                    && lf.StackNode.Equals(uberIndex)
                    && lf.Parameters is { Length: 1 }
                    && lf.Parameters[0] is EX_IntConst ic && ic.Value >= insertOffset)
                    ic.Value += (int)notifySize;
            });
        }
        MayhemFixKit.RecalcContextSkips(asset, uber);
        PartyFiveKit.VerifyJumps(asset, uber);
    }

    // ───────────────────────────── Executioner ─────────────────────────────

    /// <summary>
    /// Free Aim hit (DamageReason 3) on a non-boss target below 30% HP sets
    /// the current damage builder to deathtouch. ReceiveDamageFromObject
    /// invokes ProcessDealtRawDamages (#323) before its native
    /// ApplyDeathtouch step (#507), which then sets damage to Target.CurrentHP;
    /// the normal ReduceHP -> CheckForDeath path handles XP/loot/drops.
    /// </summary>
    private static void PatchExecutioner(UAsset asset)
    {
        var fn = Fn(asset, "ProcessDealtRawDamages");
        var bd = LocalPtr(asset, fn, "BattleDamages");
        var outPtr = LocalPtr(asset, fn, "Out");
        var statsClass = EnsureClassImport(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats",
            "AC_jRPG_CharacterBattleStats_C");
        var targetLocal = EnsureObjectLocal(asset, fn, "CallFunc_GetTargetCharacter_NewParam", statsClass);
        var isFreeAim = EnsureBoolLocal(asset, fn, "ExecutionerIsFreeAim");
        var notBoss = EnsureBoolLocal(asset, fn, "ExecutionerNotBoss");
        var hpPercent = EnsureDoubleLocal(asset, fn, "ExecutionerHpPercent");
        var hpBelow30 = EnsureBoolLocal(asset, fn, "ExecutionerHpBelow30");
        EnsureName(asset, "GetTargetCharacter");
        EnsureName(asset, "GetCurrentHPPercentage");
        EnsureName(asset, "SetAsDeathtouch");
        EnsureName(asset, "SourceDamageBuilder");
        EnsureName(asset, "BP_BattleDamages");

        // Preserve the donor's passive-proc notification (the Lumina proc popup).
        // The rest of the donor damage modifier block is replaced below, so clone
        // the notify node and place it on the successful execution branch.
        var notifyTpl = fn.ScriptBytecode!.OfType<EX_Context>().FirstOrDefault(c =>
            c.ContextExpression is EX_LocalVirtualFunction nvf
            && nvf.VirtualFunctionName.ToString() == "NotifyLuminaPassiveEffectBuff")
            ?? throw new InvalidDataException("Executioner: donor NotifyLuminaPassiveEffectBuff not found");
        var notify = new EX_Context
        {
            ObjectExpression = (KismetExpression)MayhemFixKit.CloneKismet(notifyTpl.ObjectExpression!),
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = (KismetExpression)MayhemFixKit.CloneKismet(notifyTpl.ContextExpression!),
        };

        var stmts = new List<KismetExpression>();
        var jumps = new List<EX_JumpIfNot>();
        var reasonRead = ReadProp(asset, OutVar(bd), DamageReasonPtr(asset));
        stmts.Add(new EX_LetBool
        {
            VariableExpression = Var(isFreeAim),
            AssignmentExpression = CallMath(asset, "EqualEqual_ByteByte", reasonRead, new EX_ByteConst { Value = 3 }),
        });
        var skip = new EX_JumpIfNot { BooleanExpression = Var(isFreeAim) };
        jumps.Add(skip);
        stmts.Add(skip);
        stmts.Add(CallVF(asset, OutVar(bd), "GetTargetCharacter", Var(targetLocal)));
        var boss = BuildBossGate(asset, fn, targetLocal, stmts, "ExecutionerBoss");
        stmts.Add(new EX_LetBool
        {
            VariableExpression = Var(notBoss),
            AssignmentExpression = CallMath(asset, "Not_PreBool", boss),
        });
        var skipBoss = new EX_JumpIfNot { BooleanExpression = Var(notBoss) };
        jumps.Add(skipBoss);
        stmts.Add(skipBoss);
        stmts.Add(new EX_Context
        {
            ObjectExpression = Var(targetLocal),
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetCurrentHPPercentage"),
                Parameters = new KismetExpression[] { Var(hpPercent) },
            },
        });
        stmts.Add(new EX_LetBool
        {
            VariableExpression = Var(hpBelow30),
            AssignmentExpression = CallMath(asset, "Less_DoubleDouble", Var(hpPercent), new EX_DoubleConst { Value = 0.30 }),
        });
        var skipHealthy = new EX_JumpIfNot { BooleanExpression = Var(hpBelow30) };
        jumps.Add(skipHealthy);
        stmts.Add(skipHealthy);

        var dmgClass = EnsureClassImport(asset, "/Game/Gameplay/Battle/BP_BattleDamages", "BP_BattleDamages_C");
        var builderPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "SourceDamageBuilder") }, dmgClass));
        stmts.Add(CallVF(asset, ReadProp(asset, OutVar(bd), builderPtr), "SetAsDeathtouch"));
        stmts.Add(notify);

        var outStmt = new EX_LetBool { VariableExpression = OutVar(outPtr), AssignmentExpression = new EX_False() };
        stmts.Add(outStmt);
        stmts.Add(new EX_Return { ReturnExpression = new EX_Nothing() });
        stmts.Add(new EX_EndOfScript());
        uint off = 0, outOff = 0;
        foreach (var st in stmts)
        {
            if (ReferenceEquals(st, outStmt)) outOff = off;
            off += (uint)st.GetSize(asset);
        }
        foreach (var j in jumps) j.CodeOffset = outOff;
        fn.ScriptBytecode = stmts.ToArray();
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    // ───────────────────────────── Overdrive ─────────────────────────────

    private static void PatchOverdriveCost(UAsset asset)
    {
        var uber = FnPrefix(asset, "ExecuteUbergraph_");
        var stmts = uber.ScriptBytecode!.ToList();
        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);
        EX_Let? valueLet = null;
        foreach (var st in stmts)
            if (st is EX_Let l && LocalName(l.Variable) == "CallFunc_AddModifier_NewValue_ImplicitCast")
            { valueLet = l; break; }
        if (valueLet is null) throw new InvalidDataException("Overdrive: cost modifier value statement not found");
        EX_Context? skillTypeRead = null;
        MayhemFixKit.Walk(stmts, e =>
        {
            if (skillTypeRead is null && e is EX_Context c
                && c.ContextExpression is EX_InstanceVariable iv && PtrLast(iv.Variable) == "SkillType")
                skillTypeRead = c;
        });
        if (skillTypeRead is null) throw new InvalidDataException("Overdrive: SkillType read not found");
        var skillDefCtx = skillTypeRead.ObjectExpression as EX_Context
            ?? throw new InvalidDataException("Overdrive: SkillDefinition context not found");
        EnsureName(asset, "APCost");
        var apPtr = ClonePtr(skillTypeRead.RValuePointer, asset, "APCost");
        var apRead = new EX_Context
        {
            ObjectExpression = (EX_Context)MayhemFixKit.CloneKismet(skillDefCtx),
            RValuePointer = apPtr,
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(apPtr) },
        };
        var conv = new EX_CallMath
        {
            StackNode = MathFn(asset, "Conv_IntToDouble"),
            Parameters = new KismetExpression[] { apRead },
        };
        var mult = new EX_CallMath
        {
            StackNode = MathFn(asset, "Multiply_DoubleDouble"),
            Parameters = new KismetExpression[] { conv, new EX_DoubleConst { Value = 0.5001 } },
        };
        // EX_PrimitiveCast's double-to-float helper evaluates its operand
        // with a null result buffer (only valid for variable/struct reads).
        // Wrapping Multiply_DoubleDouble there crashes the VM on battle start
        // (the math helper writes through that null pointer). Use the
        // KismetMathLibrary conversion call so the whole RHS is a normal
        // rvalue CallMath chain.
        valueLet.Expression = new EX_CallMath
        {
            StackNode = MathFn(asset, "Conv_DoubleToFloat"),
            Parameters = new KismetExpression[] { mult },
        };
        RemapFunctionAndUber(asset, uber, oldStarts,
            Enumerable.Range(0, stmts.Count).ToArray(), uber, isUber: true);
    }

    private static void PatchOverdriveDamage(UAsset asset)
    {
        var fn = Fn(asset, "ProcessDealtRawDamages");
        var oldStmts = fn.ScriptBytecode!;
        var oldStarts = PartyFiveKit.StatementStarts(asset, oldStmts);
        var reasonEq = FindExpr<EX_CallMath>(oldStmts, cm => cm.StackNode.IsImport()
            && asset.Imports[Math.Abs(cm.StackNode.Index) - 1].ObjectName.ToString() == "EqualEqual_ByteByte"
            && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 3);
        ((EX_ByteConst)reasonEq.Parameters[1]).Value = 1;
        var typeLet = FindStmt<EX_Let>(fn, l => LocalName(l.Variable).Contains("Type_17_"));
        typeLet.Expression = new EX_ByteConst { Value = 2 };
        var valueLet = FindStmt<EX_Let>(fn, l => LocalName(l.Variable).Contains("Value_8_"));
        valueLet.Expression = new EX_DoubleConst { Value = 1.3 };
        RemapFunctionAndUber(asset, fn, oldStarts,
            Enumerable.Range(0, oldStmts.Length).ToArray(), fn, isUber: false);
    }

    // ───────────────────────────── flow / ubergraph remap ─────────────────────────────

    private static void RemapFunctionAndUber(UAsset asset, FunctionExport fn, List<uint> oldStarts,
        int[] oldToNew, FunctionExport uber, bool isUber)
    {
        var newStmts = fn.ScriptBytecode!;
        var newStarts = PartyFiveKit.StatementStarts(asset, newStmts);
        if (oldToNew.Length < oldStarts.Count)
            throw new InvalidDataException("oldToNew map too short");
        uint Map(uint target)
        {
            int idx = 0;
            for (int i = 0; i < oldStarts.Count; i++)
            {
                if (oldStarts[i] <= target) idx = i; else break;
            }
            uint rel = target - oldStarts[idx];
            int ni = oldToNew[idx];
            if (ni < 0 || ni >= newStarts.Count)
                throw new InvalidDataException($"invalid remapped statement index {ni} for offset {target}");
            return newStarts[ni] + rel;
        }
        uint pos = 0;
        foreach (var st in newStmts)
            st.Visit(asset, ref pos, (e, _) =>
            {
                switch (e)
                {
                    case EX_Jump j: j.CodeOffset = Map(j.CodeOffset); break;
                    case EX_JumpIfNot jn: jn.CodeOffset = Map(jn.CodeOffset); break;
                    case EX_PushExecutionFlow pf: pf.PushingAddress = Map(pf.PushingAddress); break;
                    case EX_SwitchValue sv:
                        sv.EndGotoOffset = Map(sv.EndGotoOffset);
                        for (int c = 0; c < sv.Cases.Length; c++) sv.Cases[c].NextOffset = Map(sv.Cases[c].NextOffset);
                        break;
                }
            });
        if (isUber)
        {
            var uberIdx = FPackageIndex.FromExport(asset.Exports.IndexOf(uber));
            foreach (var other in asset.Exports.OfType<FunctionExport>())
            {
                if (ReferenceEquals(other, fn) || other.ScriptBytecode is null) continue;
                MayhemFixKit.Walk(other.ScriptBytecode, e =>
                {
                    if (e is EX_LocalFinalFunction lf && lf.StackNode != null
                        && lf.StackNode.Equals(uberIdx)
                        && lf.Parameters is { Length: 1 }
                        && lf.Parameters[0] is EX_IntConst ic)
                        ic.Value = (int)Map((uint)ic.Value);
                });
            }
        }
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    // ───────────────────────────── exclusive drop ─────────────────────────────

    /// <summary>
    /// Guarantees Overcharged Shots as a 100% drop from the first story
    /// Lampmaster (SC_LampMaster, Stone Wave Cliffs) and strips it from every
    /// other enemy row. Chest/shop placement is additionally blocked by the
    /// protected-item list in LootCatalog (main integration).
    /// </summary>
    public static int PinExclusiveDrops(string modDir)
    {
        var id = OverchargedShotsId;
        var enemy = OverchargedShotsEnemy;
        PictosCreateKit.EnsureExtracted("DT_jRPG_Enemies");
        var src = FileCopy.FindTablesAsset("DT_jRPG_Enemies.uasset")
            ?? throw new FileNotFoundException("DT_jRPG_Enemies.uasset");
        var dest = PictosCreateKit.FindAsset(modDir, "DT_jRPG_Enemies.uasset");
        if (dest is null)
        {
            var idx = src.IndexOf("Sandfall", StringComparison.Ordinal);
            dest = idx >= 0
                ? Path.Combine(modDir, src[idx..])
                : Path.Combine(modDir, "DT_jRPG_Enemies.uasset");
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            FileCopy.AssetPair(src, dest);
        }
        var ed = new DataTableEditor(dest);
        StructPropertyData? dummy = null;
        foreach (var row in ed.Table.Table.Data)
            if (Named(row.Value, "PossibleLoot") is ArrayPropertyData arr && arr.Value.Length > 0
                && arr.Value[0] is StructPropertyData st) { dummy = st; break; }
        if (dummy is null) return 0;
        int changed = 0;
        foreach (var row in ed.Table.Table.Data)
        {
            var rowId = DataTableEditor.CleanName(row.Name);
            if (Named(row.Value, "PossibleLoot") is not ArrayPropertyData loot) continue;
            var kept = loot.Value.OfType<StructPropertyData>()
                .Where(e => !string.Equals(DropItemId(e), id, StringComparison.OrdinalIgnoreCase))
                .Cast<PropertyData>().ToList();
            bool dirty = kept.Count != loot.Value.Length;
            if (string.Equals(rowId, enemy, StringComparison.OrdinalIgnoreCase))
            {
                if (Named(row.Value, "LootChanceMultiplier") is DoublePropertyData d && d.Value < 1) { d.Value = 1; dirty = true; }
                if (Named(row.Value, "LootChanceMultiplier") is FloatPropertyData f && f.Value < 1) { f.Value = 1; dirty = true; }
                kept.Add(CloneDrop(ed.Asset, dummy, id));
                dirty = true;
            }
            if (!dirty) continue;
            var neu = (ArrayPropertyData)loot.Clone();
            neu.Value = kept.ToArray();
            var at = row.Value.IndexOf(loot);
            if (at >= 0) row.Value[at] = neu;
            changed++;
        }
        if (changed > 0) ed.Save(dest);
        changed += StripChestRows(modDir, id);
        changed += StripMerchantRows(modDir, id);
        Console.WriteLine($"[batch10] pinned {id} -> {enemy} ({changed} row changes)");
        return changed;
    }

    private static PropertyData? Named(IList<PropertyData> props, string name) =>
        props.FirstOrDefault(p => DataTableEditor.CleanName(p.Name) == name);

    private static StructPropertyData CloneDrop(UAsset asset, StructPropertyData dummy, string itemId)
    {
        EnsureName(asset, itemId);
        var drop = (StructPropertyData)dummy.Clone();
        if (Named(drop.Value, "Item") is StructPropertyData item
            && Named(item.Value, "RowName") is NamePropertyData nm)
            nm.Value = new FName(asset, itemId);
        // Normalize every cloned field regardless of donor struct/template row:
        // the first arbitrary PossibleLoot entry can carry a non-zero context
        // level offset (e.g. SC_LampMaster's first drop has offset 3).
        SetDropNumber(drop, "Quantity", 1);
        SetDropNumber(drop, "LootPercentageChance", 100);
        SetDropNumber(drop, "LootContextLevelOffset", 0);
        return drop;
    }

    private static void SetDropNumber(StructPropertyData drop, string field, double value)
    {
        var p = Named(drop.Value, field);
        switch (p)
        {
            case DoublePropertyData d: d.Value = value; break;
            case FloatPropertyData f: f.Value = (float)value; break;
            case IntPropertyData i: i.Value = (int)value; break;
            case BytePropertyData b: b.Value = (byte)value; break;
        }
    }

    private static string? DropItemId(StructPropertyData drop)
    {
        if (Named(drop.Value, "Item") is not StructPropertyData item) return null;
        return Named(item.Value, "RowName") is NamePropertyData nm ? nm.Value?.ToString() : null;
    }

    private static int StripChestRows(string modDir, string id)
    {
        var path = PictosCreateKit.FindAsset(modDir, "DT_ChestsContent.uasset");
        if (path is null) return 0;
        var ed = new DataTableEditor(path);
        int changed = 0;
        foreach (var row in ed.Table.Table.Data)
        {
            if (Named(row.Value, "LootTableSections") is not ArrayPropertyData secs) continue;
            foreach (var sec in secs.Value.OfType<StructPropertyData>())
            {
                if (Named(sec.Value, "LootEntries") is not ArrayPropertyData ents) continue;
                var kept = ents.Value.Where(e =>
                {
                    if (e is not StructPropertyData st) return true;
                    var rid = Named(st.Value, "ItemID") is NamePropertyData nm ? nm.Value?.ToString() : "";
                    return !string.Equals(rid, id, StringComparison.OrdinalIgnoreCase);
                }).ToArray();
                if (kept.Length == ents.Value.Length) continue;
                var neu = (ArrayPropertyData)ents.Clone();
                neu.Value = kept;
                var at = sec.Value.IndexOf(ents);
                if (at >= 0) sec.Value[at] = neu;
                changed++;
            }
        }
        if (changed > 0) ed.Save(path);
        return changed;
    }

    private static int StripMerchantRows(string modDir, string id)
    {
        if (!Directory.Exists(modDir)) return 0;
        int changed = 0;
        foreach (var path in Directory.EnumerateFiles(modDir, "DT_Merchant_*.uasset", SearchOption.AllDirectories))
        {
            var ed = new DataTableEditor(path);
            var removed = ed.Table.Table.Data.RemoveAll(r =>
                string.Equals(DataTableEditor.CleanName(r.Name), id, StringComparison.OrdinalIgnoreCase));
            if (removed <= 0) continue;
            ed.Save(path);
            changed += removed;
        }
        return changed;
    }

    private static void ValidateBpJumps(UAsset asset, string id, Action<bool, string> check)
    {
        var bad = new List<string>();
        foreach (var fn in asset.Exports.OfType<FunctionExport>())
        {
            if (fn.ScriptBytecode is null || fn.ScriptBytecode.Length == 0) continue;
            try { PartyFiveKit.VerifyJumps(asset, fn); }
            catch (Exception ex) { bad.Add(fn.ObjectName + ": " + ex.Message); }
        }
        check(bad.Count == 0, $"{id} bytecode jump targets valid{(bad.Count > 0 ? " — " + string.Join("; ", bad.Take(3)) : "")}");
    }

    private static bool EntryOffsetsValid(UAsset asset, FunctionExport uber)
    {
        var starts = new HashSet<uint>(PartyFiveKit.StatementStarts(asset, uber.ScriptBytecode!));
        var uberIdx = FPackageIndex.FromExport(asset.Exports.IndexOf(uber));
        bool any = false;
        foreach (var fn in asset.Exports.OfType<FunctionExport>())
        {
            if (ReferenceEquals(fn, uber) || fn.ScriptBytecode is null) continue;
            bool ok = true;
            MayhemFixKit.Walk(fn.ScriptBytecode, e =>
            {
                if (e is EX_LocalFinalFunction lf && lf.StackNode != null
                    && lf.StackNode.Equals(uberIdx)
                    && lf.Parameters is { Length: 1 }
                    && lf.Parameters[0] is EX_IntConst ic)
                {
                    any = true;
                    if (!starts.Contains((uint)ic.Value)) ok = false;
                }
            });
            if (!ok) return false;
        }
        return any;
    }

    // ───────────────────────────── verification ─────────────────────────────

    private static List<KismetExpression> AllExprs(IEnumerable<KismetExpression> stmts)
    {
        var list = new List<KismetExpression>();
        MayhemFixKit.Walk(stmts, e => list.Add(e));
        return list;
    }

    private static string ImportObjName(UAsset asset, FPackageIndex? idx)
    {
        if (idx is null || !idx.IsImport()) return "";
        return asset.Imports[Math.Abs(idx.Index) - 1].ObjectName.ToString();
    }

    private static string ImportOuterName(UAsset asset, FPackageIndex? idx)
    {
        if (idx is null || !idx.IsImport()) return "";
        var imp = asset.Imports[Math.Abs(idx.Index) - 1];
        if (!imp.OuterIndex.IsImport()) return "";
        return asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1].ObjectName.ToString();
    }

    private static bool IsNativeImport(UAsset asset, FPackageIndex? idx, string function, string? library = null)
    {
        if (ImportObjName(asset, idx) != function) return false;
        return library is null || ImportOuterName(asset, idx) == library;
    }

    private static bool ExprHasCall(UAsset asset, KismetExpression? expr, string fn, string? lib = null)
    {
        if (expr is null) return false;
        bool hit = false;
        MayhemFixKit.Walk(new[] { expr }, e =>
        {
            if (hit) return;
            switch (e)
            {
                case EX_CallMath cm: if (IsNativeImport(asset, cm.StackNode, fn, lib)) hit = true; break;
                case EX_FinalFunction ff: if (IsNativeImport(asset, ff.StackNode, fn, lib)) hit = true; break;
                case EX_VirtualFunction vf: if (vf.VirtualFunctionName.ToString() == fn) hit = true; break;
            }
        });
        return hit;
    }

    private static int CountCalls(UAsset asset, IEnumerable<KismetExpression> roots, string fn, string? lib = null)
    {
        int n = 0;
        MayhemFixKit.Walk(roots, e =>
        {
            switch (e)
            {
                case EX_CallMath cm: if (IsNativeImport(asset, cm.StackNode, fn, lib)) n++; break;
                case EX_FinalFunction ff: if (IsNativeImport(asset, ff.StackNode, fn, lib)) n++; break;
                case EX_VirtualFunction vf: if (vf.VirtualFunctionName.ToString() == fn) n++; break;
            }
        });
        return n;
    }

    private static bool ExprContainsProp(UAsset asset, KismetExpression? expr, string prop)
    {
        if (expr is null) return false;
        bool hit = false;
        MayhemFixKit.Walk(new[] { expr }, e =>
        {
            if (hit) return;
            if (e is EX_InstanceVariable iv && PtrLast(iv.Variable) == prop) hit = true;
            else if (e is EX_Context c)
            {
                if (c.ContextExpression is EX_InstanceVariable iv2 && PtrLast(iv2.Variable) == prop) hit = true;
                else if (PtrLast(c.RValuePointer) == prop && c.ContextExpression is EX_InstanceVariable) hit = true;
            }
        });
        return hit;
    }

    private static bool ExprContainsLocal(KismetExpression? expr, string local)
    {
        if (expr is null) return false;
        bool hit = false;
        MayhemFixKit.Walk(new[] { expr }, e =>
        {
            if (hit) return;
            if (e is EX_LocalVariable lv && PtrLast(lv.Variable) == local) hit = true;
            else if (e is EX_LocalOutVariable lo && PtrLast(lo.Variable) == local) hit = true;
        });
        return hit;
    }

    private static bool IsCallMath(UAsset asset, KismetExpression? e, string fn, string lib = "KismetMathLibrary") =>
        e is EX_CallMath cm && cm.Parameters.Length > 0 && IsNativeImport(asset, cm.StackNode, fn, lib);

    private static bool IsConvIntOfLocal(UAsset asset, KismetExpression? e, string local) =>
        e is EX_CallMath cm && IsNativeImport(asset, cm.StackNode, "Conv_IntToDouble", "KismetMathLibrary")
        && cm.Parameters.Length == 1 && ExprContainsLocal(cm.Parameters[0], local);

    private static bool IsFMaxWithOne(UAsset asset, KismetExpression? e, string otherLocal) =>
        e is EX_CallMath cm && IsNativeImport(asset, cm.StackNode, "FMax", "KismetMathLibrary")
        && cm.Parameters.Length == 2
        && (ExprContainsLocal(cm.Parameters[0], otherLocal) && cm.Parameters[1] is EX_DoubleConst d && Math.Abs(d.Value - 1.0) < 1e-9
            || ExprContainsLocal(cm.Parameters[1], otherLocal) && cm.Parameters[0] is EX_DoubleConst d2 && Math.Abs(d2.Value - 1.0) < 1e-9);

    private static bool IsDivideOf(UAsset asset, KismetExpression? e, Func<KismetExpression, bool> num, Func<KismetExpression, bool> den)
    {
        if (e is not EX_CallMath cm || !IsNativeImport(asset, cm.StackNode, "Divide_DoubleDouble", "KismetMathLibrary")
            || cm.Parameters.Length != 2) return false;
        return num(cm.Parameters[0]) && den(cm.Parameters[1]);
    }

    private static void VerifyNativeImports(UAsset asset, string label, Action<bool, string> check)
    {
        var bad = new List<string>();
        foreach (var imp in asset.Imports)
        {
            if (imp.ClassName.ToString() != "Object" || !imp.OuterIndex.IsImport()) continue;
            var outer = asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1];
            if (outer.ClassName.ToString() != "Class") continue;
            var lib = outer.ObjectName.ToString();
            var fn = imp.ObjectName.ToString();
            if (ValidNativeFunctions.TryGetValue(lib, out var allowed))
            {
                if (!allowed.Contains(fn)) bad.Add($"{lib}::{fn}");
            }
            else if (lib.Contains("Kismet", StringComparison.Ordinal)
                     || lib.EndsWith("Library", StringComparison.Ordinal)
                     || lib.StartsWith("ModifierStack", StringComparison.Ordinal))
            {
                bad.Add($"{lib}::{fn}");
            }
            else if (ValidNativeFunctions.Any(kv => kv.Value.Contains(fn)))
            {
                bad.Add($"{lib}::{fn} (wrong library)");
            }
        }
        check(bad.Count == 0,
            $"{label} native imports valid{(bad.Count > 0 ? " — " + string.Join(", ", bad.Take(4)) : "")}");
    }

    private static bool HasBattleBuff(string modDir, string rowId, string cls)
    {
        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset");
        if (pePath is null) return false;
        var json = Newtonsoft.Json.Linq.JObject.Parse(new DataTableEditor(pePath).Dump());
        if (json[rowId]?["BattleBuffs"] is not Newtonsoft.Json.Linq.JArray buffs) return false;
        return buffs.Any(b => b.ToString().Contains(cls, StringComparison.Ordinal));
    }

    public static void Verify(string modDir, Action<bool, string> check)
    {
        foreach (var spec in Specs)
        {
            var bp = PictosCreateKit.FindAsset(modDir, "BP_LU_" + spec.Id + ".uasset");
            check(bp is not null, $"{spec.Id} BP written");
            var da = PictosCreateKit.FindAsset(modDir, "DA_GearPictos_" + spec.Id + ".uasset");
            check(da is not null, $"{spec.Id} gear DA written");
            if (bp is null) continue;
            var asset = PictosCreateKit.OpenAsset(bp);
            ValidateBpJumps(asset, spec.Id, check);
            VerifyNativeImports(asset, spec.Id, check);
            var names = asset.GetNameMapIndexList().Select(n => n?.Value ?? "").ToHashSet();
            check(names.Contains("BP_LU_" + spec.Id + "_C"), $"{spec.Id} defines its class");
            switch (spec.Id)
            {
                case "FinisherShot":
                {
                    var apFn = Fn(asset, "ProcessAPChange");
                    var apAll = AllExprs(apFn.ScriptBytecode!);
                    bool apReason6 = apAll.Any(e => e is EX_ByteConst bc && bc.Value == 6);
                    bool apPrev1 = apAll.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "EqualEqual_IntInt", "KismetMathLibrary")
                        && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_IntConst ic && ic.Value == 1
                        && ExprContainsLocal(cm.Parameters[0], "PreviousAPAmount"));
                    bool apSelect12 = apAll.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "SelectInt", "KismetMathLibrary")
                        && cm.Parameters.Length == 3
                        && cm.Parameters[0] is EX_IntConst t && t.Value == 1
                        && cm.Parameters[1] is EX_IntConst f && f.Value == 2
                        && ExprContainsProp(asset, cm.Parameters[2], "ChangeReason") == false);
                    bool apSetStack = apAll.Any(e => e is EX_Let let
                        && let.Variable is EX_InstanceVariable iv && PtrLast(iv.Variable) == "StackCount"
                        && ExprHasCall(asset, let.Expression, "SelectInt", "KismetMathLibrary"));
                    bool apNoZero = !apAll.Any(e => e is EX_IntConst ic && ic.Value == 0);
                    bool apOutDefaults = apAll.Any(e => e is EX_LetBool lb
                            && lb.VariableExpression is EX_LocalOutVariable hc && PtrLast(hc.Variable) == "HasChanged"
                            && lb.AssignmentExpression is EX_False)
                        && apAll.Any(e => e is EX_Let let
                            && let.Variable is EX_LocalOutVariable cv && PtrLast(cv.Variable) == "ChangedValue"
                            && ExprContainsLocal(let.Expression, "NewAPAmount"));
                    check(apReason6 && apPrev1 && apSelect12 && apSetStack && apNoZero && apOutDefaults,
                        "Finisher Shot APChange captures AP==1 with 1/2 StackCount flag on reason 6 and preserves AP output contract");

                    var fn = Fn(asset, "ProcessDealtRawDamages");
                    var stmts = fn.ScriptBytecode!.ToList();
                    var all = AllExprs(stmts);
                    bool reason3 = all.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "EqualEqual_ByteByte", "KismetMathLibrary")
                        && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 3
                        && ExprContainsProp(asset, cm.Parameters[0], "DamageReason"));
                    bool flagEq1 = all.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "EqualEqual_IntInt", "KismetMathLibrary")
                        && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_IntConst ic && ic.Value == 1
                        && ExprContainsLocal(cm.Parameters[0], "FinisherShotFlag"));
                    bool getStack = all.Any(e => e is EX_Let let
                        && let.Variable is EX_LocalVariable lv && PtrLast(lv.Variable) == "FinisherShotFlag"
                        && let.Expression is EX_InstanceVariable iv && PtrLast(iv.Variable) == "StackCount");
                    bool breakCall = all.Any(e => e is EX_LocalVirtualFunction lv
                        && lv.VirtualFunctionName.ToString() == "AddBreakBarDamageMultiplier"
                        && lv.Parameters.Length == 2
                        && lv.Parameters[0] is EX_DoubleConst dc && Math.Abs(dc.Value - 2.0) < 1e-9
                        && lv.Parameters[1] is EX_StringConst st && st.Value == "Finisher Shot");
                    bool notifyCall = all.Any(e => e is EX_LocalVirtualFunction lv
                        && lv.VirtualFunctionName.ToString() == "NotifyLuminaPassiveEffectBuff");
                    int condIdx = stmts.FindIndex(s => s is EX_LetBool lb && LocalName(lb.VariableExpression) == "FinisherCond");
                    int jumpIdx = stmts.FindIndex(s => s is EX_JumpIfNot);
                    int breakIdx = stmts.FindIndex(s => ExprHasCall(asset, s, "AddBreakBarDamageMultiplier"));
                    int notifyIdx = stmts.FindIndex(s => ExprHasCall(asset, s, "NotifyLuminaPassiveEffectBuff"));
                    int outIdx = stmts.FindIndex(s => s is EX_LetBool lb && LocalName(lb.VariableExpression) == "Out");
                    bool gated = condIdx >= 0 && jumpIdx > condIdx && breakIdx > jumpIdx
                        && notifyIdx > breakIdx && outIdx > notifyIdx;
                    if (gated)
                    {
                        uint off = 0, outOff = 0;
                        for (int i = 0; i < stmts.Count; i++)
                        {
                            if (i == outIdx) outOff = off;
                            off += (uint)stmts[i].GetSize(asset);
                        }
                        gated = ((EX_JumpIfNot)stmts[jumpIdx]).CodeOffset == outOff;
                    }
                    check(reason3 && flagEq1 && getStack && breakCall && notifyCall && gated,
                        "Finisher Shot gates reason 3 + flag 1, passes 2.0 to AddBreakBarDamageMultiplier and notifies the passive");
                    break;
                }
                case "OverchargedShots":
                {
                    var apFn = Fn(asset, "ProcessAPChange");
                    var apStmts = apFn.ScriptBytecode!.ToList();
                    var apAll = AllExprs(apStmts);
                    bool reason6 = apAll.Any(e => e is EX_ByteConst bc && bc.Value == 6);
                    bool storeN = apAll.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "SetIntPropertyByName", "KismetSystemLibrary")
                        && cm.Parameters.Length == 3
                        && cm.Parameters[1] is EX_NameConst nc && nc.Value.ToString() == "StackCount"
                        && ExprContainsLocal(cm.Parameters[2], "PreviousAPAmount"));
                    bool hasChangedTrue = apStmts.Any(s => s is EX_LetBool lb
                        && LocalName(lb.VariableExpression) == "HasChanged" && lb.AssignmentExpression is EX_True);
                    bool changedZero = apStmts.Any(s => s is EX_Let l
                        && LocalName(l.Variable) == "ChangedValue"
                        && l.Expression is EX_IntConst ic && ic.Value == 0);
                    check(reason6 && storeN && hasChangedTrue && changedZero,
                        "Overcharged Shots stores N and consumes all AP on Free Aim cost (reason 6, HasChanged=true, ChangedValue=0)");

                    var fn = Fn(asset, "ProcessDealtRawDamages");
                    var all = AllExprs(fn.ScriptBytecode!);
                    bool reason3 = all.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "EqualEqual_ByteByte", "KismetMathLibrary")
                        && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 3
                        && ExprContainsProp(asset, cm.Parameters[0], "DamageReason"));
                    bool getStack = all.Any(e => e is EX_LocalVirtualFunction lv
                        && lv.VirtualFunctionName.ToString() == "GetStackCount" && lv.Parameters.Length == 1
                        && ExprContainsLocal(lv.Parameters[0], "OverchargedStack"));
                    var doubles = all.OfType<EX_DoubleConst>().Select(d => d.Value).ToList();
                    bool powTable = true;
                    for (int n = 1; n <= 21; n++)
                        if (!doubles.Any(v => Math.Abs(v - Math.Pow(1.2, n)) < 1e-9)) powTable = false;
                    bool clamp = all.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "Greater_IntInt", "KismetMathLibrary")
                        && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_IntConst ic && ic.Value == 21
                        && ExprContainsLocal(cm.Parameters[0], "OverchargedStack"));
                    int selectCount = all.OfType<EX_CallMath>().Count(cm =>
                        IsNativeImport(asset, cm.StackNode, "SelectFloat", "KismetMathLibrary"));
                    bool addModifier = all.Any(e => e is EX_LocalVirtualFunction lv
                        && lv.VirtualFunctionName.ToString() == "AddDamageModifier");
                    bool type2 = fn.ScriptBytecode!.OfType<EX_Let>().Any(l =>
                        LocalName(l.Variable).Contains("Type_17_") && l.Expression is EX_ByteConst bc && bc.Value == 2);
                    check(reason3 && getStack && powTable && clamp && selectCount >= 22 && type2 && addModifier,
                        "Overcharged Shots gates reason 3, has 1.2^N table for N=1..21 clamped above 21, and adds direct modifier");
                    check(HasBattleBuff(modDir, OverchargedShotsId, "BP_LU_OverchargedShots_Element_C"),
                        "Overcharged Shots passive BattleBuffs include the element helper");
                    break;
                }
                case "GiantSpecialist":
                case "RegularSpecialist":
                {
                    var fn = Fn(asset, "ProcessDealtRawDamages");
                    var all = AllExprs(fn.ScriptBytecode!);
                    var paths = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var lv in all.OfType<EX_LocalVirtualFunction>())
                    {
                        if (lv.VirtualFunctionName.ToString() != "IsOfArchetype" || lv.Parameters.Length != 1) continue;
                        if (lv.Parameters[0] is EX_SoftObjectConst sc && sc.Value is EX_StringConst str)
                            paths.Add(str.Value);
                    }
                    bool isBossProp = all.Any(e => ExprContainsProp(asset, e, "IsBoss"))
                        && asset.Imports.Any(imp => imp.ObjectName.ToString() == "AC_jRPG_CharacterBattleStats_C");
                    int boolOrs = all.OfType<EX_CallMath>().Count(cm =>
                        IsNativeImport(asset, cm.StackNode, "BooleanOR", "KismetMathLibrary"));
                    bool gates = paths.SetEquals(BossArchetypePaths) && isBossProp && boolOrs >= 7;
                    check(gates, $"{spec.Id} boss gate reads IsBoss and all 7 boss archetypes");

                    bool giant = spec.Id == "GiantSpecialist";
                    double bossVal = giant ? 1.10 : 0.50;
                    double regularVal = giant ? 0.50 : 1.10;
                    var valueLet = fn.ScriptBytecode!.OfType<EX_Let>()
                        .FirstOrDefault(l => LocalName(l.Variable).Contains("Value_8_"));
                    bool signs = false;
                    if (valueLet?.Expression is EX_CallMath sel
                        && IsNativeImport(asset, sel.StackNode, "SelectFloat", "KismetMathLibrary")
                        && sel.Parameters.Length == 3
                        && sel.Parameters[0] is EX_DoubleConst onBoss && Math.Abs(onBoss.Value - bossVal) < 1e-9
                        && sel.Parameters[1] is EX_DoubleConst onRegular && Math.Abs(onRegular.Value - regularVal) < 1e-9
                        && ExprHasCall(asset, sel.Parameters[2], "BooleanOR", "KismetMathLibrary"))
                        signs = true;
                    bool type2 = fn.ScriptBytecode!.OfType<EX_Let>().Any(l =>
                        LocalName(l.Variable).Contains("Type_17_") && l.Expression is EX_ByteConst bc && bc.Value == 2);
                    check(signs && type2, $"{spec.Id} applies +10% boss / -50% regular (or inverse) via direct x multiplier");
                    break;
                }
                case "StackedOdds":
                {
                    var fn = Fn(asset, "ProcessDealtRawDamages");
                    var all = AllExprs(fn.ScriptBytecode!);
                    bool badMax = asset.Imports.Any(imp => imp.ObjectName.ToString() == "Max_DoubleDouble")
                        || all.Any(e => e is EX_CallMath cm && ImportObjName(asset, cm.StackNode) == "Max_DoubleDouble");
                    int fmax = all.OfType<EX_CallMath>().Count(cm =>
                        IsNativeImport(asset, cm.StackNode, "FMax", "KismetMathLibrary"));
                    bool fmaxOnes = all.OfType<EX_CallMath>().Count(cm =>
                        IsNativeImport(asset, cm.StackNode, "FMax", "KismetMathLibrary")
                        && cm.Parameters.Length == 2
                        && cm.Parameters.Any(p => p is EX_DoubleConst dc && Math.Abs(dc.Value - 1.0) < 1e-9)) == 2;
                    bool inputs = all.Any(e => ExprContainsProp(asset, e, "Enemies"))
                        && all.Any(e => ExprContainsProp(asset, e, "PlayerCharacters"))
                        && all.OfType<EX_FinalFunction>().Any(ff =>
                            IsNativeImport(asset, ff.StackNode, "Array_Length", "KismetArrayLibrary")) ;
                    bool guards = all.OfType<EX_CallMath>().Count(cm =>
                        IsNativeImport(asset, cm.StackNode, "Greater_DoubleDouble", "KismetMathLibrary")
                        && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_DoubleConst dc && Math.Abs(dc.Value) < 1e-9) >= 2;
                    bool ge = all.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "GreaterEqual_DoubleDouble", "KismetMathLibrary")
                        && cm.Parameters.Length == 2
                        && ExprContainsLocal(cm.Parameters[0], "StackedOddsEnemies")
                        && ExprContainsLocal(cm.Parameters[1], "StackedOddsAllies"));
                    bool tenth = all.OfType<EX_DoubleConst>().Count(d => Math.Abs(d.Value - 0.10) < 1e-9) >= 2;
                    var valueLet = fn.ScriptBytecode!.OfType<EX_Let>()
                        .FirstOrDefault(l => LocalName(l.Variable).Contains("Value_8_"));
                    bool formula = false;
                    if (valueLet?.Expression is EX_CallMath outer
                        && IsNativeImport(asset, outer.StackNode, "SelectFloat", "KismetMathLibrary")
                        && outer.Parameters.Length == 3
                        && outer.Parameters[1] is EX_DoubleConst nGuard && Math.Abs(nGuard.Value - 1.0) < 1e-9
                        && outer.Parameters[2] is EX_CallMath nGt
                        && IsNativeImport(asset, nGt.StackNode, "Greater_DoubleDouble", "KismetMathLibrary")
                        && nGt.Parameters.Length == 2 && nGt.Parameters[1] is EX_DoubleConst nZero && Math.Abs(nZero.Value) < 1e-9
                        && outer.Parameters[0] is EX_CallMath inner
                        && IsNativeImport(asset, inner.StackNode, "SelectFloat", "KismetMathLibrary")
                        && inner.Parameters.Length == 3
                        && inner.Parameters[1] is EX_DoubleConst eGuard && Math.Abs(eGuard.Value - 1.0) < 1e-9
                        && inner.Parameters[2] is EX_CallMath eGt
                        && IsNativeImport(asset, eGt.StackNode, "Greater_DoubleDouble", "KismetMathLibrary")
                        && eGt.Parameters.Length == 2 && eGt.Parameters[1] is EX_DoubleConst eZero && Math.Abs(eZero.Value) < 1e-9
                        && inner.Parameters[0] is EX_CallMath fSel
                        && IsNativeImport(asset, fSel.StackNode, "SelectFloat", "KismetMathLibrary")
                        && fSel.Parameters.Length == 3
                        && fSel.Parameters[2] is EX_CallMath geCall
                        && IsNativeImport(asset, geCall.StackNode, "GreaterEqual_DoubleDouble", "KismetMathLibrary")
                        && fSel.Parameters[0] is EX_CallMath pos
                        && IsNativeImport(asset, pos.StackNode, "Add_DoubleDouble", "KismetMathLibrary")
                        && pos.Parameters.Length == 2
                        && pos.Parameters[0] is EX_DoubleConst pOne && Math.Abs(pOne.Value - 1.0) < 1e-9
                        && pos.Parameters[1] is EX_CallMath pMul
                        && IsNativeImport(asset, pMul.StackNode, "Multiply_DoubleDouble", "KismetMathLibrary")
                        && pMul.Parameters.Length == 2 && pMul.Parameters[1] is EX_DoubleConst pTenth && Math.Abs(pTenth.Value - 0.10) < 1e-9
                        && IsDivideOf(asset, pMul.Parameters[0],
                            x => IsConvIntOfLocal(asset, x, "StackedOddsEnemies"),
                            x => IsFMaxWithOne(asset, x, "StackedOddsAllies"))
                        && fSel.Parameters[1] is EX_CallMath neg
                        && IsNativeImport(asset, neg.StackNode, "Subtract_DoubleDouble", "KismetMathLibrary")
                        && neg.Parameters.Length == 2
                        && neg.Parameters[0] is EX_DoubleConst nOne && Math.Abs(nOne.Value - 1.0) < 1e-9
                        && neg.Parameters[1] is EX_CallMath nMul
                        && IsNativeImport(asset, nMul.StackNode, "Multiply_DoubleDouble", "KismetMathLibrary")
                        && nMul.Parameters.Length == 2 && nMul.Parameters[1] is EX_DoubleConst nTenth && Math.Abs(nTenth.Value - 0.10) < 1e-9
                        && IsDivideOf(asset, nMul.Parameters[0],
                            x => IsConvIntOfLocal(asset, x, "StackedOddsAllies"),
                            x => IsFMaxWithOne(asset, x, "StackedOddsEnemies"))) formula = true;
                    bool type2 = fn.ScriptBytecode!.OfType<EX_Let>().Any(l =>
                        LocalName(l.Variable).Contains("Type_17_") && l.Expression is EX_ByteConst bc && bc.Value == 2);
                    check(!badMax && fmax == 2 && fmaxOnes && inputs && guards && ge && tenth && formula && type2,
                        "Stacked Odds uses FMax(.,1), zero guards, E>=N +10% / N>E -10% formula with E/N inputs");
                    break;
                }
                case "EfficientFighter":
                {
                    var uber = FnPrefix(asset, "ExecuteUbergraph_");
                    var stmts = uber.ScriptBytecode!.ToList();
                    var all = AllExprs(stmts);
                    bool noMarked = !all.Any(e => e is EX_ObjectConst oc && oc.Value.IsImport()
                            && asset.Imports[Math.Abs(oc.Value.Index) - 1].ObjectName.ToString().Contains("Marked"))
                        && !all.Any(e => e is EX_CallMath cm && ImportObjName(asset, cm.StackNode) == "SpawnObject")
                        && all.OfType<EX_LocalVirtualFunction>().All(lv => lv.VirtualFunctionName.ToString() != "GetAllAliveEnemies");
                    bool getCur = all.Any(e => e is EX_LocalVirtualFunction lv
                        && lv.VirtualFunctionName.ToString() == "GetCurrentAP" && lv.Parameters.Length == 1
                        && ExprContainsLocal(lv.Parameters[0], "CallFunc_GetCurrentAP_AP"));
                    bool apGate = all.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "GreaterEqual_DoubleDouble", "KismetMathLibrary")
                        && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_DoubleConst dc && Math.Abs(dc.Value - 8.0) < 1e-9
                        && ExprContainsLocal(cm.Parameters[0], "CallFunc_GetCurrentAP_AP"));
                    bool andGate = all.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "BooleanAND", "KismetMathLibrary")
                        && cm.Parameters.Length == 2
                        && ExprContainsLocal(cm.Parameters[0], "CallFunc_BooleanAND_ReturnValue")
                        && ExprContainsLocal(cm.Parameters[1], "CheapSkateApAtLeast8"));
                    bool cost4 = all.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "LessEqual_IntInt", "KismetMathLibrary")
                        && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_IntConst ic && ic.Value == 4
                        && ExprContainsLocal(cm.Parameters[0], "CallFunc_GetSkillCost_ReturnValue"));
                    bool skill1 = all.Any(e => e is EX_ByteConst bc && bc.Value == 1)
                        && all.Any(e => ExprContainsProp(asset, e, "SkillType"));
                    int popIdx = stmts.FindIndex(s => s is EX_PopExecutionFlowIfNot);
                    int gainIdx = stmts.FindIndex(s => ExprHasCall(asset, s, "GainAP"));
                    int notifyIdx = stmts.FindIndex(s => ExprHasCall(asset, s, "NotifyLuminaPassiveEffectBuff"));
                    bool gainBehindGate = popIdx >= 0 && gainIdx > popIdx
                        && stmts[popIdx] is EX_PopExecutionFlowIfNot jn
                        && ExprContainsLocal(jn.BooleanExpression, "CallFunc_BooleanAND_ReturnValue")
                        && stmts[gainIdx] is EX_Context gainCtx
                        && ExprContainsProp(asset, gainCtx, "TargetCharacterStats")
                        && gainCtx.ContextExpression is EX_LocalVirtualFunction gvf
                        && gvf.VirtualFunctionName.ToString() == "GainAP"
                        && gvf.Parameters.Length == 2
                        && gvf.Parameters[0] is EX_IntConst one && one.Value == 1
                        && gvf.Parameters[1] is EX_ByteConst nine && nine.Value == 9;
                    bool notifyAfterGain = notifyIdx > gainIdx;
                    check(noMarked, "Cheap Skate donor Mark loop removed");
                    check(getCur && apGate && andGate && cost4 && skill1 && gainBehindGate,
                        "Cheap Skate checks SkillType 1 + cost<=4 + AP>=8 and GainAP(1) is behind the gate");
                    check(notifyAfterGain,
                        "Cheap Skate calls NotifyLuminaPassiveEffectBuff on the successful GainAP branch");
                    check(EntryOffsetsValid(asset, uber), "Cheap Skate ubergraph entry offsets are valid");
                    break;
                }
                case "Executioner":
                {
                    var fn = Fn(asset, "ProcessDealtRawDamages");
                    var stmts = fn.ScriptBytecode!.ToList();
                    var all = AllExprs(stmts);
                    bool reason3 = all.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "EqualEqual_ByteByte", "KismetMathLibrary")
                        && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 3
                        && ExprContainsProp(asset, cm.Parameters[0], "DamageReason"));
                    bool getTarget = all.Any(e => e is EX_LocalVirtualFunction lv
                        && lv.VirtualFunctionName.ToString() == "GetTargetCharacter");
                    var paths = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var lv in all.OfType<EX_LocalVirtualFunction>())
                    {
                        if (lv.VirtualFunctionName.ToString() != "IsOfArchetype" || lv.Parameters.Length != 1) continue;
                        if (lv.Parameters[0] is EX_SoftObjectConst sc && sc.Value is EX_StringConst str)
                            paths.Add(str.Value);
                    }
                    bool isBoss = all.Any(e => ExprContainsProp(asset, e, "IsBoss"))
                        && asset.Imports.Any(imp => imp.ObjectName.ToString() == "AC_jRPG_CharacterBattleStats_C");
                    int boolOrs = all.OfType<EX_CallMath>().Count(cm =>
                        IsNativeImport(asset, cm.StackNode, "BooleanOR", "KismetMathLibrary"));
                    bool notBoss = all.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "Not_PreBool", "KismetMathLibrary"));
                    bool hpPct = all.Any(e => e is EX_LocalVirtualFunction lv
                        && lv.VirtualFunctionName.ToString() == "GetCurrentHPPercentage"
                        && lv.Parameters.Length == 1 && ExprContainsLocal(lv.Parameters[0], "ExecutionerHpPercent"));
                    bool hpStrict = all.Any(e => e is EX_CallMath cm
                        && IsNativeImport(asset, cm.StackNode, "Less_DoubleDouble", "KismetMathLibrary")
                        && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_DoubleConst dc && Math.Abs(dc.Value - 0.30) < 1e-9
                        && ExprContainsLocal(cm.Parameters[0], "ExecutionerHpPercent"));
                    bool deathTouch = all.Any(e => e is EX_LocalVirtualFunction lv
                        && lv.VirtualFunctionName.ToString() == "SetAsDeathtouch");
                    bool builderRead = all.Any(e => e is EX_Context c
                        && c.ContextExpression is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == "SetAsDeathtouch"
                        && ExprContainsProp(asset, c.ObjectExpression, "SourceDamageBuilder"));
                    var jumpOffsets = stmts.OfType<EX_JumpIfNot>().Select(j => j.CodeOffset).ToList();
                    int outIdx = stmts.FindIndex(s => s is EX_LetBool lb && LocalName(lb.VariableExpression) == "Out");
                    int deathIdx = stmts.FindIndex(s => ExprHasCall(asset, s, "SetAsDeathtouch"));
                    int notifyIdx = stmts.FindIndex(s => ExprHasCall(asset, s, "NotifyLuminaPassiveEffectBuff"));
                    uint outOff = 0, off = 0;
                    for (int i = 0; i < stmts.Count; i++)
                    {
                        if (i == outIdx) outOff = off;
                        off += (uint)stmts[i].GetSize(asset);
                    }
                    bool jumpsToOut = outIdx > 0 && jumpOffsets.Count == 3 && jumpOffsets.All(o => o == outOff);
                    bool gated = jumpsToOut && deathIdx == outIdx - 2 && notifyIdx == outIdx - 1;
                    check(reason3 && getTarget && paths.SetEquals(BossArchetypePaths) && isBoss && boolOrs >= 7 && notBoss,
                        "Executioner gates Free Aim reason 3 on non-boss (IsBoss + 7 archetypes)");
                    check(hpPct && hpStrict && deathTouch && builderRead && gated,
                        "Executioner gates strict HP<30% and calls SetAsDeathtouch on SourceDamageBuilder before exit");
                    check(gated,
                        "Executioner calls NotifyLuminaPassiveEffectBuff on the successful execution branch");
                    break;
                }
                case "Overdrive":
                {
                    var uber = FnPrefix(asset, "ExecuteUbergraph_");
                    var stmts = uber.ScriptBytecode!.ToList();
                    var all = AllExprs(stmts);
                    bool costFormula = false;
                    var valueLet = stmts.OfType<EX_Let>().FirstOrDefault(l =>
                        LocalName(l.Variable) == "CallFunc_AddModifier_NewValue_ImplicitCast");
                    if (valueLet?.Expression is EX_CallMath toFloat
                        && IsNativeImport(asset, toFloat.StackNode, "Conv_DoubleToFloat", "KismetMathLibrary")
                        && toFloat.Parameters.Length == 1
                        && toFloat.Parameters[0] is EX_CallMath mul
                        && IsNativeImport(asset, mul.StackNode, "Multiply_DoubleDouble", "KismetMathLibrary")
                        && mul.Parameters.Length == 2
                        && mul.Parameters[0] is EX_CallMath conv
                        && IsNativeImport(asset, conv.StackNode, "Conv_IntToDouble", "KismetMathLibrary")
                        && conv.Parameters.Length == 1 && ExprContainsProp(asset, conv.Parameters[0], "APCost")
                        && mul.Parameters[1] is EX_DoubleConst c && Math.Abs(c.Value - 0.5001) < 1e-9)
                        costFormula = true;
                    bool addMod = all.Any(e => e is EX_FinalFunction ff
                        && IsNativeImport(asset, ff.StackNode, "AddModifier", "ModifierStack_Float")
                        && ExprContainsLocal(ff, "CallFunc_AddModifier_NewValue_ImplicitCast"));
                    check(costFormula && addMod, "Overdrive cost adds +50% of base AP (APCost * 0.5001) to AddModifier");
                    check(EntryOffsetsValid(asset, uber), "Overdrive ubergraph entry offsets are valid");
                    check(HasBattleBuff(modDir, "Overdrive", "BP_LU_Overdrive_Damage_C"),
                        "Overdrive passive BattleBuffs include the damage helper");
                    break;
                }
            }
        }

        // Helpers: Overcharged element conversion and Overdrive damage.
        var elemPath = PictosCreateKit.FindAsset(modDir, "BP_LU_OverchargedShots_Element.uasset");
        check(elemPath is not null, "Overcharged Shots element helper written");
        if (elemPath is not null)
        {
            var ea = PictosCreateKit.OpenAsset(elemPath);
            check(ea.GetNameMapIndexList().Any(n => n?.Value == "BP_LU_OverchargedShots_Element_C"),
                "OverchargedShotsElement defines its class");
            ValidateBpJumps(ea, "OverchargedShotsElement", check);
            VerifyNativeImports(ea, "OverchargedShotsElement", check);
            bool newElem = false;
            foreach (var exp in ea.Exports.OfType<NormalExport>())
                if (exp.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal))
                    foreach (var p in exp.Data)
                        if (p is EnumPropertyData e && e.Name.ToString() == "NewElement" && e.Value.ToString() == "NewEnumerator2")
                            newElem = true;
            var elemExprs = AllExprs(Fn(ea, "ProcessAttackElement").ScriptBytecode!);
            bool reason3 = elemExprs.Any(e => e is EX_CallMath cm
                && IsNativeImport(ea, cm.StackNode, "EqualEqual_ByteByte", "KismetMathLibrary")
                && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 3
                && ExprContainsProp(ea, cm.Parameters[0], "DamageReason"));
            bool modifies = elemExprs.Any(e => e is EX_LocalVirtualFunction lv
                && lv.VirtualFunctionName.ToString() == "ModifyBaseDamageElement"
                && lv.Parameters.Length >= 1 && ExprContainsProp(ea, lv.Parameters[0], "NewElement"));
            check(newElem && reason3 && modifies, "Overcharged Shots converts Free Aim damage (reason 3) to Lightning");
        }

        var dbp = PictosCreateKit.FindAsset(modDir, "BP_LU_Overdrive_Damage.uasset");
        check(dbp is not null, "Overdrive damage helper written");
        if (dbp is not null)
        {
            var da2 = PictosCreateKit.OpenAsset(dbp);
            check(da2.GetNameMapIndexList().Any(n => n?.Value == "BP_LU_Overdrive_Damage_C"),
                "OverdriveDamage defines its class");
            ValidateBpJumps(da2, "OverdriveDamage", check);
            VerifyNativeImports(da2, "OverdriveDamage", check);
            var dfn = Fn(da2, "ProcessDealtRawDamages");
            var dall = AllExprs(dfn.ScriptBytecode!);
            bool reason1 = dall.Any(e => e is EX_CallMath cm
                && IsNativeImport(da2, cm.StackNode, "EqualEqual_ByteByte", "KismetMathLibrary")
                && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 1
                && ExprContainsProp(da2, cm.Parameters[0], "DamageReason"));
            bool type2 = dfn.ScriptBytecode!.OfType<EX_Let>().Any(l =>
                LocalName(l.Variable).Contains("Type_17_") && l.Expression is EX_ByteConst bc && bc.Value == 2);
            bool val13 = dfn.ScriptBytecode!.OfType<EX_Let>().Any(l =>
                LocalName(l.Variable).Contains("Value_8_") && l.Expression is EX_DoubleConst dc && Math.Abs(dc.Value - 1.3) < 1e-9);
            bool addMod = dall.Any(e => e is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == "AddDamageModifier");
            check(reason1 && type2 && val13 && addMod, "Overdrive damage helper applies x1.3 direct on SkillCast (reason 1)");
        }

        // Exclusive Overcharged Shots drop: fail if the enemies table is missing,
        // never skip silently.
        var enemiesPath = PictosCreateKit.FindAsset(modDir, "DT_jRPG_Enemies.uasset");
        check(enemiesPath is not null, "Overcharged Shots drop check: DT_jRPG_Enemies staged");
        if (enemiesPath is not null)
        {
            var ed = new DataTableEditor(enemiesPath);
            bool lampRow = false, pinnedOnce = false, dropFields = false, elsewhere = false, multOk = false;
            static double? NumField(IList<PropertyData> fields, string name) =>
                Named(fields, name) switch
                {
                    DoublePropertyData d => d.Value,
                    FloatPropertyData f => f.Value,
                    IntPropertyData i => i.Value,
                    BytePropertyData b => b.Value,
                    _ => null,
                };
            static string ItemTableName(UAsset a, StructPropertyData drop)
            {
                if (Named(drop.Value, "Item") is not StructPropertyData item) return "";
                return Named(item.Value, "DataTable") switch
                {
                    ObjectPropertyData o => ImportObjName(a, o.Value),
                    NamePropertyData n => n.Value?.ToString() ?? "",
                    SoftObjectPropertyData s => s.Value.ToString(),
                    _ => "",
                };
            }
            foreach (var row in ed.Table.Table.Data)
            {
                var id = DataTableEditor.CleanName(row.Name);
                if (Named(row.Value, "PossibleLoot") is not ArrayPropertyData loot) continue;
                var matches = loot.Value.OfType<StructPropertyData>()
                    .Where(e => string.Equals(DropItemId(e), OverchargedShotsId, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (string.Equals(id, OverchargedShotsEnemy, StringComparison.OrdinalIgnoreCase))
                {
                    lampRow = true;
                    if (matches.Count == 1)
                    {
                        pinnedOnce = true;
                        var d = matches[0];
                        var qty = NumField(d.Value, "Quantity");
                        var chance = NumField(d.Value, "LootPercentageChance");
                        var offset = NumField(d.Value, "LootContextLevelOffset");
                        var dt = ItemTableName(ed.Asset, d);
                        dropFields = qty == 1 && chance == 100 && offset == 0
                            && (dt.Contains("DT_jRPG_Items", StringComparison.Ordinal));
                    }
                    var mult = NumField(row.Value, "LootChanceMultiplier");
                    multOk = mult is >= 1;
                }
                else if (matches.Count > 0) elsewhere = true;
            }
            check(lampRow, "Overcharged Shots drop enemy SC_LampMaster exists");
            check(pinnedOnce && dropFields,
                "Overcharged Shots SC_LampMaster drop is exactly 1 row: 100%, quantity 1, offset 0, item DataTable");
            check(multOk, "SC_LampMaster LootChanceMultiplier >= 1");
            check(!elsewhere, "Overcharged Shots absent from all other enemy rows");

            // Chests: scan any staged DT_ChestsContent override.
            int chestRefs = 0;
            var chestPath = PictosCreateKit.FindAsset(modDir, "DT_ChestsContent.uasset");
            if (chestPath is not null)
            {
                var ce = new DataTableEditor(chestPath);
                foreach (var row in ce.Table.Table.Data)
                {
                    if (Named(row.Value, "LootTableSections") is not ArrayPropertyData secs) continue;
                    foreach (var sec in secs.Value.OfType<StructPropertyData>())
                    {
                        if (Named(sec.Value, "LootEntries") is not ArrayPropertyData ents) continue;
                        foreach (var ent in ents.Value.OfType<StructPropertyData>())
                            if (Named(ent.Value, "ItemID") is NamePropertyData nm
                                && string.Equals(nm.Value?.ToString(), OverchargedShotsId, StringComparison.OrdinalIgnoreCase))
                                chestRefs++;
                    }
                }
            }
            check(chestRefs == 0, "Overcharged Shots absent from staged chest tables");

            // Merchants: row ids are item ids; scan any staged merchant tables.
            int merchantRefs = 0;
            foreach (var mp in Directory.EnumerateFiles(modDir, "DT_Merchant_*.uasset", SearchOption.AllDirectories))
            {
                var me = new DataTableEditor(mp);
                foreach (var row in me.Table.Table.Data)
                    if (string.Equals(DataTableEditor.CleanName(row.Name), OverchargedShotsId, StringComparison.OrdinalIgnoreCase))
                        merchantRefs++;
            }
            check(merchantRefs == 0, "Overcharged Shots absent from staged merchant tables");

            // Random placement guard: item_tiers.json must not mention it.
            var tiersPath = Path.Combine(EditorPaths.RepoRoot, "src", "E33ModEditor.Core", "Loot", "Data", "item_tiers.json");
            bool tierMention = File.Exists(tiersPath)
                && File.ReadAllText(tiersPath).Contains(OverchargedShotsId, StringComparison.Ordinal);
            check(!tierMention, "Overcharged Shots is not in item_tiers.json (no random placement)");
        }

        // Description sanity for the repriced/clarified rows.
        var stPath = PictosCreateKit.FindAsset(modDir, "ST_PassiveEffects.uasset");
        if (stPath is not null)
        {
            var stJson = DataTableEditor.OpenStringTable(stPath);
            string? Get(string key)
            {
                try { return stJson.TryGetValue(key, out var v) ? v : null; } catch { return null; }
            }
            var od = Get("PASSIVE_OverchargedShots_Description") ?? "";
            var sd = Get("PASSIVE_StackedOdds_Description") ?? "";
            var edName = Get("PASSIVE_EfficientFighter_Name") ?? "";
            var edDesc = Get("PASSIVE_EfficientFighter_Description") ?? "";
            check(od.Contains("spends all your AP", StringComparison.Ordinal)
                && od.Contains("increases damage by 20%", StringComparison.Ordinal),
                "Overcharged Shots description states all AP spent and 1.2 multiplier per AP");
            check(sd.Contains("outnumbered by Nevrons", StringComparison.Ordinal)
                && sd.Contains("10% more damage per extra Nevron", StringComparison.Ordinal)
                && sd.Contains("outnumber Nevrons", StringComparison.Ordinal)
                && sd.Contains("10% less damage per extra ally", StringComparison.Ordinal),
                "Stacked Odds description states per-extra-Nevron bonus and per-extra-ally penalty");
            check(edName == "Cheap Skate",
                "Cheap Skate display name");
            check(edDesc.Contains("4 AP or less", StringComparison.Ordinal) && edDesc.Contains("8 or more AP", StringComparison.Ordinal)
                && !edDesc.Contains("before paying its cost", StringComparison.Ordinal)
                && !edDesc.Contains("every qualifying Skill", StringComparison.Ordinal),
                "Cheap Skate description documents 4 AP / 8 AP thresholds");
        }
    }
}
