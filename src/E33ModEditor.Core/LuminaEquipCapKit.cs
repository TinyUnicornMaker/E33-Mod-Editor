using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.FieldTypes;
using UAssetAPI.Kismet.Bytecode;
using UAssetAPI.Kismet.Bytecode.Expressions;
using UAssetAPI.UnrealTypes;

namespace E33ModEditor.Core;

/// <summary>
/// Caps the number of manually equipped Lumina passives per character by level:
/// <c>maxManualLuminas = floor(CurrentLevel × PerLevel / LevelStep)</c>.
/// Normal/default is 1 per 2 levels (LevelStep 2); Easy is 1 per level;
/// Hard mode uses 1 per 3 levels (LevelStep 3).
///
/// <para><b>What counts.</b> Only passives in <c>EquippedPassiveEffects</c> that
/// are not currently granted by worn gear are counted
/// (<c>GetManuallyEquippedPassiveEffects</c>). The three worn Picto slots still
/// grant their passives for free and are not part of this cap. The vanilla
/// Lumina-point budget continues to apply on top of the count cap.</para>
///
/// <para><b>Enforcement points (all per character, because every
/// <c>BP_CharacterData</c> owns its own <c>CurrentLevel</c> and equipment):</b></para>
/// <list type="number">
/// <item><c>TryEquipLuminaPassive</c> — rejects a manual equip at the cap and
/// returns <c>Successful = false</c> (normal Lumina-menu path).</item>
/// <item><c>EquipLuminaPassive</c> — returns before adding when a manual passive
/// has a positive effective cost and the cap is full. Covers save loading
/// (<c>LoadCharacterState</c> calls this for every saved passive); worn-gear
/// passives have effective cost 0 and still pass.</item>
/// <item><c>SetManuallyEquippedPassiveEffects</c> — truncates an incoming manual
/// list to the cap before appending current gear passives. Covers gear-set
/// application (<c>BP_PassiveEffectsSetManager.ApplyPassiveEffectsSet</c>) and
/// any other bulk setter.</item>
/// <item><c>BP_PassiveEffectInstance.IsForbidden</c> — marks an unequipped
/// Lumina as forbidden/dimmed when the count cap is full, so the menu stops
/// presenting blocked entries as equippable. Already-equipped passives stay
/// usable/unequippable via the existing equipped check.</item>
/// <item><c>WBP_GM_LuminaElementShort.OnClicked</c> — the vanilla forbidden
/// branch called <c>SetIsSelected(Not IsFromGear)</c>, which selected a blocked
/// manual Lumina on click and made it look equipped until the list rebuilt.
/// That branch now deselects instead.</item>
/// </list>
///
/// <para>No new save field or engine hook is needed. The cap count and level-step
/// values are literals baked into the staged bytecode; re-running <see cref="Apply"/>
/// on an already-patched asset updates both literals in place.</para>
/// </summary>
public static class LuminaEquipCapKit
{
    public const string CharacterAssetStem = "BP_CharacterData";
    public const string UiAssetStem = "BP_PassiveEffectInstance";
    public const string TileAssetStem = "WBP_GM_LuminaElementShort";
    public const int DefaultPerLevel = 1;
    public const int MinPerLevel = 1;
    public const int MaxPerLevel = 10;
    /// <summary>Character levels per cap step. 1 = per level; 2 = Normal; 3 = Hard.</summary>
    public const int DefaultLevelStep = 2;
    public const int MinLevelStep = 1;
    public const int MaxLevelStep = 10;

    public const string TryEquipFunction = "TryEquipLuminaPassive";
    public const string EquipFunction = "EquipLuminaPassive";
    public const string SetManualFunction = "SetManuallyEquippedPassiveEffects";
    public const string UiFunction = "IsForbidden";
    public const string TileFunction = "OnClicked";

    private const string ManualLocal = "E33LuminaCapManual";
    private const string CountLocal = "E33LuminaCapCount";
    private const string InputCountLocal = "E33LuminaCapInputCount";
    private const string LevelProperty = "CurrentLevel";
    private const string ManuallyEquippedFn = "GetManuallyEquippedPassiveEffects";

    /// <summary>Stages and patches both assets. Returns the number of edits
    /// (four on a fresh stage; one per cap literal updated on re-apply).</summary>
    public static int Apply(string modDir, int perLevel = DefaultPerLevel,
        int levelStep = DefaultLevelStep)
    {
        perLevel = Math.Clamp(perLevel, MinPerLevel, MaxPerLevel);
        levelStep = Math.Clamp(levelStep, MinLevelStep, MaxLevelStep);
        int n = 0;

        var charPath = Stage(modDir, CharacterAssetStem);
        var charAsset = Open(charPath);
        int charEdits = PatchCharacterData(charAsset, perLevel, levelStep);
        if (charEdits > 0) charAsset.Write(charPath);
        if (!VerifyCharacterData(charPath, perLevel, levelStep))
            throw new InvalidDataException("[lumina-cap] BP_CharacterData cap patch did not verify");

        var uiPath = Stage(modDir, UiAssetStem);
        var uiAsset = Open(uiPath);
        int uiEdits = PatchUi(uiAsset, perLevel, levelStep);
        if (uiEdits > 0) uiAsset.Write(uiPath);
        if (!VerifyUi(uiPath, perLevel, levelStep))
            throw new InvalidDataException("[lumina-cap] BP_PassiveEffectInstance forbidden-state patch did not verify");

        // Vanilla's forbidden-click branch selects the tile when it is a
        // forbidden manual Lumina (SetIsSelected(not IsFromGear)); with the
        // count cap, clicking a blocked tile would look equipped until the
        // list is rebuilt. That branch only runs when BooleanOR is true, so
        // feeding BooleanOR into Not_PreBool makes the call false for both
        // forbidden manual and gear tiles. The widget contains RawExports that
        // UAssetAPI's writer corrupts, so this same-size edit is applied to the
        // .uexp bytes directly and the asset is never re-serialized.
        var tilePath = Stage(modDir, TileAssetStem);
        int tileEdits = PatchTile(tilePath);
        if (!VerifyTile(tilePath))
            throw new InvalidDataException("[lumina-cap] WBP_GM_LuminaElementShort forbidden-click patch did not verify");

        n += charEdits + uiEdits + tileEdits;
        var rate = levelStep == 1
            ? $"{perLevel} per character level"
            : $"{perLevel} per {levelStep} character levels";
        Console.WriteLine(
            $"[lumina-cap] equipped Lumina cap = {rate} " +
            "(manual Lumina only; gear passives free; TryEquip/Equip/SetManually/IsForbidden patched)");
        return n;
    }

    /// <summary>Removes the UI asset owned by this kit (the caller owns the
    /// shared BP_CharacterData lifecycle).</summary>
    public static void RemoveUi(string modDir)
    {
        foreach (var stem in new[] { UiAssetStem, TileAssetStem })
        {
            var hit = GameplayTweaksKit.FindAsset(modDir, stem + ".uasset");
            if (hit is null) continue;
            File.Delete(hit);
            var uexp = Path.ChangeExtension(hit, ".uexp");
            if (File.Exists(uexp)) File.Delete(uexp);
        }
    }

    // ───────────────────────────── verification ─────────────────────────────

    public static bool Verify(string modDir, int perLevel, int levelStep = DefaultLevelStep)
    {
        var bp = GameplayTweaksKit.FindAsset(modDir, CharacterAssetStem + ".uasset");
        var ui = GameplayTweaksKit.FindAsset(modDir, UiAssetStem + ".uasset");
        var tile = GameplayTweaksKit.FindAsset(modDir, TileAssetStem + ".uasset");
        return bp is not null && ui is not null && tile is not null
            && VerifyCharacterData(bp, perLevel, levelStep)
            && VerifyUi(ui, perLevel, levelStep) && VerifyTile(tile);
    }

    public static bool VerifyCharacterData(string uassetPath, int perLevel,
        int levelStep = DefaultLevelStep)
    {
        var asset = Open(uassetPath);
        try
        {
            var tryEquip = FindFunction(asset, TryEquipFunction);
            var equip = FindFunction(asset, EquipFunction);
            var setManual = FindFunction(asset, SetManualFunction);

            if (!HasLocal(tryEquip, ManualLocal) || !HasLocal(tryEquip, CountLocal)) return false;
            if (!HasLocal(equip, ManualLocal) || !HasLocal(equip, CountLocal)) return false;
            if (!HasLocal(setManual, InputCountLocal)) return false;

            bool tryOk = HasCall(asset, tryEquip, "GreaterEqual_IntInt")
                && HasFunctionCall(tryEquip, ManuallyEquippedFn)
                && HasCall(asset, tryEquip, "Array_Length")
                && HasCall(asset, tryEquip, "Multiply_IntInt")
                && HasCall(asset, tryEquip, "Divide_IntInt")
                && HasCapLiteral(asset, tryEquip, perLevel, levelStep);

            bool equipOk = HasFunctionCall(equip, ManuallyEquippedFn)
                && HasCall(asset, equip, "Greater_IntInt")
                && HasCall(asset, equip, "GreaterEqual_IntInt")
                && HasCall(asset, equip, "Array_Length")
                && HasCall(asset, equip, "Multiply_IntInt")
                && HasCall(asset, equip, "Divide_IntInt")
                && HasCapLiteral(asset, equip, perLevel, levelStep);

            bool setOk = HasCall(asset, setManual, "Array_Length")
                && HasCall(asset, setManual, "Greater_IntInt")
                && HasCall(asset, setManual, "Array_Resize")
                && HasCall(asset, setManual, "Multiply_IntInt")
                && HasCall(asset, setManual, "Divide_IntInt")
                && HasCapLiteral(asset, setManual, perLevel, levelStep);

            if (!tryOk || !equipOk || !setOk) return false;
            PartyFiveKit.VerifyJumps(asset, tryEquip);
            PartyFiveKit.VerifyJumps(asset, equip);
            PartyFiveKit.VerifyJumps(asset, setManual);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool VerifyUi(string uassetPath, int perLevel,
        int levelStep = DefaultLevelStep)
    {
        var asset = Open(uassetPath);
        try
        {
            var fn = FindFunction(asset, UiFunction);
            if (!HasLocal(fn, ManualLocal) || !HasLocal(fn, CountLocal)) return false;
            if (!HasFunctionCall(fn, ManuallyEquippedFn)) return false;
            if (!HasCall(asset, fn, "Array_Contains")
                || !HasCall(asset, fn, "Array_Length") || !HasCall(asset, fn, "BooleanAND")
                || !HasCall(asset, fn, "Less_IntInt") || !HasCall(asset, fn, "BooleanOR")
                || !HasCall(asset, fn, "Multiply_IntInt") || !HasCall(asset, fn, "Divide_IntInt"))
                return false;
            if (!HasCapLiteral(asset, fn, perLevel, levelStep)) return false;
            // The existing equipped-list read must stay EquippedPassiveEffects;
            // the new cap read must be a single OwnerData.CurrentLevel context.
            int equippedReads = 0, levelReads = 0;
            MayhemFixKit.Walk(fn.ScriptBytecode!, e =>
            {
                if (e is not EX_Context ctx || ctx.ContextExpression is not EX_InstanceVariable iv)
                    return;
                var name = FieldName(iv.Variable);
                if (name == "EquippedPassiveEffects") equippedReads++;
                if (name == LevelProperty && ctx.ObjectExpression is EX_InstanceVariable) levelReads++;
            });
            if (equippedReads != 1 || levelReads != 1) return false;
            PartyFiveKit.VerifyJumps(asset, fn);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool VerifyTile(string uassetPath)
    {
        var asset = Open(uassetPath);
        try
        {
            var fn = FindFunction(asset, TileFunction);
            if (!HasCall(asset, fn, "SetIsSelected")) return false;
            if (!IsTilePatched(asset, fn)) return false;
            PartyFiveKit.VerifyJumps(asset, fn);
            return true;
        }
        catch
        {
            return false;
        }
    }

    // ───────────────────────────── patching ─────────────────────────────

    private static bool IsTilePatched(UAsset asset, FunctionExport fn)
    {
        foreach (var s in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
        {
            if (s is not EX_LetBool lb
                || FieldName(lb.VariableExpression) != "CallFunc_Not_PreBool_ReturnValue") continue;
            if (lb.AssignmentExpression is not EX_CallMath cm
                || ImportName(asset, cm.StackNode) != "Not_PreBool"
                || cm.Parameters is not { Length: 1 }) continue;
            if (cm.Parameters[0] is EX_LocalVariable lv
                && FieldName(lv.Variable) == "CallFunc_BooleanOR_ReturnValue")
                return true;
        }
        return false;
    }

    private static int PatchTile(string uassetPath)
    {
        var asset = Open(uassetPath);
        var fn = FindFunction(asset, TileFunction);
        if (IsTilePatched(asset, fn)) return 0;

        EX_LetBool? let = null;
        foreach (var s in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
        {
            if (s is EX_LetBool lb
                && FieldName(lb.VariableExpression) == "CallFunc_Not_PreBool_ReturnValue")
            {
                let = lb;
                break;
            }
        }
        if (let?.AssignmentExpression is not EX_CallMath cm
            || ImportName(asset, cm.StackNode) != "Not_PreBool"
            || cm.Parameters is not { Length: 1 }
            || cm.Parameters[0] is not EX_LocalVariable fromGearRead
            || FieldName(fromGearRead.Variable) != "CallFunc_IsFromGear_IsFromGear_1")
            throw new InvalidDataException("[lumina-cap] tile OnClicked forbidden Not_PreBool statement missing");

        // Clone the statement and redirect Not_PreBool's input to the
        // BooleanOR local, which is guaranteed true inside the forbidden
        // branch. Size is identical (both are 9-byte bool local reads).
        var patched = (EX_LetBool)MayhemFixKit.CloneKismet(let);
        var patchedCall = (EX_CallMath)patched.AssignmentExpression;
        patchedCall.Parameters[0] = new EX_LocalVariable
        {
            Variable = LocalPtr(asset, fn, "CallFunc_BooleanOR_ReturnValue"),
        };

        var oldBytes = SerializeExpression(asset, let);
        var newBytes = SerializeExpression(asset, patched);
        if (oldBytes.Length != newBytes.Length)
            throw new InvalidDataException("[lumina-cap] tile forbidden-click edit changed bytecode size");
        if (oldBytes.AsSpan().SequenceEqual(newBytes))
            return 0;

        var uexpPath = Path.ChangeExtension(uassetPath, ".uexp");
        if (!File.Exists(uexpPath))
            throw new FileNotFoundException("[lumina-cap] tile .uexp missing", uexpPath);
        var bytes = File.ReadAllBytes(uexpPath);
        int hit = bytes.AsSpan().IndexOf(oldBytes);
        if (hit < 0)
            throw new InvalidDataException("[lumina-cap] tile OnClicked statement bytes not found in .uexp");
        if (bytes.AsSpan(hit + oldBytes.Length).IndexOf(oldBytes) >= 0)
            throw new InvalidDataException("[lumina-cap] tile OnClicked statement bytes are not unique");
        newBytes.CopyTo(bytes.AsSpan(hit));
        File.WriteAllBytes(uexpPath, bytes);
        return 1;
    }

    private static byte[] SerializeExpression(UAsset asset, KismetExpression expr)
    {
        using var ms = new MemoryStream();
        var writer = new AssetBinaryWriter(ms, asset);
        ExpressionSerializer.WriteExpression(expr, writer);
        writer.Flush();
        return ms.ToArray();
    }

    private static int PatchCharacterData(UAsset asset, int perLevel, int levelStep)
    {
        int changed = 0;

        var tryEquip = FindFunction(asset, TryEquipFunction);
        if (HasLocal(tryEquip, ManualLocal))
            changed += UpdateCapLiterals(asset, tryEquip, perLevel, levelStep);
        else
        {
            PatchTryEquip(asset, tryEquip, perLevel, levelStep);
            changed++;
        }

        var equip = FindFunction(asset, EquipFunction);
        if (HasLocal(equip, ManualLocal))
            changed += UpdateCapLiterals(asset, equip, perLevel, levelStep);
        else
        {
            PatchEquip(asset, equip, perLevel, levelStep);
            changed++;
        }

        var setManual = FindFunction(asset, SetManualFunction);
        if (HasLocal(setManual, InputCountLocal))
            changed += UpdateCapLiterals(asset, setManual, perLevel, levelStep);
        else
        {
            PatchSetManually(asset, setManual, perLevel, levelStep);
            changed++;
        }

        return changed;
    }

    private static int PatchUi(UAsset asset, int perLevel, int levelStep)
    {
        var fn = FindFunction(asset, UiFunction);
        if (HasLocal(fn, ManualLocal))
            return UpdateCapLiterals(asset, fn, perLevel, levelStep);
        PatchIsForbidden(asset, fn, perLevel, levelStep);
        return 1;
    }

    /// <summary>Normal Lumina-menu path: reject before vanilla's affordability
    /// check when the manual count is already at the level cap.</summary>
    private static void PatchTryEquip(UAsset asset, FunctionExport fn, int perLevel, int levelStep)
    {
        var stmts = RequireBytecode(fn);
        var manualPtr = AddNameArrayLocal(asset, fn, ManualLocal);
        var countPtr = AddIntLocal(asset, fn, CountLocal);
        var arrayLibCdo = EnsureArrayLibraryCdo(asset);
        var arrayLength = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetArrayLibrary", "Array_Length");
        var greaterEqual = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "GreaterEqual_IntInt");
        var multiply = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "Multiply_IntInt");
        var divide = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "Divide_IntInt");
        var levelTpl = FindCurrentLevelTemplate(asset);
        var successVarTpl = FindBoolOutVariable(fn, "Successful");

        EX_LocalVariable L(KismetPropertyPointer p) => new() { Variable = p };

        var outCall = new EX_LocalVirtualFunction
        {
            VirtualFunctionName = FName.FromString(asset, ManuallyEquippedFn),
            Parameters = new KismetExpression[] { L(manualPtr) },
        };
        var countLet = MakeArrayLengthLet(asset, arrayLibCdo, arrayLength, manualPtr, countPtr);
        var reached = new EX_JumpIfNot
        {
            CodeOffset = 0xFFFFFFFE,
            BooleanExpression = new EX_CallMath
            {
                StackNode = greaterEqual,
                Parameters = new KismetExpression[]
                {
                    L(countPtr),
                    CapExpr(multiply, divide, MayhemFixKit.CloneKismet(levelTpl), perLevel, levelStep),
                },
            },
        };
        var fail = new EX_LetBool
        {
            VariableExpression = (KismetExpression)MayhemFixKit.CloneKismet(successVarTpl),
            AssignmentExpression = new EX_False(),
        };
        var ret = new EX_Return { ReturnExpression = new EX_Nothing() };

        var inserted = new KismetExpression[] { outCall, countLet, reached, fail, ret };
        uint insertOff = 0; // inserted at function entry
        uint added = (uint)inserted.Sum(s => (long)s.GetSize(asset));
        ShiftTargetsAtOrAfter(asset, fn, insertOff, added);
        stmts.InsertRange(0, inserted);
        fn.ScriptBytecode = stmts.ToArray();
        reached.CodeOffset = insertOff + added;
        Finish(asset, fn);
    }

    /// <summary>Low-level equip funnel (save load, direct calls). Gear passives
    /// have effective cost 0 and bypass the count guard; a manual passive at a
    /// positive effective cost is dropped when the cap is full.</summary>
    private static void PatchEquip(UAsset asset, FunctionExport fn, int perLevel, int levelStep)
    {
        var stmts = RequireBytecode(fn);
        int idx = stmts.FindIndex(s => s is EX_LetBool lb
            && FieldName(lb.VariableExpression) == "CallFunc_CanEquipLuminaPassive_ReturnValue");
        if (idx < 0)
            throw new InvalidDataException("[lumina-cap] EquipLuminaPassive CanEquip statement missing");
        // Insert after the CanEquip call, which writes EffectiveCost.
        int insertIndex = idx + 1;

        var manualPtr = AddNameArrayLocal(asset, fn, ManualLocal);
        var countPtr = AddIntLocal(asset, fn, CountLocal);
        var arrayLibCdo = EnsureArrayLibraryCdo(asset);
        var arrayLength = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetArrayLibrary", "Array_Length");
        var greater = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "Greater_IntInt");
        var greaterEqual = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "GreaterEqual_IntInt");
        var multiply = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "Multiply_IntInt");
        var divide = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "Divide_IntInt");
        var levelTpl = FindCurrentLevelTemplate(asset);

        EX_LocalVariable L(KismetPropertyPointer p) => new() { Variable = p };
        var costPtr = LocalPtr(asset, fn, "CallFunc_CanEquipLuminaPassive_EffectiveCost");

        var skipFree = new EX_JumpIfNot
        {
            CodeOffset = 0xFFFFFFFE,
            BooleanExpression = new EX_CallMath
            {
                StackNode = greater,
                Parameters = new KismetExpression[]
                {
                    L(costPtr),
                    new EX_IntConst { Value = 0 },
                },
            },
        };
        var outCall = new EX_LocalVirtualFunction
        {
            VirtualFunctionName = FName.FromString(asset, ManuallyEquippedFn),
            Parameters = new KismetExpression[] { L(manualPtr) },
        };
        var countLet = MakeArrayLengthLet(asset, arrayLibCdo, arrayLength, manualPtr, countPtr);
        // EX_JumpIfNot jumps when the expression is false: jump past the guard
        // while below the cap, fall through to the early return at the cap.
        var skipBelowCap = new EX_JumpIfNot
        {
            CodeOffset = 0xFFFFFFFE,
            BooleanExpression = new EX_CallMath
            {
                StackNode = greaterEqual,
                Parameters = new KismetExpression[]
                {
                    L(countPtr),
                    CapExpr(multiply, divide, MayhemFixKit.CloneKismet(levelTpl), perLevel, levelStep),
                },
            },
        };
        var ret = new EX_Return { ReturnExpression = new EX_Nothing() };
        var inserted = new KismetExpression[] { skipFree, outCall, countLet, skipBelowCap, ret };

        uint insertOff = 0;
        for (int i = 0; i < insertIndex; i++) insertOff += (uint)stmts[i].GetSize(asset);
        uint added = (uint)inserted.Sum(s => (long)s.GetSize(asset));
        ShiftTargetsAtOrAfter(asset, fn, insertOff, added);
        stmts.InsertRange(insertIndex, inserted);
        fn.ScriptBytecode = stmts.ToArray();
        skipFree.CodeOffset = insertOff + added;
        skipBelowCap.CodeOffset = insertOff + added;
        Finish(asset, fn);
    }

    /// <summary>Bulk setter used by the gear-set manager. Truncates the incoming
    /// manual array to the cap before vanilla appends current gear passives.</summary>
    private static void PatchSetManually(UAsset asset, FunctionExport fn, int perLevel, int levelStep)
    {
        var stmts = RequireBytecode(fn);
        EX_LocalOutVariable? arrayTpl = null;
        MayhemFixKit.Walk(stmts.ToArray(), e =>
        {
            if (arrayTpl is null && e is EX_LocalOutVariable lo && FieldName(lo.Variable) == "Array")
                arrayTpl = lo;
        });
        if (arrayTpl is null)
            throw new InvalidDataException("[lumina-cap] SetManuallyEquippedPassiveEffects Array parameter missing");

        var countPtr = AddIntLocal(asset, fn, InputCountLocal);
        var arrayLibCdo = EnsureArrayLibraryCdo(asset);
        var arrayLength = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetArrayLibrary", "Array_Length");
        var arrayResize = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetArrayLibrary", "Array_Resize");
        var greater = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "Greater_IntInt");
        var multiply = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "Multiply_IntInt");
        var divide = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "Divide_IntInt");
        var levelTpl = FindCurrentLevelTemplate(asset);

        EX_LocalVariable L(KismetPropertyPointer p) => new() { Variable = p };
        KismetExpression ArrayRead() => (KismetExpression)MayhemFixKit.CloneKismet(arrayTpl!);
        KismetExpression Cap() => CapExpr(multiply, divide,
            MayhemFixKit.CloneKismet(levelTpl), perLevel, levelStep);

        var countLet = MakeArrayLengthLet(asset, arrayLibCdo, arrayLength, ArrayRead(), countPtr);
        var overCap = new EX_JumpIfNot
        {
            CodeOffset = 0xFFFFFFFE,
            BooleanExpression = new EX_CallMath
            {
                StackNode = greater,
                Parameters = new KismetExpression[] { L(countPtr), Cap() },
            },
        };
        var resize = new EX_Context
        {
            ObjectExpression = new EX_ObjectConst { Value = arrayLibCdo },
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_FinalFunction
            {
                StackNode = arrayResize,
                Parameters = new KismetExpression[] { ArrayRead(), Cap() },
            },
        };
        var inserted = new KismetExpression[] { countLet, overCap, resize };

        uint insertOff = 0;
        uint added = (uint)inserted.Sum(s => (long)s.GetSize(asset));
        ShiftTargetsAtOrAfter(asset, fn, insertOff, added);
        stmts.InsertRange(0, inserted);
        fn.ScriptBytecode = stmts.ToArray();
        overCap.CodeOffset = insertOff + added;
        Finish(asset, fn);
    }

    /// <summary>Lumina-menu tile state: forbidden unless equipped or
    /// (affordable and manual count below the cap).</summary>
    private static void PatchIsForbidden(UAsset asset, FunctionExport fn, int perLevel, int levelStep)
    {
        var stmts = RequireBytecode(fn);

        int orIdx = stmts.FindIndex(s => s is EX_LetBool lb
            && lb.AssignmentExpression is EX_CallMath cm
            && ImportName(asset, cm.StackNode) == "BooleanOR"
            && cm.Parameters is { Length: 2 });
        if (orIdx < 0)
            throw new InvalidDataException("[lumina-cap] IsForbidden affordability OR statement missing");
        var orLet = (EX_LetBool)stmts[orIdx];
        uint oldOrSize = (uint)orLet.GetSize(asset);
        var orCall = (EX_CallMath)orLet.AssignmentExpression;

        EX_Context? ownerPropTpl = null;
        EX_InstanceVariable? ownerDataTpl = null;
        MayhemFixKit.Walk(stmts.ToArray(), e =>
        {
            if (e is EX_Context ctx
                && ctx.ObjectExpression is EX_InstanceVariable obj
                && FieldName(obj.Variable) == "OwnerData")
            {
                ownerDataTpl ??= obj;
                if (ownerPropTpl is null && ctx.ContextExpression is EX_InstanceVariable)
                    ownerPropTpl = ctx;
            }
        });
        if (ownerDataTpl is null || ownerPropTpl is null)
            throw new InvalidDataException("[lumina-cap] IsForbidden OwnerData property read template missing");

        var manualPtr = AddNameArrayLocal(asset, fn, ManualLocal);
        var countPtr = AddIntLocal(asset, fn, CountLocal);
        var arrayLibCdo = EnsureArrayLibraryCdo(asset);
        var arrayLength = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetArrayLibrary", "Array_Length");
        var booleanAnd = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "BooleanAND");
        var less = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "Less_IntInt");
        var multiply = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "Multiply_IntInt");
        var divide = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetMathLibrary", "Divide_IntInt");

        if (ownerPropTpl.ContextExpression is not EX_InstanceVariable equippedIv)
            throw new InvalidDataException("[lumina-cap] OwnerData property read is not an instance variable");

        EX_LocalVariable L(KismetPropertyPointer p) => new() { Variable = p };
        EX_InstanceVariable OwnerData() => new()
        {
            Variable = ClonePointer(asset, ownerDataTpl.Variable),
        };

        var outCall = new EX_Context
        {
            ObjectExpression = OwnerData(),
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, ManuallyEquippedFn),
                Parameters = new KismetExpression[] { L(manualPtr) },
            },
        };
        var countLet = MakeArrayLengthLet(asset, arrayLibCdo, arrayLength, manualPtr, countPtr);

        // Clone the property-read context with fresh pointers; MayhemFixKit's
        // generic clone shares KismetPropertyPointer references, and mutating
        // one here would also rewrite the existing EquippedPassiveEffects read.
        var ownerLevel = new EX_Context
        {
            ObjectExpression = OwnerData(),
            RValuePointer = ClonePointer(asset, ownerPropTpl.RValuePointer, LevelProperty),
            ContextExpression = new EX_InstanceVariable
            {
                Variable = ClonePointer(asset, equippedIv.Variable, LevelProperty),
            },
        };

        var underCap = new EX_CallMath
        {
            StackNode = less,
            Parameters = new KismetExpression[]
            {
                L(countPtr),
                CapExpr(multiply, divide, ownerLevel, perLevel, levelStep),
            },
        };

        // Existing: ok = afford OR equipped. New: ok = equipped OR (afford AND underCap).
        var afford = (KismetExpression)MayhemFixKit.CloneKismet(orCall.Parameters[0]);
        var equipped = (KismetExpression)MayhemFixKit.CloneKismet(orCall.Parameters[1]);
        bool affordIsFirst = true; // vanilla order: LessEqual (afford) then Array_Contains (equipped)
        if (affordIsFirst)
        {
            orCall.Parameters = new KismetExpression[]
            {
                equipped,
                new EX_CallMath
                {
                    StackNode = booleanAnd,
                    Parameters = new KismetExpression[] { afford, underCap },
                },
            };
        }

        // Grow the OR statement first, then insert the count computation before it.
        uint newOrSize = (uint)orLet.GetSize(asset);
        long grow = (long)newOrSize - oldOrSize;
        uint orOff = 0;
        for (int i = 0; i < orIdx; i++) orOff += (uint)stmts[i].GetSize(asset);
        if (grow != 0) ShiftTargetsAtOrAfter(asset, fn, orOff + oldOrSize, grow);

        var inserted = new KismetExpression[] { outCall, countLet };
        uint added = (uint)inserted.Sum(s => (long)s.GetSize(asset));
        if (added != 0) ShiftTargetsAtOrAfter(asset, fn, orOff, added);
        stmts.InsertRange(orIdx, inserted);
        fn.ScriptBytecode = stmts.ToArray();
        Finish(asset, fn);
    }

    // ───────────────────────────── helpers ─────────────────────────────

    private static int UpdateCapLiterals(UAsset asset, FunctionExport fn, int perLevel, int levelStep)
    {
        int changed = 0;
        MayhemFixKit.Walk(fn.ScriptBytecode!, e =>
        {
            if (e is not EX_CallMath cm || cm.Parameters is not { Length: 2 }) return;
            var fnName = ImportName(asset, cm.StackNode);
            if (fnName == "Multiply_IntInt"
                && cm.Parameters[1] is EX_IntConst perLit
                && IsCurrentLevelExpr(cm.Parameters[0]))
            {
                if (perLit.Value != perLevel) { perLit.Value = perLevel; changed++; }
                return;
            }
            if (fnName == "Divide_IntInt"
                && cm.Parameters[0] is EX_CallMath mul
                && ImportName(asset, mul.StackNode) == "Multiply_IntInt"
                && mul.Parameters is { Length: 2 }
                && IsCurrentLevelExpr(mul.Parameters[0])
                && cm.Parameters[1] is EX_IntConst stepLit)
            {
                if (stepLit.Value != levelStep) { stepLit.Value = levelStep; changed++; }
            }
        });
        if (changed > 0) Finish(asset, fn);
        return changed > 0 ? 1 : 0;
    }

    private static bool HasCapLiteral(UAsset asset, FunctionExport fn, int perLevel, int levelStep)
    {
        bool ok = false;
        MayhemFixKit.Walk(fn.ScriptBytecode!, e =>
        {
            if (e is not EX_CallMath cm || ImportName(asset, cm.StackNode) != "Divide_IntInt"
                || cm.Parameters is not { Length: 2 }) return;
            if (cm.Parameters[1] is not EX_IntConst stepLit || stepLit.Value != levelStep) return;
            if (cm.Parameters[0] is not EX_CallMath mul
                || ImportName(asset, mul.StackNode) != "Multiply_IntInt"
                || mul.Parameters is not { Length: 2 }) return;
            if (mul.Parameters[1] is EX_IntConst perLit && perLit.Value == perLevel
                && IsCurrentLevelExpr(mul.Parameters[0]))
                ok = true;
        });
        return ok;
    }

    private static EX_CallMath CapExpr(FPackageIndex multiply, FPackageIndex divide,
        KismetExpression level, int perLevel, int levelStep) => new()
    {
        StackNode = divide,
        Parameters = new KismetExpression[]
        {
            new EX_CallMath
            {
                StackNode = multiply,
                Parameters = new KismetExpression[]
                {
                    level,
                    new EX_IntConst { Value = perLevel },
                },
            },
            new EX_IntConst { Value = levelStep },
        },
    };

    private static bool IsCurrentLevelExpr(KismetExpression e) => e switch
    {
        EX_InstanceVariable iv => FieldName(iv.Variable) == LevelProperty,
        EX_Context ctx => ctx.ContextExpression is EX_InstanceVariable iv2
                          && FieldName(iv2.Variable) == LevelProperty,
        _ => false,
    };

    private static EX_InstanceVariable FindCurrentLevelTemplate(UAsset asset)
    {
        foreach (var fn in asset.Exports.OfType<FunctionExport>())
        {
            if (fn.ScriptBytecode is null) continue;
            EX_InstanceVariable? found = null;
            MayhemFixKit.Walk(fn.ScriptBytecode, e =>
            {
                if (found is null && e is EX_InstanceVariable iv && FieldName(iv.Variable) == LevelProperty)
                    found = iv;
            });
            if (found is not null) return found;
        }
        throw new InvalidDataException("[lumina-cap] BP_CharacterData.CurrentLevel property read not found");
    }

    private static EX_LocalOutVariable FindBoolOutVariable(FunctionExport fn, string name)
    {
        EX_LocalOutVariable? found = null;
        MayhemFixKit.Walk(fn.ScriptBytecode!, e =>
        {
            if (found is null && e is EX_LocalOutVariable lv && FieldName(lv.Variable) == name)
                found = lv;
        });
        return found ?? throw new InvalidDataException($"[lumina-cap] out variable {name} not found");
    }

    private static EX_Let MakeArrayLengthLet(
        UAsset asset, FPackageIndex arrayLibCdo, FPackageIndex arrayLength,
        KismetPropertyPointer arrayPtr, KismetPropertyPointer countPtr)
        => MakeArrayLengthLet(asset, arrayLibCdo, arrayLength,
            new EX_LocalVariable { Variable = arrayPtr }, countPtr);

    private static EX_Let MakeArrayLengthLet(
        UAsset asset, FPackageIndex arrayLibCdo, FPackageIndex arrayLength,
        KismetExpression arrayRead, KismetPropertyPointer countPtr)
    {
        var read = new EX_Context
        {
            ObjectExpression = new EX_ObjectConst { Value = arrayLibCdo },
            RValuePointer = countPtr,
            ContextExpression = new EX_FinalFunction
            {
                StackNode = arrayLength,
                Parameters = new KismetExpression[] { arrayRead },
            },
        };
        return new EX_Let
        {
            Value = countPtr,
            Variable = new EX_LocalVariable { Variable = countPtr },
            Expression = read,
        };
    }

    private static KismetPropertyPointer ClonePointer(
        UAsset asset, KismetPropertyPointer? src, string? renameFirst = null)
    {
        var copy = new KismetPropertyPointer();
        if (src?.New is not null)
        {
            var path = (src.New.Path ?? Array.Empty<FName>()).ToArray();
            copy.New = new FFieldPath(path, src.New.ResolvedOwner ?? FPackageIndex.FromRawIndex(0), -1);
        }
        if (src?.Old is not null)
            copy.Old = FPackageIndex.FromRawIndex(src.Old.Index);
        if (renameFirst is not null && copy.New?.Path is { Length: > 0 } newPath)
            newPath[0] = FName.FromString(asset, renameFirst);
        return copy;
    }

    private static KismetPropertyPointer AddNameArrayLocal(UAsset asset, FunctionExport fn, string name)
        => AddLocal(asset, fn, name, new FArrayProperty
        {
            SerializedType = FName.FromString(asset, "ArrayProperty"),
            ElementSize = 16,
            Inner = new FGenericProperty
            {
                Name = FName.FromString(asset, name),
                SerializedType = FName.FromString(asset, "NameProperty"),
                ElementSize = 12,
            },
        });

    private static KismetPropertyPointer AddIntLocal(UAsset asset, FunctionExport fn, string name)
        => AddLocal(asset, fn, name, new FGenericProperty
        {
            SerializedType = FName.FromString(asset, "IntProperty"),
            ElementSize = 4,
        });

    private static KismetPropertyPointer AddLocal(UAsset asset, FunctionExport fn, string name, FProperty prop)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        var existing = props.FirstOrDefault(p => p.Name.ToString() == name);
        if (existing is not null)
        {
            NormalizeArrayDim(existing);
            fn.LoadedProperties = props.ToArray();
            return LocalPtr(asset, fn, name);
        }
        prop.Name = FName.FromString(asset, name);
        prop.PropertyFlags = EPropertyFlags.CPF_None;
        prop.RepIndex = 0;
        NormalizeArrayDim(prop);
        props.Add(prop);
        fn.LoadedProperties = props.ToArray();
        return LocalPtr(asset, fn, name);
    }

    private static void NormalizeArrayDim(FProperty prop)
    {
        prop.ArrayDim = EArrayDim.TArray;
        if (prop is FArrayProperty array && array.Inner is not null)
            NormalizeArrayDim(array.Inner);
    }

    private static bool HasLocal(FunctionExport fn, string name) =>
        (fn.LoadedProperties ?? Array.Empty<FProperty>())
            .Any(p => p.Name.ToString() == name && p.ArrayDim == EArrayDim.TArray);

    private static KismetPropertyPointer LocalPtr(UAsset asset, FunctionExport fn, string name) =>
        new(new FFieldPath(
            new[] { FName.FromString(asset, name) },
            FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));

    private static FPackageIndex EnsureArrayLibraryCdo(UAsset asset)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
            if (asset.Imports[i].ObjectName.ToString() == "Default__KismetArrayLibrary")
                return FPackageIndex.FromImport(i);
        FPackageIndex? enginePkg = null;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == "/Script/Engine" && imp.ClassName.ToString() == "Package")
            {
                enginePkg = FPackageIndex.FromImport(i);
                break;
            }
        }
        enginePkg ??= asset.AddImport(new Import("/Script/CoreUObject", "Package",
            FPackageIndex.FromRawIndex(0), "/Script/Engine", false, asset));
        return asset.AddImport(new Import("/Script/Engine", "KismetArrayLibrary",
            enginePkg, "Default__KismetArrayLibrary", false, asset));
    }

    private static FunctionExport FindFunction(UAsset asset, string name) =>
        asset.Exports.OfType<FunctionExport>().FirstOrDefault(f => f.ObjectName.ToString() == name)
        ?? throw new InvalidDataException($"[lumina-cap] function {name} not found");

    private static List<KismetExpression> RequireBytecode(FunctionExport fn) =>
        fn.ScriptBytecode?.ToList()
        ?? throw new InvalidDataException($"[lumina-cap] {fn.ObjectName} has no bytecode");

    private static void Finish(UAsset asset, FunctionExport fn)
    {
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    private static void ShiftTargetsAtOrAfter(UAsset asset, FunctionExport fn, uint point, long delta)
    {
        if (delta == 0) return;
        uint pos = 0;
        foreach (var st in fn.ScriptBytecode!)
            st.Visit(asset, ref pos, (e, _) =>
            {
                switch (e)
                {
                    case EX_Jump j when j.CodeOffset >= point:
                        j.CodeOffset = (uint)(j.CodeOffset + delta); break;
                    case EX_JumpIfNot jn when jn.CodeOffset >= point:
                        jn.CodeOffset = (uint)(jn.CodeOffset + delta); break;
                    case EX_PushExecutionFlow pf when pf.PushingAddress >= point:
                        pf.PushingAddress = (uint)(pf.PushingAddress + delta); break;
                    case EX_SwitchValue sv:
                        if (sv.EndGotoOffset >= point) sv.EndGotoOffset = (uint)(sv.EndGotoOffset + delta);
                        for (int i = 0; i < sv.Cases.Length; i++)
                            if (sv.Cases[i].NextOffset >= point)
                                sv.Cases[i].NextOffset = (uint)(sv.Cases[i].NextOffset + delta);
                        break;
                }
            });
    }

    private static string? ImportName(UAsset asset, FPackageIndex? idx)
    {
        if (idx is null || !idx.IsImport()) return null;
        int i = Math.Abs(idx.Index) - 1;
        return i >= 0 && i < asset.Imports.Count ? asset.Imports[i].ObjectName.ToString() : null;
    }

    private static bool HasCall(UAsset asset, FunctionExport fn, string name)
    {
        bool found = false;
        MayhemFixKit.Walk(fn.ScriptBytecode!, e =>
        {
            if (found) return;
            if (e is EX_CallMath cm && ImportName(asset, cm.StackNode) == name) found = true;
            if (e is EX_FinalFunction ff && ImportName(asset, ff.StackNode) == name) found = true;
        });
        return found;
    }

    private static bool HasFunctionCall(FunctionExport fn, string name)
    {
        bool found = false;
        MayhemFixKit.Walk(fn.ScriptBytecode!, e =>
        {
            if (found) return;
            if (e is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == name) found = true;
            if (e is EX_VirtualFunction v && v.VirtualFunctionName.ToString() == name) found = true;
        });
        return found;
    }

    private static string FieldName(KismetPropertyPointer? p) =>
        p?.New?.Path?.FirstOrDefault()?.ToString() ?? p?.ToString() ?? "";

    private static string FieldName(KismetExpression? e) => e is EX_VariableBase vb ? FieldName(vb.Variable) : "";

    // ───────────────────────────── staging / IO ─────────────────────────────

    private static string Stage(string modDir, string stem)
    {
        var existing = GameplayTweaksKit.FindAsset(modDir, stem + ".uasset");
        if (existing is not null) return existing;

        var dir = Path.Combine(EditorPaths.RepoRoot, "work", "tables", "lumina_cap");
        var src = FileCopy.FindUnder(dir, stem + ".uasset")
            ?? FileCopy.FindTablesAsset(stem + ".uasset");
        if (src is null)
        {
            Directory.CreateDirectory(dir);
            using (Packer.DonorExtract.SuspendMods())
                new Retoc().ToLegacy(dir, stem);
            src = FileCopy.FindUnder(dir, stem + ".uasset")
                ?? throw new FileNotFoundException($"[lumina-cap] {stem}.uasset not found after extraction");
        }
        var idx = src.IndexOf("Sandfall", StringComparison.Ordinal);
        if (idx < 0) throw new InvalidDataException($"[lumina-cap] {stem} is not under Sandfall/");
        var dest = Path.Combine(modDir, src[idx..]);
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        FileCopy.AssetPair(src, dest);
        return dest;
    }

    private static UAsset Open(string path)
    {
        var map = DataTableEditor.Mappings;
        return map != null
            ? new UAsset(path, EngineVersion.VER_UE5_4, map)
            : new UAsset(path, EngineVersion.VER_UE5_4);
    }
}
