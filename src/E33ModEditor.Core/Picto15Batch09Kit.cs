using E33ModEditor.Core.Localization;
using Newtonsoft.Json.Linq;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.FieldTypes;
using UAssetAPI.Kismet.Bytecode;
using UAssetAPI.Kismet.Bytecode.Expressions;
using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.PropertyTypes.Structs;
using UAssetAPI.UnrealTypes;
using UAssetAPI.UnrealTypes.EngineEnums;

namespace E33ModEditor.Core;

/// <summary>
/// Batch 09 — Curse / Aim / AP / Adrenaline.
///
/// Implemented:
///  - Alicia's Curse I: AutoCurse clone applying vanilla BP_BattleBuff_Silence
///    marked permanent for the battle (SetPermanent, so it is removed at
///    battle end and never lingers after unequipping) + BaseAttack+25 clone
///    retuned to +50% Base Attack.
///  - Alicia's Curse II: APDiscount clone patched to set every Skill whose
///    current cost >= 10 to a flat 33 AP via a derived cost modifier +
///    ElementalDMG+ (Fire skills) clone retuned to +50% damage.
///  - Ricochet I–III: BP_LU_FreeAimDoubleShot clones with an independent 10%
///    RandomBoolWithWeight roll and 5% / 10% / 15% additional damage to
///    another random enemy; each tier is its own passive so equipping
///    multiple tiers makes independent rolls.
///  - Penetrating Shot / Attack: inert marker passives; the actual per-wearer,
///    per-hit defense bypass is inserted into BP_BattleDamages.ApplyDefense by
///    ApplyLateHooks (before defense calculation) using the source character's
///    BattleBuffComponent.HasBuffOfClass(BP_LU_PenetratingShot_C /
///    BP_LU_PenetratingAttack_C) gated on DamageReason 3 / 4.
///  - Focused Shot: FreeAimDamage+25 clone using its otherwise-unused
///    AbsoluteDamageModifier double as last-shot world timestamp. A free-aim
///    hit >= 5s after the previous free-aim hit adds +10% (balancing row
///    FocusedShot_DamageIncrease) and every free-aim hit refreshes the stamp.
///    Assumption: multi-hit FreeAim shots fire ProcessDealtRawDamages per hit,
///    so a later hit of the same shot refreshes the timestamp and only a shot
///    starting >=5s after the last damage event gets the bonus.
///    Assumption (Curse II): the Fire filter uses the donor's
///    GetInputBaseElement check, i.e. natively Fire Skills, not skills
///    converted to Fire by Painter/equipment.
///    Curse II is an inert marker passive; ApplyLateHooks patches
///    BP_SkillState.GetSkillCost so a Skill on a wearer with the marker
///    whose normal cost is >=10 returns a flat 33 AP.
///    Assumption (Curse I): Silence is marked SetPermanent so it lasts the
///    battle without the engine's 500+ turn warning; battle end removes all
///    active buffs (including permanent ones) and deactivates the Silence
///    reference counter.
///  - With Interest: marker passive BP_LU_WithInterest in Apply; the guarded
///    patch of BP_jRPG_Character_Battle_Base.OnSkipTurnChosen is applied only
///    by public ApplyLateHooks (late/compat-safe integration). It checks
///    HasBuffOfClass(BP_LU_WithInterest_C) on the skipping wearer, reads
///    CurrentAP as a double via GetCurrentAP, computes
///    floor(CurrentAP * 2 / 3) with double math + FTrunc, and grants it via
///    the vanilla GainAP path.
///  - Adrenaline I/II: AP+1TurnStart clones with a strict CurrentHP &lt;
///    GetMaxHP() * 2%/5% gate added to the turn-start AP bonus.
///
/// Parked: Magnification, Steady Shot, Mercenary (see Parked).
/// </summary>
public static class Picto15Batch09Kit
{
    public const string BatchName = "Batch 09 — Curse / Aim / AP / Adrenaline";

    private const string StatsPkg = "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats";
    private const string StatsCls = "AC_jRPG_CharacterBattleStats_C";
    private const string BattleBase = "BP_jRPG_Character_Battle_Base";
    private const string PassiveGameDir = Pictos15Support.PassiveGameDir;

    public static readonly Pictos15Support.PictoSpec[] Specs =
    {
        new("AliciasCurse1", "Alicia's Curse I",
            "Permanently Silenced. Base Attacks deal 50% more damage.",
            7, 2, new[] { "BaseAttack", "Damage", "StatusEffects" },
            "BP_LU_AutoCurse"),
        new("AliciasCurse2", "Alicia's Curse II",
            "Fire-element Skills deal 50% more damage. Skills costing 10 or more AP cost 33 AP instead.",
            7, 2, new[] { "Element", "Damage", "StatusEffects" },
            "BP_LU_APDiscount"),
        new("Ricochet1", "Ricochet I",
            "Free Aim hits have a 10% chance to deal 5% as additional damage to another random enemy.",
            5, 1, new[] { "FreeAim", "Damage", "Luck" },
            "BP_LU_FreeAimDoubleShot"),
        new("Ricochet2", "Ricochet II",
            "Free Aim hits have a 10% chance to deal 10% as additional damage to another random enemy. Stacks with other Ricochet tiers.",
            10, 2, new[] { "FreeAim", "Damage", "Luck" },
            "BP_LU_FreeAimDoubleShot"),
        new("Ricochet3", "Ricochet III",
            "Free Aim hits have a 10% chance to deal 15% as additional damage to another random enemy. Stacks with other Ricochet tiers.",
            15, 3, new[] { "FreeAim", "Damage", "Luck" },
            "BP_LU_FreeAimDoubleShot"),
        new("PenetratingShot", "Penetrating Shot",
            "Free Aim damage ignores enemy Defense.",
            20, 4, new[] { "FreeAim", "Damage" },
            "BP_LU_FreeAimDamage+25"),
        new("PenetratingAttack", "Penetrating Attack",
            "Base Attack damage ignores enemy Defense.",
            20, 4, new[] { "BaseAttack", "Damage" },
            "BP_LU_BaseAttack+25"),
        new("FocusedShot", "Focused Shot",
            "Free Aim hits deal 10% more damage if 5 or more seconds have passed since your previous Free Aim hit.",
            10, 2, new[] { "FreeAim", "Damage" },
            "BP_LU_FreeAimDamage+25"),
        new("WithInterest", "With Interest",
            "When you skip a turn, gain two-thirds of your current AP (rounded down).",
            10, 1, new[] { "AP" },
            "BP_LU_PatientFighter"),
        new("Adrenaline1", "Adrenaline I",
            "At turn start, gain 1 AP while below 2% Health.",
            10, 1, new[] { "AP", "Defense" },
            "BP_LU_AP+1TurnStart"),
        new("Adrenaline2", "Adrenaline II",
            "At turn start, gain 1 AP while below 5% Health.",
            20, 2, new[] { "AP", "Defense" },
            "BP_LU_AP+1TurnStart"),
    };

    public static IEnumerable<(string Id, string DisplayName)> CreatedPictos =>
        Specs.Select(s => (s.Id, s.DisplayName));

    public static readonly string[] Parked =
    {
        "Magnification — no per-wearer aiming-camera hook exists; a picto passive cannot drive the aim camera FOV without a global camera hack, which is disallowed.",
        "Steady Shot — no safe per-wearer aiming time-dilation hook exists; global slow-mo affects UI, QTE, input and audio and is too risky.",
        "Mercenary — target legality is enforced across skill DAs, the targeting UI and AI; no clean per-picto target override hook exists (high-risk global prototype only).",
    };

    private const string Curse1AuxBp = "BP_LU_AliciasCurse1_Damage";
    private const string Curse2AuxBp = "BP_LU_AliciasCurse2_FireDamage";
    private const string ExhaustPkg = "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Exhaust";

    // Balancing row names (unique per created family).
    private const string Curse1DurationKey = "AliciasCurse1_SilenceDuration";
    private const string Curse1DamageKey = "AliciasCurse1_BaseAttackDamage";
    private const string Curse2CostKey = "AliciasCurse2_APCostPenalty";
    private const string Curse2FireKey = "AliciasCurse2_FireSkillDamage";
    private const string FocusedKey = "FocusedShot_DamageIncrease";
    private const string Adrenaline1Key = "Adrenaline1_ApBonus";
    private const string Adrenaline2Key = "Adrenaline2_ApBonus";

    // ───────────────────────────── Apply ─────────────────────────────

    public static int Apply(string modDir)
    {
        int n = 0;

        // ── Alicia's Curse I ─────────────────────────────────────────
        // Main BP: AutoCurse clone -> battle-start permanent Silence.
        Pictos15Support.Create(modDir, Spec("AliciasCurse1"),
            replacements: new[]
            {
                ("BP_BattleBuff_Cursed", "BP_BattleBuff_Silence"),
                ("AutoCurse_Duration", Curse1DurationKey),
            },
            patchBp: asset =>
            {
                PatchAliciaCurse1Permanent(asset);
                SetMainText(asset, "AliciasCurse1");
            });
        // Aux BP: BaseAttack+25 clone -> +50% Base Attack damage.
        CloneAuxBp(modDir, "BP_LU_BaseAttack+25", Curse1AuxBp,
            replacements: new[] { ("AugmentedAttack_DamageIncrease", Curse1DamageKey) },
            cdoName: "Alicia's Curse I", cdoDesc: "Base Attacks deal 50% more damage.");
        AddBalancing(modDir, new (string Key, string CloneFrom, float Value)[]
        {
            (Curse1DurationKey, "AutoCurse_Duration", 9999f),
            (Curse1DamageKey, "AugmentedAttack_DamageIncrease", 0.5f),
        });
        AddAuxBattleBuff(modDir, "AliciasCurse1", Curse1AuxBp);
        n++;

        // ── Alicia's Curse II ────────────────────────────────────────
        // Main BP: inert marker passive. The flat 33 AP override is applied
        // centrally in BP_SkillState.GetSkillCost by ApplyLateHooks, keyed on
        // this passive's class being present on the wearer; keeping this BP
        // inert avoids touching skill states during battle-start buff setup.
        Pictos15Support.Create(modDir, Spec("AliciasCurse2"),
            replacements: new[] { ("APDiscount_APReduction", Curse2CostKey) },
            patchBp: asset =>
            {
                MakeAliciasCurse2Marker(asset);
                SetMainText(asset, "AliciasCurse2");
            });
        // Aux BP: ElementalDMG+ clone with the Fire/Skill CDO filter copied from
        // the vanilla SkillsFireDMG+ child -> +50% Fire Skill damage.
        CloneFireDamageAux(modDir, Curse2AuxBp,
            replacements: new[] { ("SkillsFireDMG+_DamageIncrease", Curse2FireKey) },
            cdoName: "Alicia's Curse II",
            cdoDesc: "Fire-element Skills deal 50% more damage.");
        AddBalancing(modDir, new (string Key, string CloneFrom, float Value)[]
        {
            (Curse2CostKey, "APDiscount_APReduction", 33f),
            (Curse2FireKey, "SkillsFireDMG+_DamageIncrease", 0.5f),
        });
        AddAuxBattleBuff(modDir, "AliciasCurse2", Curse2AuxBp);
        n++;

        // ── Ricochet I / II / III ────────────────────────────────────
        foreach (var (id, multiplier) in new[]
                 {
                     ("Ricochet1", 0.05), ("Ricochet2", 0.10), ("Ricochet3", 0.15),
                 })
        {
            Pictos15Support.Create(modDir, Spec(id),
                replacements: new[] { ("FreeAimDoubleShot", id) },
                patchBp: asset =>
                {
                    PatchRicochet(asset, multiplier);
                    SetMainText(asset, id);
                });
            n++;
        }

        // ── Penetrating Shot / Attack ────────────────────────────────
        Pictos15Support.Create(modDir, Spec("PenetratingShot"),
            patchBp: asset =>
            {
                PatchIgnoreDefense(asset, expectedReason: 3);
                SetMainText(asset, "PenetratingShot");
            });
        n++;
        Pictos15Support.Create(modDir, Spec("PenetratingAttack"),
            patchBp: asset =>
            {
                PatchIgnoreDefense(asset, expectedReason: 4);
                SetMainText(asset, "PenetratingAttack");
            });
        n++;

        // ── Focused Shot ─────────────────────────────────────────────
        Pictos15Support.Create(modDir, Spec("FocusedShot"),
            replacements: new[] { ("AugmentedAim_DamageIncrease", FocusedKey) },
            patchBp: asset =>
            {
                PatchFocusedShot(asset);
                SetMainText(asset, "FocusedShot");
            });
        AddBalancing(modDir, new (string Key, string CloneFrom, float Value)[]
        {
            (FocusedKey, "AugmentedAim_DamageIncrease", 0.10f),
        });
        n++;

        // ── With Interest ────────────────────────────────────────────
        // Marker passive only; ApplyLateHooks installs the OnSkipTurnChosen hook
        // so Apply never stages the shared Battle_Base asset.
        Pictos15Support.Create(modDir, Spec("WithInterest"),
            patchBp: asset => SetMainText(asset, "WithInterest"));
        n++;

        // ── Adrenaline I / II ────────────────────────────────────────
        Pictos15Support.Create(modDir, Spec("Adrenaline1"),
            replacements: new[] { ("AP+1TurnStart_ApBonus", Adrenaline1Key) },
            patchBp: asset =>
            {
                PatchAdrenaline(asset, 0.02);
                SetMainText(asset, "Adrenaline1");
            });
        Pictos15Support.Create(modDir, Spec("Adrenaline2"),
            replacements: new[] { ("AP+1TurnStart_ApBonus", Adrenaline2Key) },
            patchBp: asset =>
            {
                PatchAdrenaline(asset, 0.05);
                SetMainText(asset, "Adrenaline2");
            });
        AddBalancing(modDir, new (string Key, string CloneFrom, float Value)[]
        {
            (Adrenaline1Key, "AP+1TurnStart_ApBonus", 1f),
            (Adrenaline2Key, "AP+1TurnStart_ApBonus", 1f),
        });
        n += 2;

        Console.WriteLine($"[batch09] {n} pictos applied ({Specs.Length} specs), {Parked.Length} parked");
        return n;
    }

    /// <summary>
    /// Late shared-asset hooks, intentionally separated from Apply so the core
    /// pictos pass never stages Battle_Base/BP_BattleDamages. Main calls this
    /// late (after the other QoL/Battle_Base/BP_BattleDamages kits) and may
    /// skip it in Bigger Party Mod compatibility mode.
    /// </summary>
    public static void ApplyLateHooks(string modDir, bool patchBattleBase = true)
    {
        PatchPenetratingDefenseHook(modDir);
        PatchCurse2FlatCost(modDir);
        PatchRunningOnFumesCost(modDir);
        if (patchBattleBase) PatchWithInterestSkip(modDir);
    }

    private static Pictos15Support.PictoSpec Spec(string id) =>
        Specs.First(s => s.Id == id);

    private static void SetMainText(UAsset asset, string id)
    {
        var spec = Spec(id);
        Pictos15Support.SetCdoText(asset, spec.DisplayName, spec.Description);
    }

    // ─────────────────────────── balancing rows ───────────────────────────

    private static void AddBalancing(string modDir,
        IEnumerable<(string Key, string CloneFrom, float Value)> rows)
    {
        var path = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset")
            ?? throw new FileNotFoundException("DT_Balancing_Luminas");
        var ed = new DataTableEditor(path);
        var edits = new JObject();
        foreach (var (key, cloneFrom, value) in rows)
        {
            if (!ed.HasRow(key)) ed.CloneRow(cloneFrom, key);
            edits[key] = new JObject { ["FloatValue"] = value };
        }
        ed.Apply(edits.ToString());
        ed.Save(path);
    }

    // ─────────────────────────── row helpers ───────────────────────────

    private static void AddAuxBattleBuff(string modDir, string id, string auxStem)
    {
        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset")
            ?? throw new FileNotFoundException("DT_PassiveEffects");
        var pe = new DataTableEditor(pePath);
        if (pe.TryGetRow(id, out var row))
        {
            Pictos15Support.SetBattleBuffs(pe, row, new[]
            {
                ($"{PassiveGameDir}/BP_LU_{id}", $"BP_LU_{id}_C"),
                ($"{PassiveGameDir}/{auxStem}", $"{auxStem}_C"),
            });
        }
        pe.Save(pePath);
    }

    // ─────────────────────── Blueprint clone helpers ───────────────────────

    private static void CloneAuxBp(string modDir, string sourceStem, string destStem,
        IEnumerable<(string From, string To)>? replacements = null,
        Action<UAsset>? patch = null,
        string? cdoName = null, string? cdoDesc = null)
    {
        var srcPath = FileCopy.FindTablesAsset(sourceStem + ".uasset");
        if (srcPath is null)
        {
            PictosCreateKit.EnsureExtracted(sourceStem);
            srcPath = FileCopy.FindTablesAsset(sourceStem + ".uasset");
        }
        if (srcPath is null) throw new FileNotFoundException("aux donor BP not found: " + sourceStem);
        var dest = Path.Combine(modDir, Pictos15Support.PassiveDir, destStem + ".uasset");
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        var asset = PictosCreateKit.OpenAsset(srcPath);
        PictosCreateKit.RetargetPackage(asset, dest, Path.GetFileNameWithoutExtension(srcPath), destStem);
        if (replacements is not null)
        {
            var reps = replacements.Where(r => !string.IsNullOrEmpty(r.From) && r.From != r.To)
                .OrderByDescending(r => r.From.Length).ToList();
            var names = asset.GetNameMapIndexList();
            for (int i = 0; i < names.Count; i++)
            {
                var s = names[i]?.Value;
                if (string.IsNullOrEmpty(s)) continue;
                var next = s;
                foreach (var (from, to) in reps)
                    if (next.Contains(from, StringComparison.Ordinal))
                        next = next.Replace(from, to, StringComparison.Ordinal);
                if (next != s) asset.SetNameReference(i, FString.FromString(next));
            }
        }
        patch?.Invoke(asset);
        if (cdoName is not null) Pictos15Support.SetCdoText(asset, cdoName, cdoDesc ?? "");
        asset.Write(dest);
    }

    private static void CloneFireDamageAux(string modDir, string destStem,
        IEnumerable<(string From, string To)>? replacements = null,
        string? cdoName = null, string? cdoDesc = null)
    {
        var srcParent = FileCopy.FindTablesAsset("BP_LU_ElementalDMG+.uasset")
            ?? throw new FileNotFoundException("BP_LU_ElementalDMG+.uasset missing");
        var srcChild = FileCopy.FindTablesAsset("BP_LU_SkillsFireDMG+.uasset")
            ?? throw new FileNotFoundException("BP_LU_SkillsFireDMG+.uasset missing");
        var child = PictosCreateKit.OpenAsset(srcChild);
        var childCdo = child.Exports.OfType<NormalExport>()
            .FirstOrDefault(e => e.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal))
            ?? throw new InvalidDataException("SkillsFireDMG+: CDO missing");

        var dest = Path.Combine(modDir, Pictos15Support.PassiveDir, destStem + ".uasset");
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        var asset = PictosCreateKit.OpenAsset(srcParent);
        PictosCreateKit.RetargetPackage(asset, dest,
            Path.GetFileNameWithoutExtension(srcParent), destStem);
        if (replacements is not null)
        {
            var reps = replacements.Where(r => !string.IsNullOrEmpty(r.From) && r.From != r.To)
                .OrderByDescending(r => r.From.Length).ToList();
            var names = asset.GetNameMapIndexList();
            for (int i = 0; i < names.Count; i++)
            {
                var s = names[i]?.Value;
                if (string.IsNullOrEmpty(s)) continue;
                var next = s;
                foreach (var (from, to) in reps)
                    if (next.Contains(from, StringComparison.Ordinal))
                        next = next.Replace(from, to, StringComparison.Ordinal);
                if (next != s) asset.SetNameReference(i, FString.FromString(next));
            }
        }
        var cdo = asset.Exports.OfType<NormalExport>()
            .FirstOrDefault(e => e.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal))
            ?? throw new InvalidDataException("ElementalDMG+: CDO missing");
        foreach (var fieldName in new[] { "CheckDamageReason", "DamageType" })
        {
            if (cdo.Data.Any(p => DataTableEditor.CleanName(p.Name) == fieldName)) continue;
            var src = childCdo.Data.FirstOrDefault(p => DataTableEditor.CleanName(p.Name) == fieldName)
                ?? throw new InvalidDataException("SkillsFireDMG+: CDO field missing: " + fieldName);
            cdo.Data.Add(ClonePropertyToAsset(asset, src));
        }
        if (cdoName is not null) Pictos15Support.SetCdoText(asset, cdoName, cdoDesc ?? "");
        asset.Write(dest);
    }

    private static string RawName(FName? f) => f?.Value?.Value ?? "";

    private static PropertyData ClonePropertyToAsset(UAsset asset, PropertyData src)
    {
        switch (src)
        {
            case ArrayPropertyData arr:
                var na = new ArrayPropertyData(FName.FromString(asset, RawName(arr.Name)));
                if (arr.ArrayType is not null && !string.IsNullOrEmpty(RawName(arr.ArrayType)))
                    na.ArrayType = FName.FromString(asset, RawName(arr.ArrayType));
                na.Value = arr.Value?.Select(v => ClonePropertyToAsset(asset, v)).ToArray()
                    ?? Array.Empty<PropertyData>();
                return na;
            case EnumPropertyData en:
                return new EnumPropertyData(FName.FromString(asset, RawName(en.Name)))
                {
                    Value = FName.FromString(asset, RawName(en.Value)),
                    EnumType = FName.FromString(asset, RawName(en.EnumType)),
                    InnerType = FName.FromString(asset, RawName(en.InnerType)),
                };
            default:
                throw new InvalidDataException("unsupported CDO property clone type " + src.GetType().Name);
        }
    }

    // ─────────────────── Alicia's Curse I permanent flag ───────────────────
    //
    // The AutoCurse clone spawns vanilla BP_BattleBuff_Silence and sets its
    // TurnDuration to 9999 before TargetCharacterStats.ActivateBuff. The
    // engine's BattleBuffComponent.AddBuff treats any non-permanent buff with
    // 500+ turns as a mistake and asserts/warns. Mark the spawned buff with
    // SetPermanent as vanilla permanent passives do; OnBattleEnded still
    // removes every active buff wrapper (and calls DeactivateBuff, which
    // releases the Silence reference counter) and the buff never ticks down
    // or leaks a permanent Silence into later battles.
    private static void PatchAliciaCurse1Permanent(UAsset asset)
    {
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal))
            ?? throw new InvalidDataException("AliciasCurse1: ExecuteUbergraph missing");
        var stmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("AliciasCurse1: no bytecode");
        int activateIdx = FindStmtIndexWithCall(asset, stmts, "ActivateBuff");
        if (activateIdx < 0)
            throw new InvalidDataException("AliciasCurse1: ActivateBuff call not found");
        bool alreadyPermanent = false;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == "SetPermanent")
                    alreadyPermanent = true;
            });
        if (alreadyPermanent) return;

        var spawnPtr = GetLocalPtr(asset, fn, "CallFunc_SpawnObject_ReturnValue");
        var setPermanent = new EX_Context
        {
            ObjectExpression = new EX_LocalVariable { Variable = ClonePtr(spawnPtr) },
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "SetPermanent"),
                Parameters = Array.Empty<KismetExpression>(),
            },
        };
        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);
        uint insertOff = oldStarts[activateIdx];
        uint delta = (uint)setPermanent.GetSize(asset);
        MayhemFixKit.ShiftAbsolute(asset, fn, insertOff, delta, null);
        PartyFiveKit.ShiftUbergraphEntryOffsets(asset, fn, insertOff, delta);
        stmts.Insert(activateIdx, setPermanent);
        fn.ScriptBytecode = stmts.ToArray();
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    // ─────────────────── Alicia's Curse II flat 33 AP ───────────────────

    private static void MakeAliciasCurse2Marker(UAsset asset)
    {
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "ModifyOwnerSkillStates")
            ?? throw new InvalidDataException("AliciasCurse2: ModifyOwnerSkillStates missing");
        fn.ScriptBytecode = new KismetExpression[]
        {
            new EX_Return { ReturnExpression = new EX_Nothing() },
        };
    }

    private static string StageSkillState(string modDir)
    {
        var existing = FileCopy.FindUnder(modDir, "BP_SkillState.uasset");
        if (existing is not null) return existing;
        var tables = Path.Combine(EditorPaths.RepoRoot, "work", "tables");
        var src = FileCopy.FindTablesAsset("BP_SkillState.uasset");
        if (src is null)
        {
            var dir = Path.Combine(tables, "BP_SkillState");
            Directory.CreateDirectory(dir);
            using (Packer.DonorExtract.SuspendMods())
                new Retoc().ToLegacy(dir, "BP_SkillState");
            src = FileCopy.FindTablesAsset("BP_SkillState.uasset")
                ?? throw new FileNotFoundException("BP_SkillState.uasset not found after extraction");
        }
        var idx = src.IndexOf("Sandfall", StringComparison.Ordinal);
        if (idx < 0) throw new InvalidDataException("BP_SkillState is not under Sandfall/");
        var dest = Path.Combine(modDir, src[idx..]);
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        FileCopy.AssetPair(src, dest);
        return dest;
    }

    /// <summary>
    /// Curse II is an inert marker buff; this shared late hook makes
    /// BP_SkillState.GetSkillCost return exactly 33 for any Skill whose normal
    /// computed cost is at least 10 while the wearer has the marker buff.
    /// Patching GetSkillCost centrally avoids touching SkillStates while the
    /// passive is added at battle start, and makes both UI display and actual
    /// AP spending read the same flat 33 value.
    /// </summary>
    private static void PatchCurse2FlatCost(string modDir)
    {
        var path = StageSkillState(modDir);
        var asset = PictosCreateKit.OpenAsset(path);
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "GetSkillCost")
            ?? throw new InvalidDataException("Curse2FlatCost: BP_SkillState.GetSkillCost missing");
        var stmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("Curse2FlatCost: GetSkillCost has no bytecode");

        bool already = false;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_ObjectConst oc && oc.Value.IsImport()
                    && ImportObjectName(asset, oc.Value) == "BP_LU_AliciasCurse2_C")
                    already = true;
            });
        if (already) return;

        int setRetIdx = -1;
        for (int i = 0; i < stmts.Count; i++)
            if (stmts[i] is EX_Let let && let.Variable is EX_LocalOutVariable ov
                && PtrName(ov.Variable) == "ReturnValue")
            { setRetIdx = i; break; }
        if (setRetIdx <= 0)
            throw new InvalidDataException("Curse2FlatCost: GetSkillCost return assignment missing");

        EX_InstanceVariable? charStatsTpl = null, skillDefTpl = null;
        foreach (var export in asset.Exports.OfType<FunctionExport>())
        {
            if (export.ScriptBytecode is null) continue;
            MayhemFixKit.Walk(export.ScriptBytecode, e =>
            {
                if (charStatsTpl is null && e is EX_InstanceVariable iv &&
                    PtrName(iv.Variable) == "CharacterStats")
                    charStatsTpl = (EX_InstanceVariable)MayhemFixKit.CloneKismet(iv);
                if (skillDefTpl is null && e is EX_InstanceVariable iv2 &&
                    PtrName(iv2.Variable) == "SkillDefinition")
                    skillDefTpl = (EX_InstanceVariable)MayhemFixKit.CloneKismet(iv2);
            });
            if (charStatsTpl is not null && skillDefTpl is not null) break;
        }
        if (charStatsTpl is null || skillDefTpl is null)
            throw new InvalidDataException("Curse2FlatCost: CharacterStats/SkillDefinition templates missing");

        var hasLocal = EnsureLocalKind(asset, fn, "B09_HasAliciasCurse2", LocalKind.Bool);
        var overLocal = EnsureLocalKind(asset, fn, "B09_Curse2OverLimit", LocalKind.Bool);
        var maxCostPtr = GetLocalPtr(asset, fn, "CallFunc_Max_ReturnValue");
        KismetExpression L(KismetPropertyPointer p) => new EX_LocalVariable { Variable = ClonePtr(p) };

        var statsClass = LuneSkillsKit.EnsureObjectImport(asset, StatsPkg, StatsCls,
            "BlueprintGeneratedClass", "/Script/Engine");
        var bcPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "BattleBuffComponent") }, statsClass));
        var markerClass = LuneSkillsKit.EnsureObjectImport(asset,
            $"{PassiveGameDir}/BP_LU_AliciasCurse2", "BP_LU_AliciasCurse2_C",
            "BlueprintGeneratedClass", "/Script/Engine");
        var skillDefClass = LuneSkillsKit.EnsureObjectImport(asset,
            "/Game/Gameplay/SkillTree/BP_DataAsset_Skill", "BP_DataAsset_Skill_C",
            "BlueprintGeneratedClass", "/Script/Engine");
        var skillTypePtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "SkillType") }, skillDefClass));

        var bcRead = new EX_Context
        {
            ObjectExpression = new EX_InstanceVariable { Variable = ClonePtr(charStatsTpl.Variable) },
            RValuePointer = ClonePtr(bcPtr),
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(bcPtr) },
        };
        var hasCall = new EX_Context
        {
            ObjectExpression = bcRead,
            RValuePointer = ClonePtr(hasLocal),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = markerClass } },
            },
        };
        var hasLet = new EX_LetBool
        {
            VariableExpression = L(hasLocal),
            AssignmentExpression = hasCall,
        };
        var hasSkip = new EX_JumpIfNot { BooleanExpression = L(hasLocal), CodeOffset = 0 };

        var skillTypeRead = new EX_Context
        {
            ObjectExpression = new EX_InstanceVariable { Variable = ClonePtr(skillDefTpl.Variable) },
            RValuePointer = ClonePtr(skillTypePtr),
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(skillTypePtr) },
        };
        var eqByte = EnsureMathFn(asset, "EqualEqual_ByteByte");
        var gtInt = EnsureMathFn(asset, "Greater_IntInt");
        var andFn = EnsureMathFn(asset, "BooleanAND");
        var overLet = new EX_LetBool
        {
            VariableExpression = L(overLocal),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = andFn,
                Parameters = new KismetExpression[]
                {
                    new EX_CallMath
                    {
                        StackNode = eqByte,
                        Parameters = new KismetExpression[]
                        {
                            skillTypeRead,
                            new EX_ByteConst { Value = 1 },
                        },
                    },
                    new EX_CallMath
                    {
                        StackNode = gtInt,
                        Parameters = new KismetExpression[]
                        {
                            L(maxCostPtr),
                            new EX_IntConst { Value = 9 },
                        },
                    },
                },
            },
        };
        var overSkip = new EX_JumpIfNot { BooleanExpression = L(overLocal), CodeOffset = 0 };
        var force33 = new EX_Let
        {
            Value = ClonePtr(maxCostPtr),
            Variable = L(maxCostPtr),
            Expression = new EX_IntConst { Value = 33 },
        };

        var block = new List<KismetExpression> { hasLet, hasSkip, overLet, overSkip, force33 };
        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);
        uint insertOff = oldStarts[setRetIdx];
        uint added = (uint)block.Sum(s => (long)s.GetSize(asset));
        MayhemFixKit.ShiftAbsolute(asset, fn, insertOff, added, null);
        stmts.InsertRange(setRetIdx, block);
        fn.ScriptBytecode = stmts.ToArray();
        var newStarts = PartyFiveKit.StatementStarts(asset, fn.ScriptBytecode);
        uint skip = newStarts[setRetIdx + block.Count];
        hasSkip.CodeOffset = skip;
        overSkip.CodeOffset = skip;
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
        asset.Write(path);
    }

    /// <summary>
    /// Running On Fumes (batch08) is evaluated live in BP_SkillState.GetSkillCost
    /// instead of through a battle-start per-SkillState modifier: vanilla only
    /// calls NotifySkillStatesAvailable (and therefore ModifyOwnerSkillStates)
    /// at battle start and resurrection, so a modifier added there goes stale
    /// when Exhaust is applied or expires mid-battle. Querying both wearer
    /// buffs here keeps the skill wheel's displayed cost and actual AP spending
    /// in sync at all times.
    ///
    /// Effective cost is round(2*cost/3), computed in integer math as
    /// (cost + cost + 1) / 3 (nearest integer, positive costs stay >= 1). The
    /// block is inserted before the Curse II block so Curse II's ">= 10 AP"
    /// test sees the same discounted current cost as it does for AP Discount.
    /// </summary>
    private static void PatchRunningOnFumesCost(string modDir)
    {
        var path = StageSkillState(modDir);
        var asset = PictosCreateKit.OpenAsset(path);
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "GetSkillCost")
            ?? throw new InvalidDataException("RunningOnFumesCost: BP_SkillState.GetSkillCost missing");
        var stmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("RunningOnFumesCost: GetSkillCost has no bytecode");

        bool already = false;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_ObjectConst oc && oc.Value.IsImport()
                    && ImportObjectName(asset, oc.Value) == "BP_LU_RunningOnFumes_C")
                    already = true;
            });
        if (already) return;

        int setRetIdx = -1;
        for (int i = 0; i < stmts.Count; i++)
            if (stmts[i] is EX_Let let && let.Variable is EX_LocalOutVariable ov
                && PtrName(ov.Variable) == "ReturnValue")
            { setRetIdx = i; break; }
        if (setRetIdx <= 0)
            throw new InvalidDataException("RunningOnFumesCost: GetSkillCost return assignment missing");

        // Insert ahead of the Curse II block if ApplyLateHooks already added it,
        // otherwise just before the ReturnValue assignment.
        int insertIdx = stmts.FindIndex(st => st is EX_LetBool lb
            && lb.VariableExpression is EX_LocalVariable lv
            && PtrName(lv.Variable) == "B09_HasAliciasCurse2");
        if (insertIdx < 0) insertIdx = setRetIdx;

        var charStatsTpl = FindInstanceTemplate(asset, "CharacterStats", fn);
        var skillDefTpl = FindInstanceTemplate(asset, "SkillDefinition", fn);

        var hasRofLocal = EnsureLocalKind(asset, fn, "B08_HasRunningOnFumes", LocalKind.Bool);
        var hasExhaustLocal = EnsureLocalKind(asset, fn, "B08_HasExhaustForRof", LocalKind.Bool);
        var appliesLocal = EnsureLocalKind(asset, fn, "B08_RofApplies", LocalKind.Bool);
        var maxCostPtr = GetLocalPtr(asset, fn, "CallFunc_Max_ReturnValue");
        KismetExpression L(KismetPropertyPointer p) => new EX_LocalVariable { Variable = ClonePtr(p) };

        var statsClass = LuneSkillsKit.EnsureObjectImport(asset, StatsPkg, StatsCls,
            "BlueprintGeneratedClass", "/Script/Engine");
        var bcPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "BattleBuffComponent") }, statsClass));
        var rofClass = LuneSkillsKit.EnsureObjectImport(asset,
            $"{PassiveGameDir}/BP_LU_RunningOnFumes", "BP_LU_RunningOnFumes_C",
            "BlueprintGeneratedClass", "/Script/Engine");
        var exhaustClass = LuneSkillsKit.EnsureObjectImport(asset,
            ExhaustPkg, "BP_BattleBuff_Exhaust_C",
            "BlueprintGeneratedClass", "/Script/Engine");
        var skillDefClass = LuneSkillsKit.EnsureObjectImport(asset,
            "/Game/Gameplay/SkillTree/BP_DataAsset_Skill", "BP_DataAsset_Skill_C",
            "BlueprintGeneratedClass", "/Script/Engine");
        var skillTypePtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "SkillType") }, skillDefClass));

        EX_Context MakeBcRead() => new()
        {
            ObjectExpression = new EX_InstanceVariable { Variable = ClonePtr(charStatsTpl.Variable) },
            RValuePointer = ClonePtr(bcPtr),
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(bcPtr) },
        };
        EX_Context MakeHasCall(KismetPropertyPointer dest, FPackageIndex cls) => new()
        {
            ObjectExpression = MakeBcRead(),
            RValuePointer = ClonePtr(dest),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = cls } },
            },
        };

        var hasRofLet = new EX_LetBool
        {
            VariableExpression = L(hasRofLocal),
            AssignmentExpression = MakeHasCall(hasRofLocal, rofClass),
        };
        var hasExhaustLet = new EX_LetBool
        {
            VariableExpression = L(hasExhaustLocal),
            AssignmentExpression = MakeHasCall(hasExhaustLocal, exhaustClass),
        };

        var skillTypeRead = new EX_Context
        {
            ObjectExpression = new EX_InstanceVariable { Variable = ClonePtr(skillDefTpl.Variable) },
            RValuePointer = ClonePtr(skillTypePtr),
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(skillTypePtr) },
        };
        var eqByte = EnsureMathFn(asset, "EqualEqual_ByteByte");
        var andFn = EnsureMathFn(asset, "BooleanAND");
        var addInt = EnsureMathFn(asset, "Add_IntInt");
        var divInt = EnsureMathFn(asset, "Divide_IntInt");
        var appliesLet = new EX_LetBool
        {
            VariableExpression = L(appliesLocal),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = andFn,
                Parameters = new KismetExpression[]
                {
                    new EX_CallMath
                    {
                        StackNode = andFn,
                        Parameters = new KismetExpression[]
                        {
                            L(hasRofLocal),
                            L(hasExhaustLocal),
                        },
                    },
                    new EX_CallMath
                    {
                        StackNode = eqByte,
                        Parameters = new KismetExpression[]
                        {
                            skillTypeRead,
                            new EX_ByteConst { Value = 1 },
                        },
                    },
                },
            },
        };
        var rofSkip = new EX_JumpIfNot { BooleanExpression = L(appliesLocal), CodeOffset = 0 };
        KismetExpression AddInt(KismetExpression a, KismetExpression b) => new EX_CallMath
        {
            StackNode = addInt,
            Parameters = new KismetExpression[] { a, b },
        };
        var discount = new EX_Let
        {
            Value = ClonePtr(maxCostPtr),
            Variable = L(maxCostPtr),
            Expression = new EX_CallMath
            {
                StackNode = divInt,
                Parameters = new KismetExpression[]
                {
                    AddInt(AddInt(L(maxCostPtr), L(maxCostPtr)), new EX_IntConst { Value = 1 }),
                    new EX_IntConst { Value = 3 },
                },
            },
        };

        var block = new List<KismetExpression> { hasRofLet, hasExhaustLet, appliesLet, rofSkip, discount };
        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);
        uint insertOff = oldStarts[insertIdx];
        uint added = (uint)block.Sum(s => (long)s.GetSize(asset));
        MayhemFixKit.ShiftAbsolute(asset, fn, insertOff, added, null);
        stmts.InsertRange(insertIdx, block);
        fn.ScriptBytecode = stmts.ToArray();
        var newStarts = PartyFiveKit.StatementStarts(asset, fn.ScriptBytecode);
        rofSkip.CodeOffset = newStarts[insertIdx + block.Count];
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
        asset.Write(path);
    }

    // ─────────────────────────── Ricochet ───────────────────────────

    private static void PatchRicochet(UAsset asset, double multiplier)
    {
        var fn = Pictos15Support.FindFunction(asset, "ProcessDealtRawDamages")
            ?? throw new InvalidDataException("Ricochet: ProcessDealtRawDamages missing");
        var stmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("Ricochet: no bytecode");
        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);

        int returnIdx = stmts.FindLastIndex(s => s is EX_Return);
        int removeIdx = FindStmtIndexWithCall(asset, stmts, "Array_RemoveItem");
        int randIdx = FindStmtIndexWithCall(asset, stmts, "Array_Random");
        if (returnIdx < 0 || removeIdx < 0 || randIdx < 0 || removeIdx >= randIdx)
            throw new InvalidDataException("Ricochet: unexpected donor target/random flow");

        // Donor's MakeDamageBuilder additional-hit multiplier 0.15 -> tier value.
        int mult = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_DoubleConst dc && Math.Abs(dc.Value - 0.15) < 1e-9)
                {
                    dc.Value = multiplier;
                    mult++;
                }
            });
        if (mult != 1)
            throw new InvalidDataException($"Ricochet: expected 1 damage-multiplier constant, patched {mult}");

        // After the donor removes the original target from GetAllAliveEnemies,
        // guard Array_Random with Length > 0 (single enemy => array empty) and
        // only then roll the independent 10% chance. Keeping the roll after the
        // guard avoids eager RNG when there is no other valid enemy.
        var countLocal = EnsureLocalKind(asset, fn, "B09_RicochetTargetCount", LocalKind.Int);
        var hasTargetLocal = EnsureLocalKind(asset, fn, "B09_RicochetHasOtherTarget", LocalKind.Bool);
        var rollLocal = EnsureLocalKind(asset, fn, "B09_RicochetRoll", LocalKind.Bool);
        var tempArrayPtr = GetLocalPtr(asset, fn, "Temp_wildcard_Variable");
        KismetExpression L(KismetPropertyPointer p) => new EX_LocalVariable { Variable = ClonePtr(p) };

        var arrayLengthFn = EnsureEngineFunction(asset, "KismetArrayLibrary", "Array_Length");
        var arrayLibObj = FindExpr<EX_ObjectConst>(new[] { stmts[removeIdx] }, _ => true)
            ?? throw new InvalidDataException("Ricochet: KismetArrayLibrary CDO template missing");
        var lengthCall = new EX_Let
        {
            Value = ClonePtr(countLocal),
            Variable = L(countLocal),
            Expression = new EX_Context
            {
                ObjectExpression = (EX_ObjectConst)MayhemFixKit.CloneKismet(arrayLibObj),
                RValuePointer = ClonePtr(countLocal),
                ContextExpression = new EX_FinalFunction
                {
                    StackNode = arrayLengthFn,
                    Parameters = new KismetExpression[] { L(tempArrayPtr) },
                },
            },
        };
        var greaterInt = EnsureMathFn(asset, "Greater_IntInt");
        var hasTargetLet = new EX_LetBool
        {
            VariableExpression = L(hasTargetLocal),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = greaterInt,
                Parameters = new KismetExpression[]
                {
                    L(countLocal),
                    new EX_IntConst { Value = 0 },
                },
            },
        };
        var skipNoTarget = new EX_JumpIfNot { BooleanExpression = L(hasTargetLocal) };

        var rand = EnsureMathFn(asset, "RandomBoolWithWeight");
        var rollLet = new EX_LetBool
        {
            VariableExpression = L(rollLocal),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = rand,
                Parameters = new KismetExpression[] { new EX_FloatConst { Value = 0.1f } },
            },
        };
        var skipNoRoll = new EX_JumpIfNot { BooleanExpression = L(rollLocal) };

        var block = new List<KismetExpression> { lengthCall, hasTargetLet, skipNoTarget, rollLet, skipNoRoll };
        int insertIdx = removeIdx + 1;
        stmts.InsertRange(insertIdx, block);
        fn.ScriptBytecode = stmts.ToArray();
        RemapJumpTargetsByMap(asset, fn, oldStarts,
            oldIdx => oldIdx < insertIdx ? oldIdx : oldIdx + block.Count);
        var newStarts = PartyFiveKit.StatementStarts(asset, fn.ScriptBytecode!);
        int newReturnIdx = returnIdx + block.Count;
        skipNoTarget.CodeOffset = newStarts[newReturnIdx];
        skipNoRoll.CodeOffset = newStarts[newReturnIdx];
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    // ─────────────────── Penetrating Shot / Attack ───────────────────

    private static void PatchIgnoreDefense(UAsset asset, byte expectedReason)
    {
        var fn = Pictos15Support.FindFunction(asset, "ProcessDealtRawDamages")
            ?? throw new InvalidDataException("Penetrating: ProcessDealtRawDamages missing");
        var stmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("Penetrating: no bytecode");
        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);

        // Confirm the clone still has its FreeAim (3) / BaseAttack (4) gate.
        int reasonGate = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_ByteConst bc && bc.Value == expectedReason) reasonGate++;
            });
        if (reasonGate == 0)
            throw new InvalidDataException($"Penetrating: DamageReason {expectedReason} gate missing");

        // Make the cloned passive inert: the donor's AddDamageModifier call is
        // replaced by SetIgnoreTargetDefense(false) (a no-op after ApplyDefense).
        // The real per-hit bypass lives in BP_BattleDamages.ApplyDefense, installed
        // by ApplyLateHooks and keyed on this passive class + DamageReason.
        var setter = FName.FromString(asset, "Set Ignore Target Defense");
        int patched = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is not EX_Context ctx) return;
                if (ctx.ContextExpression is not EX_LocalVirtualFunction lvf) return;
                if (lvf.VirtualFunctionName.ToString() != "AddDamageModifier") return;
                lvf.VirtualFunctionName = setter;
                lvf.Parameters = new KismetExpression[] { new EX_False() };
                patched++;
            });
        if (patched != 1)
            throw new InvalidDataException($"Penetrating: expected 1 AddDamageModifier call, patched {patched}");

        fn.ScriptBytecode = stmts.ToArray();
        RemapJumpTargetsSameLayout(asset, fn, oldStarts);
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    // ─────────────────────────── Focused Shot ───────────────────────────

    private static void PatchFocusedShot(UAsset asset)
    {
        var fn = Pictos15Support.FindFunction(asset, "ProcessDealtRawDamages")
            ?? throw new InvalidDataException("FocusedShot: ProcessDealtRawDamages missing");
        var stmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("FocusedShot: no bytecode");

        var classExport = asset.Exports.OfType<ClassExport>().FirstOrDefault()
            ?? throw new InvalidDataException("FocusedShot: ClassExport missing");
        int classIdx = asset.Exports.IndexOf(classExport);
        var lastTimePtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "AbsoluteDamageModifier") },
            FPackageIndex.FromExport(classIdx)));
        KismetExpression LastTimeRead() => new EX_InstanceVariable { Variable = ClonePtr(lastTimePtr) };

        var getTimeFn = EnsureEngineFunction(asset, "GameplayStatics", "GetTimeSeconds");
        KismetExpression NowExpr() => new EX_CallMath
        {
            StackNode = getTimeFn,
            Parameters = new KismetExpression[] { new EX_Self() },
        };
        var subtract = EnsureMathFn(asset, "Subtract_DoubleDouble");
        var greaterEqual = EnsureMathFn(asset, "GreaterEqual_DoubleDouble");
        var greater = EnsureMathFn(asset, "Greater_DoubleDouble");
        var andFn = EnsureMathFn(asset, "BooleanAND");

        var ready = new EX_CallMath
        {
            StackNode = andFn,
            Parameters = new[]
            {
                new EX_CallMath
                {
                    StackNode = greater,
                    Parameters = new KismetExpression[]
                    {
                        LastTimeRead(),
                        new EX_DoubleConst { Value = 0.0 },
                    },
                },
                new EX_CallMath
                {
                    StackNode = greaterEqual,
                    Parameters = new KismetExpression[]
                    {
                        new EX_CallMath
                        {
                            StackNode = subtract,
                            Parameters = new KismetExpression[]
                            {
                                NowExpr(),
                                LastTimeRead(),
                            },
                        },
                        new EX_DoubleConst { Value = 5.0 },
                    },
                },
            },
        };
        var skipBonus = new EX_JumpIfNot { BooleanExpression = ready };

        var setDouble = EnsureEngineFunction(asset, "KismetSystemLibrary", "SetDoublePropertyByName");
        var stamp = new EX_CallMath
        {
            StackNode = setDouble,
            Parameters = new KismetExpression[]
            {
                new EX_Self(),
                new EX_NameConst { Value = FName.FromString(asset, "AbsoluteDamageModifier") },
                NowExpr(),
            },
        };

        int returnIdx = stmts.FindLastIndex(s => s is EX_Return);
        int outFalseIdx = stmts.FindIndex(s =>
            s is EX_LetBool lb && lb.VariableExpression is EX_LocalOutVariable lov &&
            PtrName(lov.Variable) == "Out");
        if (returnIdx < 0 || outFalseIdx < 0 || outFalseIdx >= returnIdx)
            throw new InvalidDataException("FocusedShot: unexpected donor body shape");

        int jumpCount = 0;
        foreach (var s in stmts)
            MayhemFixKit.Walk(new[] { s }, e => { if (e is EX_Jump or EX_JumpIfNot or EX_PushExecutionFlow or EX_SwitchValue) jumpCount++; });
        if (jumpCount != 1)
            throw new InvalidDataException($"FocusedShot: unexpected donor jump count {jumpCount}");

        var bonusBlock = stmts.Skip(2).Take(outFalseIdx - 2).ToList();
        var tail = stmts.Skip(outFalseIdx).ToList();
        if (stmts[1] is not EX_JumpIfNot outerGate)
            throw new InvalidDataException("FocusedShot: outer DamageReason gate missing");

        var rebuilt = new List<KismetExpression>
        {
            stmts[0],
            outerGate,
            skipBonus,
        };
        rebuilt.AddRange(bonusBlock);
        int updateIdx = rebuilt.Count;
        rebuilt.Add(stamp);
        int returnNewIdx = rebuilt.Count + tail.FindIndex(s => s is EX_Return);
        rebuilt.AddRange(tail);
        fn.ScriptBytecode = rebuilt.ToArray();

        // Recompute the two absolute jump targets.
        var starts = new List<uint>();
        uint off = 0;
        foreach (var s in rebuilt)
        {
            starts.Add(off);
            off += (uint)s.GetSize(asset);
        }
        outerGate.CodeOffset = starts[returnNewIdx];
        skipBonus.CodeOffset = starts[updateIdx];
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);

        // LastShotTime sentinel: 0 means no prior FreeAim hit.
        var cdo = asset.Exports.OfType<NormalExport>()
            .FirstOrDefault(e => e.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal));
        if (cdo is not null)
        {
            var prop = cdo.Data.OfType<DoublePropertyData>()
                .FirstOrDefault(p => DataTableEditor.CleanName(p.Name) == "AbsoluteDamageModifier");
            if (prop is not null) prop.Value = 0.0;
        }
    }

    // ─────────────────────────── Adrenaline ───────────────────────────

    private static void PatchAdrenaline(UAsset asset, double threshold)
    {
        var fn = Pictos15Support.FindFunction(asset, "ProcessAPChange")
            ?? throw new InvalidDataException("Adrenaline: ProcessAPChange missing");
        var stmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("Adrenaline: no bytecode");
        if (stmts.Count == 0 || stmts[0] is not EX_LetBool gate)
            throw new InvalidDataException("Adrenaline: turn-start gate missing");
        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);

        // Join the turn-start gate with:
        //   Self.TargetCharacterStats.CurrentHP < Self.TargetCharacterStats.GetMaxHP() * threshold
        // Stats has no MaxHP property; GetMaxHP writes its double result into a
        // local out-parameter (same pattern as Batch04 / SosStatusEffect).
        var targetPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "TargetCharacterStats") },
            FindClassImport(asset, "BP_BattleBuffInstance_C")));
        KismetExpression StatsObj() => new EX_InstanceVariable { Variable = ClonePtr(targetPtr) };
        var statsClass = LuneSkillsKit.EnsureObjectImport(asset, StatsPkg, StatsCls,
            "BlueprintGeneratedClass", "/Script/Engine");
        var hpPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "CurrentHP") }, statsClass));
        KismetExpression ReadStat(KismetPropertyPointer ptr) => new EX_Context
        {
            ObjectExpression = StatsObj(),
            RValuePointer = ClonePtr(ptr),
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(ptr) },
        };

        var maxHpLocal = EnsureLocalKind(asset, fn, "B09_AdrenalineMaxHp", LocalKind.Double);
        KismetExpression L(KismetPropertyPointer p) => new EX_LocalVariable { Variable = ClonePtr(p) };
        var getMaxHp = new EX_Context
        {
            ObjectExpression = StatsObj(),
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetMaxHP"),
                Parameters = new KismetExpression[] { L(maxHpLocal) },
            },
        };

        var less = EnsureMathFn(asset, "Less_DoubleDouble");
        var mult = EnsureMathFn(asset, "Multiply_DoubleDouble");
        var andFn = EnsureMathFn(asset, "BooleanAND");
        var hpCheck = new EX_CallMath
        {
            StackNode = less,
            Parameters = new KismetExpression[]
            {
                ReadStat(hpPtr),
                new EX_CallMath
                {
                    StackNode = mult,
                    Parameters = new KismetExpression[]
                    {
                        L(maxHpLocal),
                        new EX_DoubleConst { Value = threshold },
                    },
                },
            },
        };
        gate.AssignmentExpression = new EX_CallMath
        {
            StackNode = andFn,
            Parameters = new[] { gate.AssignmentExpression, hpCheck },
        };
        stmts.Insert(0, getMaxHp);
        fn.ScriptBytecode = stmts.ToArray();
        RemapJumpTargetsByMap(asset, fn, oldStarts, oldIdx => oldIdx + 1);
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    // ─────────────────────────── With Interest ───────────────────────────

    private static void PatchWithInterestSkip(string modDir)
    {
        var path = StageBattleBase(modDir);
        var asset = PictosCreateKit.OpenAsset(path);
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "OnSkipTurnChosen")
            ?? throw new InvalidDataException("WithInterest: OnSkipTurnChosen missing");
        var stmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("WithInterest: OnSkipTurnChosen has no bytecode");
        if (FindCallName(stmts, "GainAP") is not null) return; // already patched

        int returnIdx = stmts.FindIndex(s => s is EX_Return);
        if (returnIdx <= 0)
            throw new InvalidDataException("WithInterest: unexpected OnSkipTurnChosen shape");

        // Template for reading self.AC_jRPG_CharacterStats from existing bytecode.
        EX_InstanceVariable? statsTpl = null;
        foreach (var export in asset.Exports.OfType<FunctionExport>())
        {
            if (export.ScriptBytecode is null) continue;
            MayhemFixKit.Walk(export.ScriptBytecode, e =>
            {
                if (statsTpl is null && e is EX_InstanceVariable iv &&
                    PtrName(iv.Variable) == "AC_jRPG_CharacterStats")
                    statsTpl = (EX_InstanceVariable)MayhemFixKit.CloneKismet(iv);
            });
            if (statsTpl is not null) break;
        }
        if (statsTpl is null)
            throw new InvalidDataException("WithInterest: CharacterStats property template missing");

        var hasLocal = EnsureLocalKind(asset, fn, "B09_HasWithInterest", LocalKind.Bool);
        var apDoubleLocal = EnsureLocalKind(asset, fn, "B09_CurrentApDouble", LocalKind.Double);
        var bonusLocal = EnsureLocalKind(asset, fn, "B09_ApBonus", LocalKind.Int);

        KismetExpression L(KismetPropertyPointer p) => new EX_LocalVariable { Variable = ClonePtr(p) };
        KismetExpression StatsObj() => new EX_InstanceVariable { Variable = ClonePtr(statsTpl.Variable) };

        var statsClass = LuneSkillsKit.EnsureObjectImport(asset, StatsPkg, StatsCls,
            "BlueprintGeneratedClass", "/Script/Engine");
        var bcPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "BattleBuffComponent") }, statsClass));
        var markerClass = LuneSkillsKit.EnsureObjectImport(asset,
            $"{PassiveGameDir}/BP_LU_WithInterest", "BP_LU_WithInterest_C",
            "BlueprintGeneratedClass", "/Script/Engine");

        var emptyPtr = new KismetPropertyPointer(new FFieldPath());

        // Member read uses the property pointer as RValuePointer (not a local),
        // matching vanilla SourceCharacter.BattleBuffComponent reads.
        var bcRead = new EX_Context
        {
            ObjectExpression = StatsObj(),
            RValuePointer = ClonePtr(bcPtr),
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(bcPtr) },
        };
        var hasCall = new EX_Context
        {
            ObjectExpression = bcRead,
            RValuePointer = ClonePtr(hasLocal),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = markerClass } },
            },
        };

        // CurrentAP is a DoubleProperty on stats: read via GetCurrentAP(out double),
        // compute (CurrentAP * 2.0) / 3.0 in double math, then FTrunc to int.
        var getCurrentAp = new EX_Context
        {
            ObjectExpression = StatsObj(),
            RValuePointer = ClonePtr(emptyPtr),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetCurrentAP"),
                Parameters = new KismetExpression[] { L(apDoubleLocal) },
            },
        };
        var multiplyDouble = EnsureMathFn(asset, "Multiply_DoubleDouble");
        var divideDouble = EnsureMathFn(asset, "Divide_DoubleDouble");
        var trunc = EnsureMathFn(asset, "FTrunc");
        var greater = EnsureMathFn(asset, "Greater_IntInt");
        var bonusExpr = new EX_CallMath
        {
            StackNode = trunc,
            Parameters = new KismetExpression[]
            {
                new EX_CallMath
                {
                    StackNode = divideDouble,
                    Parameters = new KismetExpression[]
                    {
                        new EX_CallMath
                        {
                            StackNode = multiplyDouble,
                            Parameters = new KismetExpression[]
                            {
                                L(apDoubleLocal),
                                new EX_DoubleConst { Value = 2.0 },
                            },
                        },
                        new EX_DoubleConst { Value = 3.0 },
                    },
                },
            },
        };
        var gainAp = new EX_Context
        {
            ObjectExpression = StatsObj(),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GainAP"),
                Parameters = new KismetExpression[]
                {
                    L(bonusLocal),
                    new EX_ByteConst { Value = 1 },
                },
            },
            RValuePointer = ClonePtr(emptyPtr),
        };

        var skipHas = new EX_JumpIfNot { BooleanExpression = L(hasLocal) };
        var skipZero = new EX_JumpIfNot
        {
            BooleanExpression = new EX_CallMath
            {
                StackNode = greater,
                Parameters = new KismetExpression[]
                {
                    L(bonusLocal),
                    new EX_IntConst { Value = 0 },
                },
            },
        };

        var rebuilt = new List<KismetExpression>();
        rebuilt.AddRange(stmts.Take(returnIdx));
        rebuilt.Add(new EX_LetBool { VariableExpression = L(hasLocal), AssignmentExpression = hasCall });
        rebuilt.Add(skipHas);
        rebuilt.Add(getCurrentAp);
        rebuilt.Add(new EX_Let
        {
            Value = ClonePtr(bonusLocal),
            Variable = L(bonusLocal),
            Expression = bonusExpr,
        });
        rebuilt.Add(skipZero);
        rebuilt.Add(gainAp);
        int returnNewIdx = rebuilt.Count;
        rebuilt.AddRange(stmts.Skip(returnIdx));
        fn.ScriptBytecode = rebuilt.ToArray();

        var starts = new List<uint>();
        uint off = 0;
        foreach (var s in rebuilt)
        {
            starts.Add(off);
            off += (uint)s.GetSize(asset);
        }
        skipHas.CodeOffset = starts[returnNewIdx];
        skipZero.CodeOffset = starts[returnNewIdx];
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
        asset.Write(path);
    }

    private static string StageBattleBase(string modDir)
    {
        var existing = FileCopy.FindUnder(modDir, BattleBase + ".uasset");
        if (existing is not null) return existing;
        var tables = Path.Combine(EditorPaths.RepoRoot, "work", "tables");
        string? src = null;
        foreach (var root in new[]
                 {
                     Path.Combine(tables, BattleBase),
                     Path.Combine(tables, "party_five"),
                     tables,
                 })
        {
            if (!Directory.Exists(root)) continue;
            src = Directory.EnumerateFiles(root, BattleBase + ".uasset", SearchOption.AllDirectories)
                .FirstOrDefault(p => !p.Contains(Path.DirectorySeparatorChar + "__rt" +
                                                Path.DirectorySeparatorChar, StringComparison.Ordinal));
            if (src is not null) break;
        }
        if (src is null)
        {
            var dir = Path.Combine(tables, BattleBase);
            Directory.CreateDirectory(dir);
            using (Packer.DonorExtract.SuspendMods())
                new Retoc().ToLegacy(dir, BattleBase);
            src = FileCopy.FindUnder(dir, BattleBase + ".uasset")
                ?? throw new FileNotFoundException(BattleBase + ".uasset not found after extraction");
        }
        var idx = src.IndexOf("Sandfall", StringComparison.Ordinal);
        if (idx < 0) throw new InvalidDataException(BattleBase + " is not under Sandfall/");
        var dest = Path.Combine(modDir, src[idx..]);
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        FileCopy.AssetPair(src, dest);
        return dest;
    }

    // ─────────────────── Penetrating pre-defense hook ───────────────────

    private static string StageBattleDamages(string modDir)
    {
        var existing = FileCopy.FindUnder(modDir, "BP_BattleDamages.uasset");
        if (existing is not null) return existing;
        var tables = Path.Combine(EditorPaths.RepoRoot, "work", "tables");
        var src = Path.Combine(tables, "battle_damages", "Sandfall", "Content",
            "Gameplay", "Battle", "BP_BattleDamages.uasset");
        if (!File.Exists(src)) src = FileCopy.FindTablesAsset("BP_BattleDamages.uasset");
        if (src is null)
        {
            var dir = Path.Combine(tables, "battle_damages");
            Directory.CreateDirectory(dir);
            using (Packer.DonorExtract.SuspendMods())
                new Retoc().ToLegacy(dir, "BP_BattleDamages");
            src = FileCopy.FindTablesAsset("BP_BattleDamages.uasset")
                ?? throw new FileNotFoundException("BP_BattleDamages.uasset not found after extraction");
        }
        var idx = src.IndexOf("Sandfall", StringComparison.Ordinal);
        if (idx < 0) throw new InvalidDataException("BP_BattleDamages is not under Sandfall/");
        var dest = Path.Combine(modDir, src[idx..]);
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        FileCopy.AssetPair(src, dest);
        return dest;
    }

    /// <summary>
    /// Per-wearer, per-hit defense bypass installed in BP_BattleDamages.ApplyDefense
    /// itself (called before ProcessDealtRawDamages by ReceiveDamageFromObject).
    /// The vanilla entry branch skips defense when IgnoreTargetDefense is true;
    /// we widen that branch to also skip when the source wearer has the matching
    /// Penetrating marker passive and the damage reason is 3 (FreeAim) or 4 (Base Attack).
    /// Idempotent; reuses an already-staged BP_BattleDamages so CritDamage /
    /// DamageCap / Dizzy late patches are preserved.
    /// </summary>
    private static void PatchPenetratingDefenseHook(string modDir)
    {
        var path = StageBattleDamages(modDir);
        var asset = PictosCreateKit.OpenAsset(path);
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "ApplyDefense")
            ?? throw new InvalidDataException("Penetrating hook: BP_BattleDamages.ApplyDefense missing");
        var stmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("Penetrating hook: ApplyDefense has no bytecode");
        bool already = false;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (already) return;
                if (e is EX_ObjectConst oc && oc.Value.IsImport())
                {
                    var nm = ImportObjectName(asset, oc.Value);
                    if (nm is "BP_LU_PenetratingShot_C" or "BP_LU_PenetratingAttack_C") already = true;
                }
            });
        if (already) return;

        int condIdx = -1;
        EX_LetBool? cond = null;
        for (int i = 0; i < stmts.Count; i++)
        {
            if (stmts[i] is not EX_LetBool lb || lb.AssignmentExpression is not EX_CallMath cm) continue;
            if (ImportObjectName(asset, cm.StackNode) != "Not_PreBool") continue;
            bool ignoreRead = false;
            MayhemFixKit.Walk(new[] { cm }, e =>
            {
                if (e is EX_InstanceVariable iv && PtrName(iv.Variable) == "IgnoreTargetDefense")
                    ignoreRead = true;
            });
            if (!ignoreRead) continue;
            condIdx = i;
            cond = lb;
            break;
        }
        if (cond is null || condIdx < 0)
            throw new InvalidDataException("Penetrating hook: ApplyDefense IgnoreTargetDefense gate not found");

        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);
        var shotLocal = EnsureLocalKind(asset, fn, "B09_PenShotHas", LocalKind.Bool);
        var attackLocal = EnsureLocalKind(asset, fn, "B09_PenAtkHas", LocalKind.Bool);
        var reason3Local = EnsureLocalKind(asset, fn, "B09_PenReason3", LocalKind.Bool);
        var reason4Local = EnsureLocalKind(asset, fn, "B09_PenReason4", LocalKind.Bool);
        var bypassLocal = EnsureLocalKind(asset, fn, "B09_PenBypass", LocalKind.Bool);

        var shotClass = LuneSkillsKit.EnsureObjectImport(asset,
            $"{PassiveGameDir}/BP_LU_PenetratingShot", "BP_LU_PenetratingShot_C",
            "BlueprintGeneratedClass", "/Script/Engine");
        var attackClass = LuneSkillsKit.EnsureObjectImport(asset,
            $"{PassiveGameDir}/BP_LU_PenetratingAttack", "BP_LU_PenetratingAttack_C",
            "BlueprintGeneratedClass", "/Script/Engine");
        var statsClass = LuneSkillsKit.EnsureObjectImport(asset, StatsPkg, StatsCls,
            "BlueprintGeneratedClass", "/Script/Engine");

        var sourceTpl = FindInstanceTemplate(asset, "SourceCharacter",
            asset.Exports.OfType<FunctionExport>().FirstOrDefault(f => f.ObjectName.ToString() == "GetSourceCharacter"));
        var reasonTpl = FindInstanceTemplate(asset, "DamageReason");
        KismetExpression L(KismetPropertyPointer p) => new EX_LocalVariable { Variable = ClonePtr(p) };
        KismetExpression Inst(EX_InstanceVariable t) => (KismetExpression)MayhemFixKit.CloneKismet(t);

        var bcPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "BattleBuffComponent") }, statsClass));
        EX_Context ReadBc() => new EX_Context
        {
            ObjectExpression = Inst(sourceTpl),
            RValuePointer = ClonePtr(bcPtr),
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(bcPtr) },
        };
        EX_LetBool HasBuff(FPackageIndex buffClass, KismetPropertyPointer local) => new EX_LetBool
        {
            VariableExpression = L(local),
            AssignmentExpression = new EX_Context
            {
                ObjectExpression = ReadBc(),
                RValuePointer = ClonePtr(local),
                ContextExpression = new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = FName.FromString(asset, "HasBuffOfClass"),
                    Parameters = new KismetExpression[] { new EX_ObjectConst { Value = buffClass } },
                },
            },
        };
        var eqByte = EnsureMathFn(asset, "EqualEqual_ByteByte");
        EX_LetBool ReasonLet(KismetPropertyPointer local, byte reason) => new EX_LetBool
        {
            VariableExpression = L(local),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = eqByte,
                Parameters = new KismetExpression[] { Inst(reasonTpl), new EX_ByteConst { Value = reason } },
            },
        };
        var andFn = EnsureMathFn(asset, "BooleanAND");
        var orFn = EnsureMathFn(asset, "BooleanOR");
        var notPreBool = EnsureMathFn(asset, "Not_PreBool");

        // PopExecutionFlowIfNot pops to the early Return (skipping all defense)
        // when its condition is FALSE. Vanilla cond = Not(IgnoreTargetDefense):
        // Ignore=true => cond=false => skip defense. To make our bypass skip
        // defense too, the combined condition must be:
        //   BooleanAND(Not(IgnoreTargetDefense), Not_PreBool(bypass))
        cond.AssignmentExpression = new EX_CallMath
        {
            StackNode = andFn,
            Parameters = new[]
            {
                cond.AssignmentExpression,
                new EX_CallMath
                {
                    StackNode = notPreBool,
                    Parameters = new[] { L(bypassLocal) },
                },
            },
        };
        var block = new KismetExpression[]
        {
            HasBuff(shotClass, shotLocal),
            HasBuff(attackClass, attackLocal),
            ReasonLet(reason3Local, 3),
            ReasonLet(reason4Local, 4),
            new EX_LetBool
            {
                VariableExpression = L(bypassLocal),
                AssignmentExpression = new EX_CallMath
                {
                    StackNode = orFn,
                    Parameters = new[]
                    {
                        new EX_CallMath
                        {
                            StackNode = andFn,
                            Parameters = new KismetExpression[] { L(shotLocal), L(reason3Local) },
                        },
                        new EX_CallMath
                        {
                            StackNode = andFn,
                            Parameters = new KismetExpression[] { L(attackLocal), L(reason4Local) },
                        },
                    },
                },
            },
        };
        stmts.InsertRange(condIdx, block);
        fn.ScriptBytecode = stmts.ToArray();
        RemapJumpTargetsByMap(asset, fn, oldStarts,
            oldIdx => oldIdx < condIdx ? oldIdx : oldIdx + block.Length);
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
        asset.Write(path);
    }

    // ─────────────────────────── shared helpers ───────────────────────────

    private static bool JumpsOk(UAsset asset, FunctionExport? fn)
    {
        if (fn?.ScriptBytecode is null) return false;
        try { PartyFiveKit.VerifyJumps(asset, fn); return true; }
        catch { return false; }
    }

    private static string? FindCallName(IEnumerable<KismetExpression> stmts, string name)
    {
        string? hit = null;
        foreach (var s in stmts)
            MayhemFixKit.Walk(new[] { s }, e =>
            {
                if (hit is not null) return;
                if (e is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == name) hit = name;
                else if (e is EX_VirtualFunction vf && vf.VirtualFunctionName.ToString() == name) hit = name;
            });
        return hit;
    }

    private static void RemapJumpTargetsSameLayout(UAsset asset, FunctionExport fn,
        IReadOnlyList<uint> oldStarts)
    {
        var stmts = fn.ScriptBytecode!;
        var newStarts = PartyFiveKit.StatementStarts(asset, stmts);
        uint Map(uint target)
        {
            int idx = 0;
            for (int i = 0; i < oldStarts.Count; i++)
            {
                if (oldStarts[i] <= target) idx = i;
                else break;
            }
            uint rel = target - oldStarts[idx];
            return newStarts[Math.Min(idx, newStarts.Count - 1)] + rel;
        }
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                switch (e)
                {
                    case EX_Jump j: j.CodeOffset = Map(j.CodeOffset); break;
                    case EX_JumpIfNot jn: jn.CodeOffset = Map(jn.CodeOffset); break;
                    case EX_PushExecutionFlow pf: pf.PushingAddress = Map(pf.PushingAddress); break;
                    case EX_SwitchValue sv:
                        sv.EndGotoOffset = Map(sv.EndGotoOffset);
                        for (int i = 0; i < sv.Cases.Length; i++)
                            sv.Cases[i].NextOffset = Map(sv.Cases[i].NextOffset);
                        break;
                }
            });
    }

    private static void RemapJumpTargetsByMap(UAsset asset, FunctionExport fn,
        IReadOnlyList<uint> oldStarts, Func<int, int> oldToNew)
    {
        var stmts = fn.ScriptBytecode!;
        var newStarts = PartyFiveKit.StatementStarts(asset, stmts);
        uint Map(uint target)
        {
            int idx = 0;
            for (int i = 0; i < oldStarts.Count; i++)
            {
                if (oldStarts[i] <= target) idx = i;
                else break;
            }
            uint rel = target - oldStarts[idx];
            int ni = oldToNew(idx);
            if (ni < 0 || ni >= newStarts.Count)
                throw new InvalidDataException($"remapped jump index {ni} out of range");
            return newStarts[ni] + rel;
        }
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                switch (e)
                {
                    case EX_Jump j: j.CodeOffset = Map(j.CodeOffset); break;
                    case EX_JumpIfNot jn: jn.CodeOffset = Map(jn.CodeOffset); break;
                    case EX_PushExecutionFlow pf: pf.PushingAddress = Map(pf.PushingAddress); break;
                    case EX_SwitchValue sv:
                        sv.EndGotoOffset = Map(sv.EndGotoOffset);
                        for (int i = 0; i < sv.Cases.Length; i++)
                            sv.Cases[i].NextOffset = Map(sv.Cases[i].NextOffset);
                        break;
                }
            });
    }

    private static T? FindExpr<T>(IEnumerable<KismetExpression> stmts, Func<T, bool> match)
        where T : KismetExpression
    {
        T? hit = null;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (hit is null && e is T t && match(t)) hit = t;
            });
        return hit;
    }

    private static string ImportObjectName(UAsset asset, FPackageIndex? idx) =>
        idx is { } p && p.IsImport() && Math.Abs(p.Index) - 1 < asset.Imports.Count
            ? asset.Imports[Math.Abs(p.Index) - 1].ObjectName.ToString()
            : "";

    private static int FindStmtIndexWithCall(UAsset asset, IReadOnlyList<KismetExpression> stmts, string name)
    {
        for (int i = 0; i < stmts.Count; i++)
        {
            bool hit = false;
            MayhemFixKit.Walk(new[] { stmts[i] }, e =>
            {
                if (hit) return;
                if (e is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == name) hit = true;
                else if (e is EX_VirtualFunction vf && vf.VirtualFunctionName.ToString() == name) hit = true;
                else if (e is EX_FinalFunction ff && ff.StackNode is { } sn && sn.IsImport()
                         && ImportObjectName(asset, sn) == name) hit = true;
            });
            if (hit) return i;
        }
        return -1;
    }

    private static EX_InstanceVariable FindInstanceTemplate(UAsset asset, string fieldName,
        FunctionExport? prefer = null)
    {
        EX_InstanceVariable? hit = null;
        if (prefer?.ScriptBytecode is not null)
            MayhemFixKit.Walk(prefer.ScriptBytecode, e =>
            {
                if (hit is null && e is EX_InstanceVariable iv && PtrName(iv.Variable) == fieldName)
                    hit = (EX_InstanceVariable)MayhemFixKit.CloneKismet(iv);
            });
        if (hit is not null) return hit;
        foreach (var export in asset.Exports.OfType<FunctionExport>())
        {
            if (export.ScriptBytecode is null) continue;
            MayhemFixKit.Walk(export.ScriptBytecode, e =>
            {
                if (hit is null && e is EX_InstanceVariable iv && PtrName(iv.Variable) == fieldName)
                    hit = (EX_InstanceVariable)MayhemFixKit.CloneKismet(iv);
            });
            if (hit is not null) break;
        }
        return hit ?? throw new InvalidDataException("instance property template missing: " + fieldName);
    }

    private enum LocalKind { Bool, Double, Int, Object }

    private static KismetPropertyPointer GetLocalPtr(UAsset asset, FunctionExport fn, string name)
    {
        if (!(fn.LoadedProperties ?? Array.Empty<FProperty>()).Any(p => p.Name.ToString() == name))
            throw new InvalidDataException($"local '{name}' missing in {fn.ObjectName}");
        return new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, name) },
            FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));
    }

    private static KismetPropertyPointer EnsureLocalKind(UAsset asset, FunctionExport fn,
        string name, LocalKind kind, FPackageIndex? objectClass = null)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (!props.Any(p => p.Name.ToString() == name))
        {
            bool IsKind(FProperty p) => kind switch
            {
                LocalKind.Bool => p is FBoolProperty,
                LocalKind.Double => p is FGenericProperty d && d.SerializedType.ToString() == "DoubleProperty",
                LocalKind.Int => p is FGenericProperty g && g.SerializedType.ToString() == "IntProperty",
                LocalKind.Object => p is FObjectProperty,
                _ => false,
            };
            FProperty? tpl = props.FirstOrDefault(p => IsKind(p) && !IsParm(p));
            if (tpl is null)
            {
                foreach (var f in asset.Exports.OfType<FunctionExport>())
                {
                    tpl = (f.LoadedProperties ?? Array.Empty<FProperty>())
                        .FirstOrDefault(p => IsKind(p) && !IsParm(p));
                    if (tpl is not null) break;
                }
            }
            FProperty prop;
            if (tpl is not null)
            {
                prop = (FProperty)ShallowClone(tpl);
                if (kind == LocalKind.Object && prop is FObjectProperty op && objectClass is not null)
                    op.PropertyClass = objectClass;
            }
            else
            {
                prop = kind switch
                {
                    LocalKind.Bool => new FBoolProperty
                    {
                        SerializedType = FName.FromString(asset, "BoolProperty"),
                        ElementSize = 1, FieldSize = 1, ByteOffset = 0, ByteMask = 1, FieldMask = 255,
                        NativeBool = true,
                    },
                    LocalKind.Double => new FGenericProperty
                    {
                        SerializedType = FName.FromString(asset, "DoubleProperty"), ElementSize = 8,
                    },
                    LocalKind.Int => new FGenericProperty
                    {
                        SerializedType = FName.FromString(asset, "IntProperty"), ElementSize = 4,
                    },
                    LocalKind.Object => new FObjectProperty
                    {
                        SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
                        PropertyClass = objectClass,
                    },
                    _ => throw new ArgumentException(nameof(kind)),
                };
            }
            prop.Name = FName.FromString(asset, name);
            prop.PropertyFlags = EPropertyFlags.CPF_None;
            prop.RepIndex = 0;
            prop.ArrayDim = EArrayDim.TArray;
            props.Add(prop);
            fn.LoadedProperties = props.ToArray();
        }
        return new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, name) },
            FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));
    }

    private static string PtrName(KismetPropertyPointer? p) =>
        p?.New?.Path?.FirstOrDefault()?.ToString() ?? "";

    private static KismetPropertyPointer ClonePtr(KismetPropertyPointer p) =>
        new(new FFieldPath((FName[])(p.New?.Path ?? Array.Empty<FName>()).Clone(),
            p.New?.ResolvedOwner ?? FPackageIndex.FromRawIndex(0)));

    private static bool IsParm(FProperty p) => (p.PropertyFlags & EPropertyFlags.CPF_Parm) != 0;

    private static bool IsIntLike(FProperty p) =>
        p is not FBoolProperty && p is not FObjectProperty && p.ElementSize == 4
        && (p.Name.ToString().Contains("int", StringComparison.OrdinalIgnoreCase)
            || p is FGenericProperty gp && gp.SerializedType?.ToString() == "IntProperty");

    private static FProperty? FindTemplateLocal(UAsset asset, Func<FProperty, bool> matches)
    {
        foreach (var f in asset.Exports.OfType<FunctionExport>())
            foreach (var p in f.LoadedProperties ?? Array.Empty<FProperty>())
                if (matches(p)) return p;
        return null;
    }

    private static KismetPropertyPointer EnsureLocal(UAsset asset, FunctionExport fn,
        string name, Func<FProperty, bool> matches)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (!props.Any(p => p.Name.ToString() == name))
        {
            var tpl = props.FirstOrDefault(p => matches(p) && !IsParm(p))
                ?? FindTemplateLocal(asset, p => matches(p) && !IsParm(p))
                ?? props.FirstOrDefault(matches)
                ?? FindTemplateLocal(asset, matches)
                ?? throw new InvalidDataException($"no local template for {name} in {fn.ObjectName}");
            var prop = (FProperty)ShallowClone(tpl);
            prop.Name = FName.FromString(asset, name);
            prop.PropertyFlags = EPropertyFlags.CPF_None;
            prop.RepIndex = 0;
            props.Add(prop);
            fn.LoadedProperties = props.ToArray();
        }
        return new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, name) },
            FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));
    }

    private static object ShallowClone(object o)
    {
        var m = o.GetType().GetMethod("MemberwiseClone",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        return m.Invoke(o, null)!;
    }

    private static FPackageIndex FindClassImport(UAsset asset, string className)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
            if (asset.Imports[i].ObjectName.ToString() == className)
                return FPackageIndex.FromImport(i);
        throw new InvalidDataException("class import missing: " + className);
    }

    private static FPackageIndex EnsureEngineFunction(UAsset asset, string library, string functionName)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() != functionName) continue;
            if (imp.OuterIndex is { } oi && oi.IsImport()
                && asset.Imports[Math.Abs(oi.Index) - 1].ObjectName.ToString() == library)
                return FPackageIndex.FromImport(i);
        }
        FPackageIndex? enginePkg = null, lib = null;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == "/Script/Engine" && imp.ClassName.ToString() == "Package")
                enginePkg = FPackageIndex.FromImport(i);
            if (imp.ObjectName.ToString() == library && imp.ClassName.ToString() == "Class")
                lib = FPackageIndex.FromImport(i);
            if (imp.ObjectName.ToString() == library && imp.OuterIndex is { } lo && lo.IsImport()
                && asset.Imports[Math.Abs(lo.Index) - 1].ObjectName.ToString() == "/Script/Engine"
                && lib is null)
                lib = FPackageIndex.FromImport(i);
        }
        enginePkg ??= asset.AddImport(new Import("/Script/CoreUObject", "Package",
            FPackageIndex.FromRawIndex(0), "/Script/Engine", false, asset));
        lib ??= asset.AddImport(new Import("/Script/CoreUObject", "Class",
            enginePkg, library, false, asset));
        return asset.AddImport(new Import("/Script/CoreUObject", "Object",
            lib, functionName, false, asset));
    }

    private static FPackageIndex EnsureMathFn(UAsset asset, string name) =>
        EnsureEngineFunction(asset, "KismetMathLibrary", name);

    // ─────────────────────────── Verify ───────────────────────────

    public static void Verify(string modDir, Action<bool, string> check)
    {
        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset")!;
        var pe = new DataTableEditor(pePath);
        var peJson = JObject.Parse(pe.Dump());
        var itemsPath = PictosCreateKit.FindAsset(modDir, "DT_jRPG_Items.uasset")!;
        var items = JObject.Parse(new DataTableEditor(itemsPath).Dump());
        var defPath = PictosCreateKit.FindAsset(modDir, "DT_PictosDefinitions.uasset")!;
        var defs = JObject.Parse(new DataTableEditor(defPath).Dump());
        var iconPath = PictosCreateKit.StagePictoIcons(modDir);
        var icons = JObject.Parse(new DataTableEditor(iconPath).Dump());
        var balPath = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset")!;
        var bal = JObject.Parse(new DataTableEditor(balPath).Dump());

        foreach (var spec in Specs)
        {
            var id = spec.Id;
            check(peJson[id] is not null, $"batch09 {id}: DT_PassiveEffects row");
            check(items[id] is not null, $"batch09 {id}: DT_jRPG_Items row");
            check(defs[id] is not null, $"batch09 {id}: DT_PictosDefinitions row");
            check(icons[id] is not null, $"batch09 {id}: DT_PictoIcons row");
            check((int?)peJson[id]?["LuminaCost"] == spec.LuminaCost,
                $"batch09 {id}: LP cost {spec.LuminaCost}");
            check((int?)peJson[id]?["LuminaUnlockStepsCount"] == 4,
                $"batch09 {id}: unlock steps 4");
            var cats = (peJson[id]?["Categories"] as JArray)?.Select(x => x.ToString()).ToList() ?? new List<string>();
            check(cats.Count == spec.Tags.Length, $"batch09 {id}: exact category tag count");
            foreach (var tag in spec.Tags)
                check(cats.Contains("E_PassiveEffectCategory::" + Pictos15Support.TagEnum(tag)),
                    $"batch09 {id}: tag {tag}");
            var buffs = peJson[id]?["BattleBuffs"] as JArray;
            check(buffs is not null && buffs.Any(b => b.ToString().Contains("/BP_LU_" + id + ",") || b.ToString().Contains("/BP_LU_" + id + "_C") || b.ToString().Contains("/BP_LU_" + id)),
                $"batch09 {id}: main BP in BattleBuffs");
            var bp = PictosCreateKit.FindAsset(modDir, "BP_LU_" + id + ".uasset");
            var da = PictosCreateKit.FindAsset(modDir, "DA_GearPictos_" + id + ".uasset");
            check(bp is not null, $"batch09 {id}: BP_LU_{id}.uasset exists");
            check(da is not null, $"batch09 {id}: DA_GearPictos_{id}.uasset exists");
            if (bp is not null)
            {
                var u = PictosCreateKit.OpenAsset(bp);
                check(u.GetNameMapIndexList().Any(n => n?.Value == "BP_LU_" + id + "_C"),
                    $"batch09 {id}: BP defines BP_LU_{id}_C");
            }
        }

        // Alicia's Curse I
        {
            var peRow = peJson["AliciasCurse1"];
            var buffs = peRow?["BattleBuffs"] as JArray;
            check(buffs is not null && buffs.Count == 2 && buffs.Any(b => b.ToString().Contains(Curse1AuxBp + ",") || b.ToString().Contains(Curse1AuxBp)),
                "batch09 AliciasCurse1: two BattleBuffs (Silence + Base Attack damage)");
            var main = PictosCreateKit.FindAsset(modDir, "BP_LU_AliciasCurse1.uasset");
            if (main is not null)
            {
                var u = PictosCreateKit.OpenAsset(main);
                var names = u.GetNameMapIndexList().Select(n => n?.Value ?? "").ToList();
                var uber = u.Exports.OfType<FunctionExport>()
                    .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal));
                var startFn = u.Exports.OfType<FunctionExport>()
                    .FirstOrDefault(f => f.ObjectName.ToString() == "ProcessBattleStartEvent");
                bool silenceClass = false, silencePkg = false, durationKey = false, turnDuration = false;
                bool activate = false, setInt = false, spawn = false, setPermanent = false;
                int activateIdx = -1, setPermanentIdx = -1;
                silencePkg = u.Imports.Any(i => i.ObjectName.ToString()
                    == "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Silence");
                var uberStmts = uber?.ScriptBytecode ?? Array.Empty<KismetExpression>();
                for (int si = 0; si < uberStmts.Length; si++)
                {
                    int stmtIdx = si;
                    MayhemFixKit.Walk(new[] { uberStmts[si] }, e =>
                    {
                        if (e is EX_ObjectConst oc && ImportObjectName(u, oc.Value) == "BP_BattleBuff_Silence_C")
                            silenceClass = true;
                        if (e is EX_NameConst nc)
                        {
                            var v = nc.Value.ToString();
                            if (v == Curse1DurationKey) durationKey = true;
                            if (v == "TurnDuration") turnDuration = true;
                        }
                        if (e is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == "ActivateBuff")
                        {
                            activate = true;
                            if (activateIdx < 0) activateIdx = stmtIdx;
                        }
                        if (e is EX_LocalVirtualFunction lp && lp.VirtualFunctionName.ToString() == "SetPermanent")
                        {
                            setPermanent = true;
                            if (setPermanentIdx < 0) setPermanentIdx = stmtIdx;
                        }
                        if (e is EX_CallMath cm && ImportObjectName(u, cm.StackNode) == "SetIntPropertyByName")
                            setInt = true;
                        if (e is EX_CallMath cm2 && ImportObjectName(u, cm2.StackNode) == "SpawnObject")
                            spawn = true;
                    });
                }
                check(startFn is not null && startFn.ScriptBytecode is { Length: > 0 },
                    "batch09 AliciasCurse1: ProcessBattleStartEvent present");
                check(silenceClass && silencePkg,
                    "batch09 AliciasCurse1: imports/spawns vanilla Silence buff class+package");
                check(spawn && activate && setInt && turnDuration && durationKey,
                    "batch09 AliciasCurse1: battle-start SpawnObject + TurnDuration + ActivateBuff uses own duration row");
                check(setPermanent && setPermanentIdx >= 0 && activateIdx >= 0 && setPermanentIdx < activateIdx,
                    "batch09 AliciasCurse1: marks spawned Silence permanent before ActivateBuff (no 500+ turn warning)");
                check(JumpsOk(u, uber), "batch09 AliciasCurse1: ubergraph jump targets valid");
                check(!names.Any(s => s.Contains("BP_BattleBuff_Cursed") || s.Contains("AutoCurse_Duration")),
                    "batch09 AliciasCurse1: drops AutoCurse donor refs");
            }
            check((float?)bal[Curse1DurationKey]?["FloatValue"] == 9999f,
                "batch09 AliciasCurse1: Silence duration row = 9999 turns (not infinite/reapply-on-cleanse)");
            check((float?)bal[Curse1DamageKey]?["FloatValue"] == 0.5f,
                "batch09 AliciasCurse1: Base Attack +50% row");
            var aux = PictosCreateKit.FindAsset(modDir, Curse1AuxBp + ".uasset");
            check(aux is not null, "batch09 AliciasCurse1: damage aux BP exists");
            if (aux is not null)
            {
                var u = PictosCreateKit.OpenAsset(aux);
                var names = u.GetNameMapIndexList().Select(n => n?.Value ?? "").ToList();
                var fn = Pictos15Support.FindFunction(u, "ProcessDealtRawDamages");
                bool key = false, reason4 = false, addMod = false;
                foreach (var st in fn?.ScriptBytecode ?? Array.Empty<KismetExpression>())
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_NameConst nc && nc.Value.ToString() == Curse1DamageKey) key = true;
                        if (e is EX_CallMath cm && ImportObjectName(u, cm.StackNode) == "EqualEqual_ByteByte"
                            && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 4)
                            reason4 = true;
                        if (e is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == "AddDamageModifier")
                            addMod = true;
                    });
                check(names.Any(s => s.Contains(Curse1DamageKey)) && !names.Any(s => s.Contains("AugmentedAttack_DamageIncrease")),
                    "batch09 AliciasCurse1: damage aux reads own +50% key");
                check(fn is not null && reason4 && addMod && key,
                    "batch09 AliciasCurse1: aux applies Base Attack modifier on DamageReason 4");
                check(JumpsOk(u, fn), "batch09 AliciasCurse1: damage aux jump targets valid");
            }
        }

        // Alicia's Curse II
        {
            var peRow = peJson["AliciasCurse2"];
            var buffs = peRow?["BattleBuffs"] as JArray;
            check(buffs is not null && buffs.Count == 2 && buffs.Any(b => b.ToString().Contains(Curse2AuxBp)),
                "batch09 AliciasCurse2: two BattleBuffs (marker passive + Fire damage)");
            var main = PictosCreateKit.FindAsset(modDir, "BP_LU_AliciasCurse2.uasset");
            if (main is not null)
            {
                var u = PictosCreateKit.OpenAsset(main);
                var names = u.GetNameMapIndexList().Select(n => n?.Value ?? "").ToList();
                check(names.Any(s => s.Contains(Curse2CostKey)),
                    "batch09 AliciasCurse2: stages own AP cost target key");
                check(!names.Any(s => s.Contains("APDiscount_APReduction")),
                    "batch09 AliciasCurse2: drops APDiscount key");
                var modFn = u.Exports.OfType<FunctionExport>()
                    .FirstOrDefault(f => f.ObjectName.ToString() == "ModifyOwnerSkillStates");
                var modStmts = modFn?.ScriptBytecode?.ToArray() ?? Array.Empty<KismetExpression>();
                bool noOp = modStmts.Length == 1 && modStmts[0] is EX_Return;
                check(noOp, "batch09 AliciasCurse2: main BP is an inert marker passive");
                check(JumpsOk(u, modFn), "batch09 AliciasCurse2: marker entry jump targets valid");
            }
            check((float?)bal[Curse2CostKey]?["FloatValue"] == 33f,
                "batch09 AliciasCurse2: AP cost target row = 33");

            var stPath = PictosCreateKit.FindAsset(modDir, "BP_SkillState.uasset");
            check(stPath is not null, "batch09 AliciasCurse2: BP_SkillState override staged");
            if (stPath is not null)
            {
                var su = PictosCreateKit.OpenAsset(stPath);
                var costFn = su.Exports.OfType<FunctionExport>()
                    .FirstOrDefault(f => f.ObjectName.ToString() == "GetSkillCost");
                var costStmts = costFn?.ScriptBytecode?.ToList() ?? new List<KismetExpression>();
                bool hasMarker = false, hasBuffCall = false, hasTypeByte1 = false;
                bool hasCostGt9 = false, hasAnd = false, hasForce33 = false;
                foreach (var st in costStmts)
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_ObjectConst oc && oc.Value.IsImport()
                            && ImportObjectName(su, oc.Value) == "BP_LU_AliciasCurse2_C")
                            hasMarker = true;
                        if (e is EX_LocalVirtualFunction lv &&
                            lv.VirtualFunctionName.ToString() == "HasBuffOfClass")
                            hasBuffCall = true;
                        if (e is EX_CallMath eq && ImportObjectName(su, eq.StackNode) == "EqualEqual_ByteByte"
                            && eq.Parameters.Length == 2 && eq.Parameters[1] is EX_ByteConst bc && bc.Value == 1)
                            hasTypeByte1 = true;
                        if (e is EX_CallMath gt && ImportObjectName(su, gt.StackNode) == "Greater_IntInt"
                            && gt.Parameters.Length == 2 && gt.Parameters[1] is EX_IntConst ic && ic.Value == 9)
                            hasCostGt9 = true;
                        if (e is EX_CallMath ca && ImportObjectName(su, ca.StackNode) == "BooleanAND")
                            hasAnd = true;
                        if (e is EX_IntConst ic33 && ic33.Value == 33)
                            hasForce33 = true;
                    });
                check(hasMarker && hasBuffCall && hasTypeByte1 && hasCostGt9 && hasAnd && hasForce33,
                    "batch09 AliciasCurse2: BP_SkillState.GetSkillCost forces 33 for marker + SkillType==1 + cost>9");
                check(JumpsOk(su, costFn), "batch09 AliciasCurse2: BP_SkillState.GetSkillCost jump targets valid");
            }
            check((float?)bal[Curse2FireKey]?["FloatValue"] == 0.5f,
                "batch09 AliciasCurse2: Fire skill +50% row");
            var aux = PictosCreateKit.FindAsset(modDir, Curse2AuxBp + ".uasset");
            check(aux is not null, "batch09 AliciasCurse2: fire damage aux BP exists");
            if (aux is not null)
            {
                var u = PictosCreateKit.OpenAsset(aux);
                var names = u.GetNameMapIndexList().Select(n => n?.Value ?? "").ToList();
                check(names.Any(s => s.Contains(Curse2FireKey)) && !names.Any(s => s.Contains("SkillsFireDMG+_DamageIncrease")),
                    "batch09 AliciasCurse2: Fire aux reads own key, drops donor key");
                var cdo = u.Exports.OfType<NormalExport>()
                    .FirstOrDefault(e => e.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal));
                bool fire = false, skill = false;
                foreach (var p in cdo?.Data.OfType<ArrayPropertyData>() ?? Enumerable.Empty<ArrayPropertyData>())
                {
                    var first = p.Value?.OfType<EnumPropertyData>().FirstOrDefault();
                    var field = DataTableEditor.CleanName(p.Name);
                    if (field == "DamageType" && RawName(first?.Value) == "EAttackType::NewEnumerator0") fire = true;
                    if (field == "CheckDamageReason" && RawName(first?.Value) == "EDamageReason::NewEnumerator0") skill = true;
                }
                var fn = Pictos15Support.FindFunction(u, "ProcessDealtRawDamages");
                bool ownKey = false, inputBase = false;
                foreach (var st in fn?.ScriptBytecode ?? Array.Empty<KismetExpression>())
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_NameConst nc && nc.Value.ToString() == Curse2FireKey) ownKey = true;
                        if (e is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == "GetInputBaseElement")
                            inputBase = true;
                    });
                check(fire && skill && ownKey && inputBase,
                    "batch09 AliciasCurse2: Fire aux filters input-base Fire + Skill and selects own key");
                check(JumpsOk(u, fn), "batch09 AliciasCurse2: Fire aux jump targets valid");
            }
        }

        // Ricochet I–III
        foreach (var id in new[] { "Ricochet1", "Ricochet2", "Ricochet3" })
        {
            var bp = PictosCreateKit.FindAsset(modDir, "BP_LU_" + id + ".uasset");
            if (bp is null) continue;
            var u = PictosCreateKit.OpenAsset(bp);
            var fn = Pictos15Support.FindFunction(u, "ProcessDealtRawDamages");
            var stmts = fn?.ScriptBytecode?.ToList() ?? new List<KismetExpression>();
            int removeIdx = FindStmtIndexWithCall(u, stmts, "Array_RemoveItem");
            int lengthIdx = FindStmtIndexWithCall(u, stmts, "Array_Length");
            int randIdx = FindStmtIndexWithCall(u, stmts, "Array_Random");
            int rollIdx = FindStmtIndexWithCall(u, stmts, "RandomBoolWithWeight");
            int returnIdx = stmts.FindLastIndex(s => s is EX_Return);
            var starts = fn?.ScriptBytecode is null ? new List<uint>() : PartyFiveKit.StatementStarts(u, fn.ScriptBytecode);
            double expectedMult = id switch { "Ricochet1" => 0.05, "Ricochet2" => 0.10, _ => 0.15 };
            bool hasRandom = false, hasExpectedMult = false, hasStaleDonor = false, hasFreeAimGate = false;
            bool hasWeight01 = false, hasLengthOnTemp = false, hasRemoveTempAndTarget = false;
            bool hasGreater0 = false, hasGuardJump = false, hasRollJump = false, hasRandOnTemp = false;
            foreach (var st in stmts)
                MayhemFixKit.Walk(new[] { st }, e =>
                {
                    if (e is EX_CallMath cm && ImportObjectName(u, cm.StackNode) == "RandomBoolWithWeight")
                    {
                        hasRandom = true;
                        if (cm.Parameters.Length == 1 && cm.Parameters[0] is EX_FloatConst fc && Math.Abs(fc.Value - 0.1f) < 1e-6f)
                            hasWeight01 = true;
                    }
                    if (e is EX_CallMath cmG && ImportObjectName(u, cmG.StackNode) == "Greater_IntInt"
                        && cmG.Parameters.Length == 2 && cmG.Parameters[1] is EX_IntConst ic0 && ic0.Value == 0)
                        hasGreater0 = true;
                    if (e is EX_CallMath cmE && ImportObjectName(u, cmE.StackNode) == "EqualEqual_ByteByte"
                        && cmE.Parameters.Length == 2 && cmE.Parameters[1] is EX_ByteConst bc3 && bc3.Value == 3)
                        hasFreeAimGate = true;
                    if (e is EX_ByteConst bc && bc.Value == 3) hasFreeAimGate = true;
                    if (e is EX_DoubleConst dc)
                    {
                        if (Math.Abs(dc.Value - expectedMult) < 1e-9) hasExpectedMult = true;
                        if (Math.Abs(expectedMult - 0.15) > 1e-9
                            && Math.Abs(dc.Value - 0.15) < 1e-9) hasStaleDonor = true;
                    }
                    if (e is EX_FinalFunction ff && ff.StackNode is { } sn && sn.IsImport())
                    {
                        var nm = ImportObjectName(u, sn);
                        if (nm == "Array_Length" && ff.Parameters.Length == 1
                            && ff.Parameters[0] is EX_LocalVariable lvL && PtrName(lvL.Variable) == "Temp_wildcard_Variable")
                            hasLengthOnTemp = true;
                        if (nm == "Array_RemoveItem" && ff.Parameters.Length == 2
                            && ff.Parameters[0] is EX_LocalVariable lvA && PtrName(lvA.Variable) == "Temp_wildcard_Variable"
                            && ff.Parameters[1] is EX_LocalVariable lvT && PtrName(lvT.Variable) == "CallFunc_GetCharacterBattleBase_jRPG_CharacterBattleBase")
                            hasRemoveTempAndTarget = true;
                        if (nm == "Array_Random" && ff.Parameters.Length >= 1
                            && ff.Parameters[0] is EX_LocalVariable lvR && PtrName(lvR.Variable) == "Temp_wildcard_Variable")
                            hasRandOnTemp = true;
                    }
                });
            foreach (var st in stmts)
            {
                if (st is not EX_JumpIfNot jn) continue;
                if (returnIdx >= 0 && starts.Count > returnIdx && jn.CodeOffset == starts[returnIdx] && lengthIdx >= 0 && rollIdx >= 0)
                {
                    int? idx = null;
                    for (int i = 0; i < stmts.Count; i++) if (ReferenceEquals(stmts[i], st)) { idx = i; break; }
                    if (idx is int si)
                    {
                        if (si > lengthIdx && si < rollIdx) hasGuardJump = true;
                        if (si > rollIdx && si < randIdx) hasRollJump = true;
                    }
                }
            }
            check(hasRandom && hasWeight01, $"batch09 {id}: 10% RandomBoolWithWeight(0.1) roll");
            check(hasExpectedMult && !hasStaleDonor,
                $"batch09 {id}: additional damage {expectedMult * 100:0}% (tier value applied)");
            check(hasFreeAimGate, $"batch09 {id}: keeps FreeAim DamageReason 3 gate");
            check(removeIdx >= 0 && randIdx > removeIdx && hasRemoveTempAndTarget && hasRandOnTemp,
                $"batch09 {id}: removes original target before random other-enemy pick");
            check(lengthIdx > removeIdx && lengthIdx < randIdx && hasLengthOnTemp && hasGreater0 && hasGuardJump,
                $"batch09 {id}: Array_Length(Temp) > 0 guard before Array_Random");
            check(rollIdx > lengthIdx && rollIdx < randIdx && hasRollJump,
                $"batch09 {id}: 10% roll after other-target guard, not eager before it");
            check(JumpsOk(u, fn), $"batch09 {id}: jump targets valid");
        }

        // Penetrating Shot / Attack + shared pre-ApplyDefense hook
        {
            var bdPath = PictosCreateKit.FindAsset(modDir, "BP_BattleDamages.uasset");
            check(bdPath is not null, "batch09 Penetrating: shared BP_BattleDamages staged for pre-defense hook");
            if (bdPath is not null)
            {
                var bd = PictosCreateKit.OpenAsset(bdPath);
                var fn = bd.Exports.OfType<FunctionExport>()
                    .FirstOrDefault(f => f.ObjectName.ToString() == "ApplyDefense");
                check(fn?.ScriptBytecode is not null, "batch09 Penetrating: BP_BattleDamages.ApplyDefense present");
                var stmts = fn?.ScriptBytecode?.ToList() ?? new List<KismetExpression>();
                bool shotClass = false, attackClass = false, shotPkg = false, attackPkg = false;
                bool hasBuffCalls = false, bcPointerOk = false, sourceTplOk = false;
                bool reason3 = false, reason4 = false, boolAnd = false, boolOr = false;
                bool condOrBypass = false, ignoreGate = false;
                int condIdx = -1;
                shotPkg = bd.Imports.Any(i => i.ObjectName.ToString() == $"{PassiveGameDir}/BP_LU_PenetratingShot");
                attackPkg = bd.Imports.Any(i => i.ObjectName.ToString() == $"{PassiveGameDir}/BP_LU_PenetratingAttack");
                for (int si = 0; si < stmts.Count; si++)
                {
                    MayhemFixKit.Walk(new[] { stmts[si] }, e =>
                    {
                        if (e is EX_ObjectConst oc)
                        {
                            var nm = ImportObjectName(bd, oc.Value);
                            if (nm == "BP_LU_PenetratingShot_C") shotClass = true;
                            if (nm == "BP_LU_PenetratingAttack_C") attackClass = true;
                        }
                        if (e is EX_Context ctx && ctx.ContextExpression is EX_LocalVirtualFunction lv)
                        {
                            if (lv.VirtualFunctionName.ToString() == "HasBuffOfClass")
                                hasBuffCalls = true;
                        }
                        if (e is EX_Context read && read.ContextExpression is EX_InstanceVariable ivB
                            && PtrName(ivB.Variable) == "BattleBuffComponent"
                            && PtrName(read.RValuePointer) == "BattleBuffComponent")
                        {
                            if (read.ObjectExpression is EX_InstanceVariable ivS && PtrName(ivS.Variable) == "SourceCharacter")
                                sourceTplOk = true;
                            bcPointerOk = true;
                        }
                        if (e is EX_CallMath cm && ImportObjectName(bd, cm.StackNode) == "EqualEqual_ByteByte"
                            && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ByteConst bc)
                        {
                            if (bc.Value == 3) reason3 = true;
                            if (bc.Value == 4) reason4 = true;
                        }
                        if (e is EX_CallMath cm2 && ImportObjectName(bd, cm2.StackNode) == "BooleanAND") boolAnd = true;
                        if (e is EX_CallMath cm3 && ImportObjectName(bd, cm3.StackNode) == "BooleanOR") boolOr = true;
                        if (e is EX_LetBool lb && lb.AssignmentExpression is EX_CallMath andCall
                            && ImportObjectName(bd, andCall.StackNode) == "BooleanAND"
                            && andCall.Parameters.Length == 2 && andCall.Parameters[0] is EX_CallMath np
                            && ImportObjectName(bd, np.StackNode) == "Not_PreBool"
                            && andCall.Parameters[1] is EX_CallMath npBypass
                            && ImportObjectName(bd, npBypass.StackNode) == "Not_PreBool"
                            && npBypass.Parameters.Length == 1
                            && npBypass.Parameters[0] is EX_LocalVariable)
                        {
                            bool ign = false;
                            MayhemFixKit.Walk(new[] { np }, x =>
                            {
                                if (x is EX_InstanceVariable iv && PtrName(iv.Variable) == "IgnoreTargetDefense") ign = true;
                            });
                            if (ign)
                            {
                                condOrBypass = true;
                                ignoreGate = true;
                                if (condIdx < 0) condIdx = si;
                            }
                        }
                    });
                }
                int buffIdx = FindStmtIndexWithCall(bd, stmts, "HasBuffOfClass");
                int calcIdx = FindStmtIndexWithCall(bd, stmts, "CalculateDefense");
                check(shotClass && attackClass && shotPkg && attackPkg,
                    "batch09 Penetrating: ApplyDefense references both marker passive class/package paths");
                check(hasBuffCalls && sourceTplOk && bcPointerOk,
                    "batch09 Penetrating: HasBuffOfClass reads SourceCharacter.BattleBuffComponent via property pointer");
                check(reason3 && reason4 && boolAnd && boolOr,
                    "batch09 Penetrating: DamageReason 3/4 gates for shot/attack");
                check(condOrBypass && ignoreGate && buffIdx >= 0 && condIdx >= 0 && buffIdx < condIdx
                    && (calcIdx < 0 || condIdx < calcIdx),
                    "batch09 Penetrating: bypass gates IgnoreTargetDefense skip branch before CalculateDefense");
                check(JumpsOk(bd, fn), "batch09 Penetrating: ApplyDefense jump targets valid");
            }
            foreach (var (id, reason) in new[] { ("PenetratingShot", (byte)3), ("PenetratingAttack", (byte)4) })
            {
                var bp = PictosCreateKit.FindAsset(modDir, "BP_LU_" + id + ".uasset");
                if (bp is null) continue;
                var u = PictosCreateKit.OpenAsset(bp);
                var fn = Pictos15Support.FindFunction(u, "ProcessDealtRawDamages");
                bool hasTrueSetter = false, hasFalseSetter = false, hasAdd = false, hasReason = false;
                foreach (var st in fn?.ScriptBytecode ?? Array.Empty<KismetExpression>())
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_Context ctx && ctx.ContextExpression is EX_LocalVirtualFunction lv)
                        {
                            if (lv.VirtualFunctionName.ToString() == "Set Ignore Target Defense"
                                && lv.Parameters.Length == 1 && lv.Parameters[0] is EX_True)
                                hasTrueSetter = true;
                            if (lv.VirtualFunctionName.ToString() == "Set Ignore Target Defense"
                                && lv.Parameters.Length == 1 && lv.Parameters[0] is EX_False)
                                hasFalseSetter = true;
                            if (lv.VirtualFunctionName.ToString() == "AddDamageModifier") hasAdd = true;
                        }
                        if (e is EX_ByteConst bc && bc.Value == reason) hasReason = true;
                    });
                check(!hasAdd && !hasTrueSetter && hasFalseSetter,
                    $"batch09 {id}: cloned passive is inert (no AddDamageModifier / no true setter)");
                check(hasReason, $"batch09 {id}: keeps DamageReason {reason} marker gate");
                check(JumpsOk(u, fn), $"batch09 {id}: marker BP jump targets valid");
            }
        }

        // Focused Shot
        {
            var bp = PictosCreateKit.FindAsset(modDir, "BP_LU_FocusedShot.uasset");
            check(bp is not null, "batch09 FocusedShot: BP exists");
            if (bp is not null)
            {
                var u = PictosCreateKit.OpenAsset(bp);
                var names = u.GetNameMapIndexList().Select(n => n?.Value ?? "").ToList();
                check(names.Any(s => s.Contains(FocusedKey)), "batch09 FocusedShot: reads own +10% row");
                var fn = Pictos15Support.FindFunction(u, "ProcessDealtRawDamages");
                var stmts = fn?.ScriptBytecode?.ToList() ?? new List<KismetExpression>();
                var starts = fn?.ScriptBytecode is null ? new List<uint>() : PartyFiveKit.StatementStarts(u, fn.ScriptBytecode);
                int returnIdx = stmts.FindLastIndex(s => s is EX_Return);
                int addModIdx = FindStmtIndexWithCall(u, stmts, "AddDamageModifier");
                int setDoubleIdx = FindStmtIndexWithCall(u, stmts, "SetDoublePropertyByName");
                var classIdx = u.Exports.IndexOf(u.Exports.OfType<ClassExport>().First());
                int expectedOwner = FPackageIndex.FromExport(classIdx).Index;
                EX_JumpIfNot? outerGate = null, readyGate = null;
                foreach (var st in stmts)
                {
                    if (st is not EX_JumpIfNot jn) continue;
                    if (jn.BooleanExpression is EX_LocalVariable lv
                        && PtrName(lv.Variable) == "CallFunc_EqualEqual_ByteByte_ReturnValue")
                        outerGate = jn;
                    else if (jn.BooleanExpression is EX_CallMath cm
                             && ImportObjectName(u, cm.StackNode) == "BooleanAND")
                        readyGate = jn;
                }
                bool readyTime = false, readyZero = false, readySub = false, readyFive = false;
                bool readyLast = false, readyAnd = false, readyGe = false;
                if (readyGate?.BooleanExpression is EX_CallMath readyExpr)
                {
                    MayhemFixKit.Walk(new[] { readyExpr }, e =>
                    {
                        if (e is EX_CallMath cm && cm.StackNode is { } sn && sn.IsImport())
                        {
                            var nm = ImportObjectName(u, sn);
                            if (nm == "GetTimeSeconds") readyTime = true;
                            if (nm == "Subtract_DoubleDouble") readySub = true;
                            if (nm == "GreaterEqual_DoubleDouble") readyGe = true;
                            if (nm == "BooleanAND") readyAnd = true;
                            if (nm == "Greater_DoubleDouble") readyZero = true;
                        }
                        if (e is EX_DoubleConst dc)
                        {
                            if (Math.Abs(dc.Value - 0.0) < 1e-9) readyZero = true;
                            if (Math.Abs(dc.Value - 5.0) < 1e-9) readyFive = true;
                        }
                        if (e is EX_InstanceVariable iv && PtrName(iv.Variable) == "AbsoluteDamageModifier"
                            && iv.Variable?.New?.ResolvedOwner?.Index == expectedOwner)
                            readyLast = true;
                    });
                }
                bool stampOk = false;
                if (setDoubleIdx >= 0)
                    MayhemFixKit.Walk(new[] { stmts[setDoubleIdx] }, e =>
                    {
                        if (e is EX_CallMath cm && ImportObjectName(u, cm.StackNode) == "SetDoublePropertyByName"
                            && cm.Parameters.Length == 3
                            && cm.Parameters[0] is EX_Self
                            && cm.Parameters[1] is EX_NameConst nc && nc.Value.ToString() == "AbsoluteDamageModifier"
                            && cm.Parameters[2] is EX_CallMath gt
                            && ImportObjectName(u, gt.StackNode) == "GetTimeSeconds")
                            stampOk = true;
                    });
                bool bonusKey = false;
                foreach (var st in stmts)
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_NameConst nc && nc.Value.ToString() == FocusedKey) bonusKey = true;
                    });
                int outerIdx = outerGate is null ? -1 : stmts.IndexOf(outerGate);
                int readyIdx = readyGate is null ? -1 : stmts.IndexOf(readyGate);
                check(stmts.Count(s => s is EX_JumpIfNot) == 2 && outerGate is not null && readyGate is not null,
                    "batch09 FocusedShot: outer DamageReason gate + ready gate present");
                check(outerGate is not null && returnIdx >= 0 && starts.Count > returnIdx
                    && outerGate.CodeOffset == starts[returnIdx],
                    "batch09 FocusedShot: outer FreeAim gate targets Return");
                check(readyGate is not null && setDoubleIdx >= 0 && starts.Count > setDoubleIdx
                    && readyGate.CodeOffset == starts[setDoubleIdx],
                    "batch09 FocusedShot: ready gate skips to timestamp update");
                check(readyTime && readySub && readyGe && readyAnd && readyFive && readyLast && readyZero,
                    "batch09 FocusedShot: ready = last>0 AND (GetTimeSeconds-last)>=5 using own double pointer");
                check(bonusKey && addModIdx > readyIdx && addModIdx > 0 && addModIdx < setDoubleIdx,
                    "batch09 FocusedShot: +10% modifier block sits between ready gate and timestamp update");
                check(stampOk && setDoubleIdx > addModIdx && setDoubleIdx < returnIdx,
                    "batch09 FocusedShot: stamp update after bonus block before Out/Return");
                int timeCalls = 0;
                foreach (var st in stmts)
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_CallMath cm && ImportObjectName(u, cm.StackNode) == "GetTimeSeconds") timeCalls++;
                    });
                check(timeCalls >= 2, "batch09 FocusedShot: GetTimeSeconds used for gate and stamp");
                var cdo = u.Exports.OfType<NormalExport>()
                    .FirstOrDefault(e => e.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal));
                var sentinel = cdo?.Data.OfType<DoublePropertyData>()
                    .FirstOrDefault(p => DataTableEditor.CleanName(p.Name) == "AbsoluteDamageModifier")?.Value;
                check(sentinel == 0.0, "batch09 FocusedShot: timestamp sentinel defaults to 0");
                check(JumpsOk(u, fn), "batch09 FocusedShot: jump targets valid");
            }
            check((float?)bal[FocusedKey]?["FloatValue"] == 0.10f,
                "batch09 FocusedShot: +10% row");
        }

        // With Interest (late hook; Apply only creates the marker passive)
        {
            var bp = PictosCreateKit.FindAsset(modDir, "BP_LU_WithInterest.uasset");
            check(bp is not null, "batch09 WithInterest: marker BP exists");
            var basePath = FileCopy.FindUnder(modDir, BattleBase + ".uasset");
            check(basePath is not null, "batch09 WithInterest: ApplyLateHooks stages Battle_Base for skip hook");
            if (basePath is not null)
            {
                var u = PictosCreateKit.OpenAsset(basePath);
                var fn = u.Exports.OfType<FunctionExport>()
                    .FirstOrDefault(f => f.ObjectName.ToString() == "OnSkipTurnChosen");
                var stmts = fn?.ScriptBytecode?.ToList() ?? new List<KismetExpression>();
                bool hasBuff = false, hasMarker = false, readPointerOk = false, hasGain = false;
                bool getAp = false, getApOutDouble = false, mulDouble2 = false, divDouble3 = false;
                bool trunc = false, intMath = false, gainReason1 = false, gainLocal = false;
                bool hasDoubleLocal = (fn?.LoadedProperties ?? Array.Empty<FProperty>()).Any(p =>
                    p.Name.ToString() == "B09_CurrentApDouble"
                    && p is FGenericProperty g && g.SerializedType.ToString() == "DoubleProperty");
                foreach (var st in stmts)
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_Context ctx && ctx.ContextExpression is EX_LocalVirtualFunction lv)
                        {
                            if (lv.VirtualFunctionName.ToString() == "HasBuffOfClass")
                            {
                                hasBuff = true;
                                if (lv.Parameters.Length == 1 && lv.Parameters[0] is EX_ObjectConst oc
                                    && ImportObjectName(u, oc.Value) == "BP_LU_WithInterest_C")
                                    hasMarker = true;
                                if (ctx.ObjectExpression is EX_Context bcRead
                                    && bcRead.ContextExpression is EX_InstanceVariable ivB
                                    && PtrName(ivB.Variable) == "BattleBuffComponent"
                                    && PtrName(bcRead.RValuePointer) == "BattleBuffComponent"
                                    && bcRead.ObjectExpression is EX_InstanceVariable ivS
                                    && PtrName(ivS.Variable) == "AC_jRPG_CharacterStats")
                                    readPointerOk = true;
                            }
                            if (lv.VirtualFunctionName.ToString() == "GetCurrentAP")
                            {
                                getAp = true;
                                if (lv.Parameters.Length == 1 && lv.Parameters[0] is EX_LocalVariable apLv
                                    && PtrName(apLv.Variable) == "B09_CurrentApDouble"
                                    && PtrName(ctx.RValuePointer) == "")
                                    getApOutDouble = true;
                            }
                            if (lv.VirtualFunctionName.ToString() == "GainAP")
                            {
                                hasGain = true;
                                if (lv.Parameters.Length == 2
                                    && lv.Parameters[0] is EX_LocalVariable
                                    && lv.Parameters[1] is EX_ByteConst b1 && b1.Value == 1)
                                    gainReason1 = true;
                            }
                        }
                        if (e is EX_CallMath cm && cm.StackNode is { } sn && sn.IsImport())
                        {
                            var nm = ImportObjectName(u, sn);
                            if (nm == "Multiply_DoubleDouble")
                            {
                                bool two = false, local = false;
                                foreach (var p in cm.Parameters)
                                {
                                    if (p is EX_DoubleConst d && Math.Abs(d.Value - 2.0) < 1e-9) two = true;
                                    if (p is EX_LocalVariable lv2 && PtrName(lv2.Variable) == "B09_CurrentApDouble") local = true;
                                }
                                if (two && local) mulDouble2 = true;
                            }
                            if (nm == "Divide_DoubleDouble")
                            {
                                bool three = cm.Parameters.Any(p => p is EX_DoubleConst d && Math.Abs(d.Value - 3.0) < 1e-9);
                                if (three) divDouble3 = true;
                            }
                            if (nm == "FTrunc") trunc = true;
                            if (nm == "Multiply_IntInt" || nm == "Divide_IntInt") intMath = true;
                        }
                    });
                gainLocal = hasGain; // GainAP int local operand is checked via GetCurrentAP/FTrunc int flow
                check(hasBuff && hasMarker && readPointerOk,
                    "batch09 WithInterest: HasBuffOfClass(BP_LU_WithInterest_C) reads BattleBuffComponent via property pointer");
                check(hasDoubleLocal && getAp && getApOutDouble && !intMath,
                    "batch09 WithInterest: reads CurrentAP as double via GetCurrentAP(out double)");
                check(mulDouble2 && divDouble3 && trunc,
                    "batch09 WithInterest: floor(CurrentAP * 2.0 / 3.0) via double ops + FTrunc");
                check(hasGain && gainReason1 && gainLocal,
                    "batch09 WithInterest: grants int AP via GainAP(bonus, 1)");
                check(JumpsOk(u, fn), "batch09 WithInterest: skip-hook jump targets valid");
            }
        }

        // Adrenaline I / II
        foreach (var (id, threshold) in new[] { ("Adrenaline1", 0.02), ("Adrenaline2", 0.05) })
        {
            var bp = PictosCreateKit.FindAsset(modDir, "BP_LU_" + id + ".uasset");
            if (bp is null) continue;
            var u = PictosCreateKit.OpenAsset(bp);
            var fn = Pictos15Support.FindFunction(u, "ProcessAPChange");
            var stmts = fn?.ScriptBytecode?.ToList() ?? new List<KismetExpression>();
            bool hasThreshold = false, hasHp = false, hasMaxProp = false, hasTurnStart = false, hasLess = false;
            bool hasGetMax = false, hasMaxDoubleLocal = false, gateOk = false, getMaxBeforeGate = false;
            int getMaxIdx = -1, gateIdx = -1;
            var maxHpLocal = fn?.LoadedProperties?.FirstOrDefault(p =>
                p.Name.ToString() == "B09_AdrenalineMaxHp");
            hasMaxDoubleLocal = maxHpLocal is FGenericProperty gd
                && gd.SerializedType.ToString() == "DoubleProperty";
            for (int si = 0; si < stmts.Count; si++)
            {
                int stmtIndex = si;
                MayhemFixKit.Walk(new[] { stmts[si] }, e =>
                {
                    if (e is EX_DoubleConst dc && Math.Abs(dc.Value - threshold) < 1e-9) hasThreshold = true;
                    if (e is EX_InstanceVariable iv)
                    {
                        var nm = PtrName(iv.Variable);
                        if (nm == "CurrentHP") hasHp = true;
                        if (nm == "MaxHP") hasMaxProp = true;
                    }
                    if (e is EX_Context ctx && ctx.ContextExpression is EX_LocalVirtualFunction lv
                        && lv.VirtualFunctionName.ToString() == "GetMaxHP")
                    {
                        hasGetMax = true;
                        getMaxIdx = stmtIndex;
                        if (lv.Parameters.Length != 1 || lv.Parameters[0] is not EX_LocalVariable mp
                            || PtrName(mp.Variable) != "B09_AdrenalineMaxHp"
                            || !(ctx.ObjectExpression is EX_InstanceVariable owner
                                 && PtrName(owner.Variable) == "TargetCharacterStats"))
                            hasGetMax = false;
                    }
                    if (e is EX_CallMath cm && ImportObjectName(u, cm.StackNode) == "Less_DoubleDouble"
                        && cm.Parameters.Length == 2)
                    {
                        bool firstHp = cm.Parameters[0] is EX_Context c0
                            && c0.ContextExpression is EX_InstanceVariable iv0 && PtrName(iv0.Variable) == "CurrentHP";
                        bool secondMax = cm.Parameters[1] is EX_CallMath mul
                            && ImportObjectName(u, mul.StackNode) == "Multiply_DoubleDouble"
                            && mul.Parameters.Length == 2
                            && mul.Parameters.Any(p => p is EX_LocalVariable lvP && PtrName(lvP.Variable) == "B09_AdrenalineMaxHp")
                            && mul.Parameters.Any(p => p is EX_DoubleConst d && Math.Abs(d.Value - threshold) < 1e-9);
                        if (firstHp && secondMax) hasLess = true;
                    }
                });
                if (stmts[si] is EX_LetBool lb && lb.AssignmentExpression is EX_CallMath andCm
                    && ImportObjectName(u, andCm.StackNode) == "BooleanAND")
                {
                    bool eq5 = false, lessHp = false;
                    MayhemFixKit.Walk(new[] { andCm }, x =>
                    {
                        if (x is EX_CallMath ce && ImportObjectName(u, ce.StackNode) == "EqualEqual_ByteByte"
                            && ce.Parameters.Length == 2 && ce.Parameters[1] is EX_ByteConst bc && bc.Value == 5)
                            eq5 = true;
                        if (x is EX_CallMath cl && ImportObjectName(u, cl.StackNode) == "Less_DoubleDouble"
                            && cl.Parameters.Length == 2)
                        {
                            bool firstHp = cl.Parameters[0] is EX_Context c0
                                && c0.ContextExpression is EX_InstanceVariable iv0 && PtrName(iv0.Variable) == "CurrentHP";
                            bool secondMax = cl.Parameters[1] is EX_CallMath mul
                                && ImportObjectName(u, mul.StackNode) == "Multiply_DoubleDouble"
                                && mul.Parameters.Length == 2
                                && mul.Parameters.Any(p => p is EX_LocalVariable lvP && PtrName(lvP.Variable) == "B09_AdrenalineMaxHp")
                                && mul.Parameters.Any(p => p is EX_DoubleConst d && Math.Abs(d.Value - threshold) < 1e-9);
                            if (firstHp && secondMax) lessHp = true;
                        }
                    });
                    if (eq5 && lessHp) { gateOk = true; gateIdx = si; }
                }
            }
            hasThreshold = hasThreshold || hasLess;
            getMaxBeforeGate = getMaxIdx >= 0 && gateIdx >= 0 && getMaxIdx < gateIdx;
            check(hasThreshold, $"batch09 {id}: threshold {threshold:P0}");
            check(hasHp && !hasMaxProp && hasLess,
                $"batch09 {id}: strict CurrentHP < GetMaxHP()*{threshold:P0} comparison (no MaxHP property)");
            check(hasGetMax && hasMaxDoubleLocal,
                $"batch09 {id}: GetMaxHP(out double local) call on TargetCharacterStats");
            check(gateOk && getMaxBeforeGate,
                $"batch09 {id}: BooleanAND with ChangeReason==5 turn-start gate and GetMaxHP before gate");
            check(JumpsOk(u, fn), $"batch09 {id}: jump targets valid");
            var key = id == "Adrenaline1" ? Adrenaline1Key : Adrenaline2Key;
            check((float?)bal[key]?["FloatValue"] == 1f, $"batch09 {id}: +1 AP row");
            check(PictosCreateKit.OpenAsset(bp).GetNameMapIndexList().Any(n => n?.Value == key),
                $"batch09 {id}: BP reads own ApBonus row");
        }
    }
}
