using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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

namespace E33ModEditor.Core;

/// <summary>
/// Batch 03 — Mark scaling &amp; status.
/// </summary>
public static class Picto15Batch03Kit
{
    public const string BatchName = "Batch 03 — Mark scaling & status";

    private const string PassivesRoot = "BP_LU/Sandfall/Content/Gameplay/Lumina/Passives";
    private const string MarkedPkg = "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Marked";
    private const string MarkedClass = "BP_BattleBuff_Marked_C";
    private const string StatsPkg = "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats";
    private const string StatsClass = "AC_jRPG_CharacterBattleStats_C";
    private const string BasePkg = "/Game/jRPGTemplate/Blueprints/Basics/BP_jRPG_Character_Battle_Base";
    private const string BaseClass = "BP_jRPG_Character_Battle_Base_C";
    private const string WrapperPkg = "/Game/Gameplay/Buffs/BP_BattleBuffInstanceWrapper";
    private const string WrapperClass = "BP_BattleBuffInstanceWrapper_C";
    private const string TargetHelpersPkg = "/Game/Gameplay/Battle/Targeting/FL_TargetingHelpers";
    private const string TargetHelpersClass = "FL_TargetingHelpers_C";
    private const string BattleDamagesPkg = "/Game/Gameplay/Battle/BP_BattleDamages";
    private const string BattleDamagesClass = "BP_BattleDamages_C";

    private const string DuelDonorBp = "BP_LU_25PercentMoreDamageOnBurnEnemies";
    private const string BurnAffinityKey = "BurnAffinity_DamageIncrease";
    private const string EchoDonorBp = "BP_LU_ReinforcementParade";
    private const string EchoDonorKey = "ReinforcementParade_DamageIncreasePerParry";
    private const string EchoKey = "EchoMark_DamageIncreasePerMark";
    private const string ContagionDonorBp = "BP_LU_WeakeningMark";

    public static readonly Pictos15Support.PictoSpec[] Specs =
    {
        new("MarkedForDuel1", "Marked for Duel I",
            "Deal 5% more damage to the Marked enemy when only one enemy is Marked.",
            5, 1, new[] { "Mark", "Damage" }, DuelDonorBp,
            SourceBpPath: ResolveBp(PassivesRoot + "/OnDamageDealt/" + DuelDonorBp + ".uasset")),
        new("MarkedForDuel2", "Marked for Duel II",
            "Deal 10% more damage to the Marked enemy when only one enemy is Marked.",
            10, 2, new[] { "Mark", "Damage" }, DuelDonorBp,
            SourceBpPath: ResolveBp(PassivesRoot + "/OnDamageDealt/" + DuelDonorBp + ".uasset")),
        new("MarkedForDuel3", "Marked for Duel III",
            "Deal 15% more damage to the Marked enemy when only one enemy is Marked.",
            15, 3, new[] { "Mark", "Damage" }, DuelDonorBp,
            SourceBpPath: ResolveBp(PassivesRoot + "/OnDamageDealt/" + DuelDonorBp + ".uasset")),
        new("EchoMark", "Echo Mark",
            "Each consecutive hit on a Marked enemy deals +1% more damage, up to +100%. Resets when damaging an unmarked enemy.",
            10, 3, new[] { "Mark", "Damage" }, EchoDonorBp,
            SourceBpPath: ResolveBp(PassivesRoot + "/" + EchoDonorBp + ".uasset")),
        new("ContagionMark", "Contagion Mark",
            "While Marked, an enemy that attacks you also becomes Marked.",
            15, 3, new[] { "Mark", "Debuff", "StatusEffects" }, ContagionDonorBp,
            SourceBpPath: ResolveBp(PassivesRoot + "/" + ContagionDonorBp + ".uasset")),
        new("SnipersMark", "Sniper's Mark",
            "Free Aim hits deal 200% more damage to Marked enemies.",
            3, 1, new[] { "Mark", "FreeAim", "Damage" }, DuelDonorBp,
            SourceBpPath: ResolveBp(PassivesRoot + "/OnDamageDealt/" + DuelDonorBp + ".uasset")),
    };

    public static IEnumerable<(string Id, string DisplayName)> CreatedPictos =>
        Specs.Select(s => (s.Id, s.DisplayName));

    public static readonly string[] Parked = Array.Empty<string>();

    private static string? ResolveBp(string relative)
    {
        var root = Path.Combine(EditorPaths.RepoRoot, "work", "tables");
        var p = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(p) ? p : null;
    }

    public static int Apply(string modDir)
    {
        int n = 0;
        foreach (var spec in Specs)
        {
            switch (spec.Id)
            {
                case "MarkedForDuel1":
                case "MarkedForDuel2":
                case "MarkedForDuel3":
                {
                    float pct = spec.Id switch { "MarkedForDuel1" => 0.05f, "MarkedForDuel2" => 0.10f, _ => 0.15f };
                    var key = spec.Id + "_DamageIncrease";
                    Pictos15Support.Create(modDir, spec, asset => PatchMarkedForDuel(asset), new[]
                    {
                        ("BP_BattleBuff_Burn", "BP_BattleBuff_Marked"),
                        (BurnAffinityKey, key),
                    });
                    AddBalancingRow(modDir, BurnAffinityKey, key, pct);
                    n++;
                    break;
                }
                case "SnipersMark":
                {
                    var key = "SnipersMark_FreeAimDamageMultiplier";
                    Pictos15Support.Create(modDir, spec, asset => PatchSnipersMark(asset), new[]
                    {
                        ("BP_BattleBuff_Burn", "BP_BattleBuff_Marked"),
                        (BurnAffinityKey, key),
                    });
                    AddBalancingRow(modDir, BurnAffinityKey, key, 3.0f);
                    n++;
                    break;
                }
                case "EchoMark":
                {
                    Pictos15Support.Create(modDir, spec, asset => PatchEchoMark(asset), new[]
                    {
                        (EchoDonorKey, EchoKey),
                    });
                    AddBalancingRow(modDir, EchoDonorKey, EchoKey, 0.01f);
                    n++;
                    break;
                }
                case "ContagionMark":
                {
                    Pictos15Support.Create(modDir, spec, asset => PatchContagionMark(asset));
                    n++;
                    break;
                }
                default:
                    throw new InvalidOperationException("unhandled batch03 picto: " + spec.Id);
            }
        }
        return n;
    }

    private static void AddBalancingRow(string modDir, string donorKey, string newKey, float value)
    {
        var balPath = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset")
            ?? throw new FileNotFoundException("DT_Balancing_Luminas.uasset");
        var ed = new DataTableEditor(balPath);
        ed.CloneRow(donorKey, newKey);
        ed.Apply(new JObject
        {
            [newKey] = new JObject { ["FloatValue"] = value }
        }.ToString());
        ed.Save(balPath);
    }

    // ═════════════════════════════════════════════════════════════════════
    //  Marked for Duel I/II/III
    // ═════════════════════════════════════════════════════════════════════

    private static void PatchMarkedForDuel(UAsset asset)
    {
        var fn = FindFn(asset, "ProcessDealtRawDamages");
        var stmts = fn.ScriptBytecode!.ToList();
        var oldStarts = StatementStarts(asset, stmts);

        int hasBuffJump = -1;
        for (int i = 0; i < stmts.Count; i++)
        {
            if (stmts[i] is EX_JumpIfNot jn && jn.BooleanExpression is EX_LocalVariable lv
                && FieldName(lv.Variable) == "CallFunc_HasBuffOfClass_ReturnValue")
            {
                hasBuffJump = i;
                break;
            }
        }
        if (hasBuffJump < 0)
            throw new InvalidDataException("MarkedForDuel: target mark gate not found");
        int failIdx = Array.FindIndex(oldStarts, o => o == ((EX_JumpIfNot)stmts[hasBuffJump]).CodeOffset);
        if (failIdx < 0)
            throw new InvalidDataException("MarkedForDuel: fail target not found");
        int insertIdx = hasBuffJump + 1;

        var markedClass = EnsureBlueprintClass(asset, MarkedPkg, MarkedClass);
        var statsClass = EnsureBlueprintClass(asset, StatsPkg, StatsClass);
        var baseClass = EnsureBlueprintClass(asset, BasePkg, BaseClass);
        EnsureBlueprintClass(asset, TargetHelpersPkg, TargetHelpersClass);
        var targetCdo = EnsureCdo(asset, TargetHelpersPkg, TargetHelpersClass, TargetHelpersPkg);
        var arrayCdo = EnsureArrayLibraryCdo(asset);
        var arrayGet = EnsureEngineLibFn(asset, "KismetArrayLibrary", "Array_Get");
        var arrayLen = EnsureEngineLibFn(asset, "KismetArrayLibrary", "Array_Length");
        var lessFn = EnsureEngineLibFn(asset, "KismetMathLibrary", "Less_IntInt");
        var addFn = EnsureEngineLibFn(asset, "KismetMathLibrary", "Add_IntInt");
        var eqFn = EnsureEngineLibFn(asset, "KismetMathLibrary", "EqualEqual_IntInt");

        var enemiesPtr = AddLocal(asset, fn, "B03Enemies", MakeArrayProp(asset, baseClass));
        var indexPtr = AddLocal(asset, fn, "B03Index", MakeIntProp(asset));
        var lenPtr = AddLocal(asset, fn, "B03Len", MakeIntProp(asset));
        var countPtr = AddLocal(asset, fn, "B03Count", MakeIntProp(asset));
        var actorPtr = AddLocal(asset, fn, "B03Actor", MakeObjectProp(asset, baseClass));
        var statsPtr = AddLocal(asset, fn, "B03Stats", MakeObjectProp(asset, statsClass));
        var hasPtr = AddLocal(asset, fn, "B03HasMark", CloneBoolProp(asset, fn));

        var outVar = CloneBattleDamagesOutVar(fn, "BattleDamages");
        var block = new List<KismetExpression>();
        block.Add(MakeGetAllAliveEnemies(asset, targetCdo, enemiesPtr));
        block.Add(MakeIntLet(asset, countPtr, new EX_IntConst { Value = 0 }));
        block.Add(MakeIntLet(asset, indexPtr, new EX_IntConst { Value = 0 }));
        int loopStart = block.Count;
        block.Add(MakeArrayLength(asset, arrayCdo, arrayLen, enemiesPtr, lenPtr));
        var jumpExit = new EX_JumpIfNot
        {
            CodeOffset = 0,
            BooleanExpression = new EX_CallMath
            {
                StackNode = lessFn,
                Parameters = new KismetExpression[] { L(indexPtr), L(lenPtr) },
            },
        };
        block.Add(jumpExit);
        block.Add(new EX_Context
        {
            ObjectExpression = new EX_ObjectConst { Value = arrayCdo },
            RValuePointer = EmptyPtr(),
            ContextExpression = new EX_FinalFunction
            {
                StackNode = arrayGet,
                Parameters = new KismetExpression[] { L(enemiesPtr), L(indexPtr), L(actorPtr) },
            },
        });
        block.Add(MakeObjectPropertyReadLetObj(asset, actorPtr, statsPtr, "AC_jRPG_CharacterStats", baseClass));
        block.Add(MakeHasBuffOfClass(asset, statsPtr, hasPtr, markedClass, statsClass));
        var jumpSkipInc = new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = L(hasPtr) };
        block.Add(jumpSkipInc);
        block.Add(MakeIntLet(asset, countPtr, new EX_CallMath
        {
            StackNode = addFn,
            Parameters = new KismetExpression[] { L(countPtr), new EX_IntConst { Value = 1 } },
        }));
        int skipInc = block.Count;
        block.Add(MakeIntLet(asset, indexPtr, new EX_CallMath
        {
            StackNode = addFn,
            Parameters = new KismetExpression[] { L(indexPtr), new EX_IntConst { Value = 1 } },
        }));
        var jumpLoop = new EX_Jump { CodeOffset = 0 };
        block.Add(jumpLoop);
        int loopEnd = block.Count;
        var gateEq = new EX_JumpIfNot
        {
            CodeOffset = 0,
            BooleanExpression = new EX_CallMath
            {
                StackNode = eqFn,
                Parameters = new KismetExpression[] { L(countPtr), new EX_IntConst { Value = 1 } },
            },
        };
        block.Add(gateEq);

        InsertBlock(asset, fn, insertIdx, block, (insertOff, blockSize, old) =>
        {
            jumpExit.CodeOffset = insertOff + BlockOffset(asset, block, loopEnd);
            jumpSkipInc.CodeOffset = insertOff + BlockOffset(asset, block, skipInc);
            jumpLoop.CodeOffset = insertOff + BlockOffset(asset, block, loopStart);
            gateEq.CodeOffset = old[failIdx] + blockSize;
        });
    }

    // ═════════════════════════════════════════════════════════════════════
    //  Sniper's Mark
    // ═════════════════════════════════════════════════════════════════════

    private static void PatchSnipersMark(UAsset asset)
    {
        var fn = FindFn(asset, "ProcessDealtRawDamages");
        var stmts = fn.ScriptBytecode!.ToList();
        var oldStarts = StatementStarts(asset, stmts);

        int typePatches = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_Let let
                    && PartyFiveKit.FieldName(let.Value)?.StartsWith("Type_", StringComparison.Ordinal) == true
                    && let.Expression is EX_ByteConst bc)
                {
                    bc.Value = 2; // direct multiplier (×3), not additive
                    typePatches++;
                }
            });
        if (typePatches != 1)
            throw new InvalidDataException($"SnipersMark: expected 1 modifier type byte, patched {typePatches}");

        int hasBuffJump = -1;
        for (int i = 0; i < stmts.Count; i++)
            if (stmts[i] is EX_JumpIfNot jn && jn.BooleanExpression is EX_LocalVariable lv
                && FieldName(lv.Variable) == "CallFunc_HasBuffOfClass_ReturnValue")
            { hasBuffJump = i; break; }
        if (hasBuffJump < 0)
            throw new InvalidDataException("SnipersMark: target mark gate not found");
        int failIdx = Array.FindIndex(oldStarts, o => o == ((EX_JumpIfNot)stmts[hasBuffJump]).CodeOffset);
        if (failIdx < 0)
            throw new InvalidDataException("SnipersMark: fail target not found");
        int insertIdx = hasBuffJump + 1;

        var dmgClass = EnsureBlueprintClass(asset, BattleDamagesPkg, BattleDamagesClass);
        var eqFn = EnsureEngineLibFn(asset, "KismetMathLibrary", "EqualEqual_ByteByte");
        var outVar = CloneBattleDamagesOutVar(fn, "BattleDamages");
        var reasonRead = MakePropertyRead(asset, outVar, "DamageReason", dmgClass);
        var gate = new EX_JumpIfNot
        {
            CodeOffset = 0,
            BooleanExpression = new EX_CallMath
            {
                StackNode = eqFn,
                Parameters = new KismetExpression[] { reasonRead, new EX_ByteConst { Value = 3 } },
            },
        };
        var block = new List<KismetExpression> { gate };
        InsertBlock(asset, fn, insertIdx, block, (insertOff, blockSize, old) =>
        {
            gate.CodeOffset = old[failIdx] + blockSize;
        });
    }

    // ═════════════════════════════════════════════════════════════════════
    //  Echo Mark
    // ═════════════════════════════════════════════════════════════════════

    private static void PatchEchoMark(UAsset asset)
    {
        var uber = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph", StringComparison.Ordinal))
            ?? throw new InvalidDataException("EchoMark: ubergraph not found");
        var uberStartsBefore = StatementStarts(asset, uber);
        int neutered = NeuterGates(asset, uber,
            lv => PartyFiveKit.FieldName(lv.Variable) is "CallFunc_IsBuffTarget_IsTarget_1" or "CallFunc_IsBuffTarget_IsTarget_2");
        if (neutered != 2)
            throw new InvalidDataException($"EchoMark: expected 2 ubergraph gates, neutered {neutered}");
        var recv = FindFn(asset, "ProcessReceivedRawDamages");
        int rNeutered = NeuterGates(asset, recv,
            lv => PartyFiveKit.FieldName(lv.Variable) == "CallFunc_IsBuffTarget_IsTarget");
        if (rNeutered != 1)
            throw new InvalidDataException($"EchoMark: expected 1 received gate, neutered {rNeutered}");

        var fn = FindFn(asset, "ProcessDealtRawDamages");
        var stmts = fn.ScriptBytecode!.ToList();
        var oldStarts = StatementStarts(asset, stmts);

        int insertIdx = -1;
        for (int i = 0; i < stmts.Count; i++)
        {
            if (stmts[i] is EX_LetBool lb && lb.AssignmentExpression is EX_CallMath cm
                && cm.StackNode.IsImport() && ImportName(asset, cm.StackNode) == "Greater_IntInt"
                && cm.Parameters.Length == 2 && cm.Parameters[0] is EX_InstanceVariable iv
                && FieldName(iv.Variable) == "ParrySuccessCount")
            { insertIdx = i; break; }
        }
        if (insertIdx < 0)
            throw new InvalidDataException("EchoMark: count>0 gate not found");
        int parentIdx = -1;
        for (int i = 0; i < stmts.Count; i++)
        {
            bool hit = false;
            MayhemFixKit.Walk(new[] { stmts[i] }, e =>
            {
                if (!hit && e is EX_LocalFinalFunction lf && lf.StackNode.IsImport()
                    && ImportName(asset, lf.StackNode) == "ProcessDealtRawDamages")
                    hit = true;
            });
            if (hit) { parentIdx = i; break; }
        }
        if (parentIdx < 0)
            throw new InvalidDataException("EchoMark: parent call not found");

        var markedClass = EnsureBlueprintClass(asset, MarkedPkg, MarkedClass);
        var statsClass = EnsureBlueprintClass(asset, StatsPkg, StatsClass);
        var addFn = EnsureEngineLibFn(asset, "KismetMathLibrary", "Add_IntInt");
        var greaterFn = EnsureEngineLibFn(asset, "KismetMathLibrary", "Greater_IntInt");
        var notEqByteFn = EnsureEngineLibFn(asset, "KismetMathLibrary", "NotEqual_ByteByte");
        var boolAndFn = EnsureEngineLibFn(asset, "KismetMathLibrary", "BooleanAND");
        var dmgClass = EnsureBlueprintClass(asset, BattleDamagesPkg, BattleDamagesClass);
        AddLocal(asset, fn, "B03EchoTarget", MakeObjectProp(asset, statsClass));
        AddLocal(asset, fn, "B03EchoMarked", CloneBoolProp(asset, fn));
        var targetPtr = LocalPtr(asset, fn, "B03EchoTarget");
        var markedPtr = LocalPtr(asset, fn, "B03EchoMarked");

        KismetPropertyPointer? countPtr = null;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (countPtr is null && e is EX_InstanceVariable iv
                    && FieldName(iv.Variable) == "ParrySuccessCount")
                    countPtr = ClonePtr(asset, iv.Variable);
            });
        if (countPtr is null)
            throw new InvalidDataException("EchoMark: ParrySuccessCount pointer not found");

        // Post-action increment/cap: only reached after the modifier was added, so
        // the current hit is boosted by the prior streak (hit 1 = +0%, hit 2 = +1%).
        var post = new List<KismetExpression>();
        var incLet = SetInstanceInt(asset, countPtr, CallMathFn(addFn,
            InstVar(asset, countPtr), new EX_IntConst { Value = 1 }));
        var capGate = new EX_JumpIfNot
        {
            CodeOffset = 0,
            BooleanExpression = CallMathFn(greaterFn, InstVar(asset, countPtr), new EX_IntConst { Value = 100 }),
        };
        var capLet = SetInstanceInt(asset, countPtr, new EX_IntConst { Value = 100 });
        post.Add(incLet);
        post.Add(capGate);
        post.Add(capLet);
        InsertBlock(asset, fn, parentIdx, post, (insertOff, blockSize, old) =>
        {
            capGate.CodeOffset = insertOff + blockSize; // skip cap set, then parent call
        });

        var curStmts = fn.ScriptBytecode!.ToList();
        var curStarts = StatementStarts(asset, curStmts);
        int preParentIdx = parentIdx + post.Count;
        if (preParentIdx >= curStmts.Count)
            throw new InvalidDataException("EchoMark: parent index moved out of range");
        var outVar = CloneBattleDamagesOutVar(fn, "BattleDamages");
        var reasonRead = MakePropertyRead(asset, outVar, "DamageReason", dmgClass);
        var block = new List<KismetExpression>();
        var gateSrc = new EX_JumpIfNot
        {
            CodeOffset = 0,
            BooleanExpression = L(LocalPtr(asset, fn, "CallFunc_IsBuffTarget_IsTarget")),
        };
        block.Add(gateSrc);
        var attackReason = CallMathFn(boolAndFn,
            CallMathFn(notEqByteFn, reasonRead, new EX_ByteConst { Value = 2 }),
            CallMathFn(notEqByteFn, reasonRead, new EX_ByteConst { Value = 6 }));
        var gateReason = new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = attackReason };
        block.Add(gateReason);
        block.Add(new EX_Context
        {
            ObjectExpression = outVar,
            RValuePointer = EmptyPtr(),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetTargetCharacter"),
                Parameters = new KismetExpression[] { L(targetPtr) },
            },
        });
        block.Add(MakeHasBuffOfClass(asset, targetPtr, markedPtr, markedClass, statsClass));
        var gateMarked = new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = L(markedPtr) };
        block.Add(gateMarked);
        var gatePositive = new EX_JumpIfNot
        {
            CodeOffset = 0,
            BooleanExpression = CallMathFn(greaterFn, InstVar(asset, countPtr), new EX_IntConst { Value = 0 }),
        };
        block.Add(gatePositive);
        var jumpContinue = new EX_Jump { CodeOffset = 0 };
        block.Add(jumpContinue);
        int resetIdx = block.Count;
        block.Add(SetInstanceInt(asset, countPtr, new EX_IntConst { Value = 0 }));
        var resetJump = new EX_Jump { CodeOffset = 0 };
        block.Add(resetJump);
        int firstIdx = block.Count;
        block.Add(SetInstanceInt(asset, countPtr, new EX_IntConst { Value = 1 }));
        var firstJump = new EX_Jump { CodeOffset = 0 };
        block.Add(firstJump);

        InsertBlock(asset, fn, insertIdx, block, (insertOff, blockSize, old) =>
        {
            uint parentNew = old[preParentIdx] + blockSize;
            uint continueOff = old[insertIdx] + blockSize;
            gateSrc.CodeOffset = parentNew;
            gateReason.CodeOffset = parentNew;
            gateMarked.CodeOffset = insertOff + BlockOffset(asset, block, resetIdx);
            gatePositive.CodeOffset = insertOff + BlockOffset(asset, block, firstIdx);
            jumpContinue.CodeOffset = continueOff;
            resetJump.CodeOffset = parentNew;
            firstJump.CodeOffset = parentNew;
        });

        var uberStartsAfter = StatementStarts(asset, uber);
        RepointUbergraphEntries(asset, uber, uberStartsBefore, uberStartsAfter, "EchoMark");
        ValidateJumpTargets(asset, uber, "EchoMark/Evaluate");
        ValidateJumpTargets(asset, recv, "EchoMark/Received");
        ValidateJumpTargets(asset, fn, "EchoMark/Dealt");
    }

    // ═════════════════════════════════════════════════════════════════════
    //  Contagion Mark
    // ═════════════════════════════════════════════════════════════════════

    private static void PatchContagionMark(UAsset asset)
    {
        var fn = FindFn(asset, "ProcessReceivedRawDamages");
        var stmts = fn.ScriptBytecode!.ToList();
        var oldStarts = StatementStarts(asset, stmts);

        int condJump = -1;
        for (int i = 0; i < stmts.Count; i++)
            if (stmts[i] is EX_JumpIfNot jn && jn.BooleanExpression is EX_LocalVariable lv
                && FieldName(lv.Variable) == "CallFunc_BooleanAND_ReturnValue")
            { condJump = i; break; }
        if (condJump < 0)
            throw new InvalidDataException("ContagionMark: condition gate not found");
        int parentIdx = Array.FindIndex(oldStarts, o => o == ((EX_JumpIfNot)stmts[condJump]).CodeOffset);
        if (parentIdx < 0)
            throw new InvalidDataException("ContagionMark: parent target not found");

        var markedClass = EnsureBlueprintClass(asset, MarkedPkg, MarkedClass);
        var statsClass = EnsureBlueprintClass(asset, StatsPkg, StatsClass);
        var baseClass = EnsureBlueprintClass(asset, BasePkg, BaseClass);
        var dmgClass = EnsureBlueprintClass(asset, BattleDamagesPkg, BattleDamagesClass);
        var spawnFn = EnsureEngineLibFn(asset, "GameplayStatics", "SpawnObject");
        var notEqFn = EnsureEngineLibFn(asset, "KismetMathLibrary", "NotEqual_ObjectObject");
        var notEqByteFn = EnsureEngineLibFn(asset, "KismetMathLibrary", "NotEqual_ByteByte");
        var boolAndFn = EnsureEngineLibFn(asset, "KismetMathLibrary", "BooleanAND");

        var sourceLocal = LocalPtr(asset, fn, "CallFunc_GetSourceCharacter_SourceCharacter");
        var targetLocal = LocalPtr(asset, fn, "CallFunc_GetTargetCharacter_NewParam");

        // Rewrite the donor's source-has-Mark check to target(wearer)-has-Mark.
        // Only touch the HasBuffOfClass statement; stmt0 also writes the source local.
        int rewrites = 0;
        foreach (var st in stmts)
        {
            bool isMarkCheck = false;
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "HasBuffOfClass")
                    isMarkCheck = true;
            });
            if (!isMarkCheck) continue;
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_LocalVariable lv && FieldName(lv.Variable) == "CallFunc_GetSourceCharacter_SourceCharacter")
                {
                    lv.Variable = ClonePtr(asset, targetLocal);
                    rewrites++;
                }
            });
        }
        if (rewrites == 0)
            throw new InvalidDataException("ContagionMark: source local not found in mark check");

        var spawnPtr = AddLocal(asset, fn, "B03Spawn", MakeObjectProp(asset, markedClass));
        var successPtr = AddLocal(asset, fn, "B03ActivateOk", CloneBoolProp(asset, fn));
        var basePtr = AddLocal(asset, fn, "B03AttackerBase", MakeObjectProp(asset, baseClass));
        var validPtr = AddLocal(asset, fn, "B03AttackerValid", CloneBoolProp(asset, fn));
        var enemyPtr = AddLocal(asset, fn, "B03AttackerEnemy", CloneBoolProp(asset, fn));

        EX_Context? notifyTpl = null;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (notifyTpl is null && e is EX_Context c && c.ContextExpression is EX_LocalVirtualFunction vf
                    && vf.VirtualFunctionName.ToString() == "NotifyLuminaPassiveEffectBuff")
                    notifyTpl = c;
            });
        if (notifyTpl is null)
            throw new InvalidDataException("ContagionMark: notify template missing");

        var outVar = CloneBattleDamagesOutVar(fn, "BattleDamages");
        var reasonRead = MakePropertyRead(asset, outVar, "DamageReason", dmgClass);

        int insertIdx = condJump + 1;
        var block = new List<KismetExpression>();
        var gateNotSelf = new EX_JumpIfNot
        {
            CodeOffset = 0,
            BooleanExpression = CallMathFn(notEqFn, L(sourceLocal), L(targetLocal)),
        };
        block.Add(gateNotSelf);
        var gateSourceNonNull = new EX_JumpIfNot
        {
            CodeOffset = 0,
            BooleanExpression = CallMathFn(notEqFn, L(sourceLocal), new EX_NoObject()),
        };
        block.Add(gateSourceNonNull);
        // Exclude non-attack ticks (vanilla Marked's own hit test excludes reasons 2 and 6).
        var attackReason = CallMathFn(boolAndFn,
            CallMathFn(notEqByteFn, reasonRead, new EX_ByteConst { Value = 2 }),
            CallMathFn(notEqByteFn, reasonRead, new EX_ByteConst { Value = 6 }));
        var gateAttackReason = new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = attackReason };
        block.Add(gateAttackReason);
        block.Add(MakeGetCharacterBattleBase(asset, sourceLocal, basePtr, validPtr));
        var gateValid = new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = L(validPtr) };
        block.Add(gateValid);
        block.Add(MakeBoolLet(asset, enemyPtr,
            MakePropertyRead(asset, L(basePtr), "Enemy?", baseClass)));
        var gateEnemy = new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = L(enemyPtr) };
        block.Add(gateEnemy);
        block.Add(new EX_LetObj
        {
            VariableExpression = L(spawnPtr),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = spawnFn,
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = markedClass }, new EX_Self() },
            },
        });
        block.Add(new EX_Context
        {
            ObjectExpression = L(sourceLocal),
            RValuePointer = EmptyPtr(),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "ActivateBuff"),
                Parameters = new KismetExpression[]
                {
                    L(spawnPtr), new EX_ByteConst { Value = 4 }, L(targetLocal), L(successPtr),
                },
            },
        });
        var gateSuccess = new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = L(successPtr) };
        block.Add(gateSuccess);
        block.Add(MayhemFixKit.CloneKismet(notifyTpl));
        var jumpParent = new EX_Jump { CodeOffset = 0 };
        block.Add(jumpParent);

        InsertBlock(asset, fn, insertIdx, block, (insertOff, blockSize, old) =>
        {
            uint parentNew = old[parentIdx] + blockSize;
            gateNotSelf.CodeOffset = parentNew;
            gateSourceNonNull.CodeOffset = parentNew;
            gateAttackReason.CodeOffset = parentNew;
            gateValid.CodeOffset = parentNew;
            gateEnemy.CodeOffset = parentNew;
            gateSuccess.CodeOffset = parentNew;
            jumpParent.CodeOffset = parentNew;
        });
    }

    // ═════════════════════════════════════════════════════════════════════
    //  Verification
    // ═════════════════════════════════════════════════════════════════════

    public static void Verify(string modDir, Action<bool, string> check)
    {
        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset");
        var itemPath = PictosCreateKit.FindAsset(modDir, "DT_jRPG_Items.uasset");
        var defPath = PictosCreateKit.FindAsset(modDir, "DT_PictosDefinitions.uasset");
        var balPath = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset");
        check(pePath != null && itemPath != null && defPath != null && balPath != null,
            "batch03 tables staged");
        if (pePath is null || itemPath is null || defPath is null || balPath is null) return;

        var pe = JObject.Parse(new DataTableEditor(pePath).Dump());
        var items = JObject.Parse(new DataTableEditor(itemPath).Dump());
        var defs = JObject.Parse(new DataTableEditor(defPath).Dump());
        var bal = JObject.Parse(new DataTableEditor(balPath).Dump());

        foreach (var spec in Specs)
        {
            var id = spec.Id;
            check(pe[id] != null && (int?)pe[id]?["LuminaCost"] == spec.LuminaCost,
                $"{id} passive row present with cost {spec.LuminaCost}");
            check(pe[id]?["Categories"] is JArray cats && cats.Count > 0,
                $"{id} has category tags");
            check(items[id] != null, $"{id} item row present");
            check(defs[id] != null, $"{id} definition row present");
            check(PictosCreateKit.FindAsset(modDir, "DA_GearPictos_" + id + ".uasset") != null,
                $"{id} gear DA present");
            var bpPath = PictosCreateKit.FindAsset(modDir, "BP_LU_" + id + ".uasset");
            check(bpPath != null, $"{id} BP present");
            if (bpPath is null) continue;
            try
            {
                var asset = PictosCreateKit.OpenAsset(bpPath);
                check(asset.GetNameMapIndexList().Any(n => n?.Value == "BP_LU_" + id + "_C"),
                    $"{id} BP defines its own class");
                foreach (var fn in asset.Exports.OfType<FunctionExport>())
                    ValidateJumpTargets(asset, fn, id + "/" + fn.ObjectName);
                check(true, $"{id} jump targets valid");
                switch (id)
                {
                    case "MarkedForDuel1":
                    case "MarkedForDuel2":
                    case "MarkedForDuel3":
                    {
                        float pct = id switch { "MarkedForDuel1" => 0.05f, "MarkedForDuel2" => 0.10f, _ => 0.15f };
                        var key = id + "_DamageIncrease";
                        check((float?)bal[key]?["FloatValue"] == pct, $"{id} balancing row is {pct}");
                        var fn = FindFn(asset, "ProcessDealtRawDamages");
                        var stmts = fn.ScriptBytecode!.ToList();
                        var starts = StatementStarts(asset, stmts);
                        int getAll = 0, marked = 0, type3 = 0, keyRefs = 0, eqOne = 0;
                        int outFalseIdx = stmts.FindIndex(st => st is EX_LetBool lb
                            && lb.VariableExpression is EX_LocalOutVariable lov
                            && FieldName(lov.Variable) == "Out" && lb.AssignmentExpression is EX_False);
                        int addModIdx = stmts.FindIndex(st =>
                        {
                            bool h = false;
                            MayhemFixKit.Walk(new[] { st }, e =>
                            {
                                if (!h && e is EX_LocalVirtualFunction lf && lf.VirtualFunctionName.ToString() == "AddDamageModifier") h = true;
                            });
                            return h;
                        });
                        uint failOff = outFalseIdx >= 0 ? starts[outFalseIdx] : uint.MaxValue;
                        int markGateToFail = 0, countGateToFail = 0, targetMarkCheck = 0, sourceMarkCheck = 0;
                        foreach (var st in stmts)
                            MayhemFixKit.Walk(new[] { st }, e =>
                            {
                                if (e is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == "GetAllAliveEnemies") getAll++;
                                if (e is EX_CallMath cm && cm.StackNode.IsImport())
                                {
                                    var nm = ImportName(asset, cm.StackNode);
                                    if (nm == "EqualEqual_IntInt" && cm.Parameters.Length == 2
                                        && cm.Parameters[1] is EX_IntConst ic && ic.Value == 1) eqOne++;
                                    if (nm == "HasBuffOfClass") marked++;
                                }
                                if (e is EX_ObjectConst oc && oc.Value.IsImport()
                                    && ImportName(asset, oc.Value) == MarkedClass) marked++;
                                if (e is EX_Let let && PartyFiveKit.FieldName(let.Value)?.StartsWith("Type_", StringComparison.Ordinal) == true
                                    && let.Expression is EX_ByteConst bc && bc.Value == 3) type3++;
                                if (e is EX_NameConst nc && nc.Value.ToString() == key) keyRefs++;
                            });
                        for (int i = 0; i < stmts.Count; i++)
                        {
                            if (stmts[i] is EX_JumpIfNot jn)
                            {
                                if (jn.BooleanExpression is EX_LocalVariable lv
                                    && FieldName(lv.Variable) == "CallFunc_HasBuffOfClass_ReturnValue"
                                    && jn.CodeOffset == failOff) markGateToFail++;
                                if (jn.BooleanExpression is EX_CallMath cm && cm.StackNode.IsImport()
                                    && ImportName(asset, cm.StackNode) == "EqualEqual_IntInt"
                                    && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_IntConst ic && ic.Value == 1
                                    && jn.CodeOffset == failOff) countGateToFail++;
                            }
                            if (stmts[i] is EX_LetBool lb && lb.AssignmentExpression is EX_Context ctx
                                && ctx.ContextExpression is EX_LocalVirtualFunction vf
                                && vf.VirtualFunctionName.ToString() == "HasBuffOfClass")
                            {
                                bool target = false, source = false;
                                MayhemFixKit.Walk(new[] { ctx.ObjectExpression }, e =>
                                {
                                    if (e is EX_LocalVariable lv)
                                    {
                                        if (FieldName(lv.Variable) == "CallFunc_GetTargetCharacter_NewParam") target = true;
                                        if (FieldName(lv.Variable) == "CallFunc_GetSourceCharacter_SourceCharacter") source = true;
                                    }
                                });
                                if (target) targetMarkCheck++;
                                if (source) sourceMarkCheck++;
                            }
                        }
                        check(getAll == 1, $"{id} counts alive enemies once");
                        check(marked >= 2, $"{id} checks Mark on target and each enemy");
                        check(eqOne == 1, $"{id} requires exactly one Marked enemy");
                        check(type3 == 1, $"{id} uses additive damage modifier");
                        check(keyRefs == 1, $"{id} reads its own balancing key");
                        check(outFalseIdx > addModIdx && addModIdx >= 0, $"{id} fail path skips the damage modifier");
                        check(markGateToFail == 1, $"{id} target-Mark gate jumps to fail/Out=false");
                        check(countGateToFail == 1, $"{id} exactly-one gate jumps to fail/Out=false");
                        check(targetMarkCheck >= 1 && sourceMarkCheck == 0,
                            $"{id} Mark check reads the target, not the source");
                        break;
                    }
                    case "SnipersMark":
                    {
                        var key = "SnipersMark_FreeAimDamageMultiplier";
                        check((float?)bal[key]?["FloatValue"] == 3.0f, "SnipersMark balancing row is 3.0");
                        var fn = FindFn(asset, "ProcessDealtRawDamages");
                        var stmts = fn.ScriptBytecode!.ToList();
                        var starts = StatementStarts(asset, stmts);
                        int outFalseIdx = stmts.FindIndex(st => st is EX_LetBool lb
                            && lb.VariableExpression is EX_LocalOutVariable lov
                            && FieldName(lov.Variable) == "Out" && lb.AssignmentExpression is EX_False);
                        int addModIdx = stmts.FindIndex(st =>
                        {
                            bool h = false;
                            MayhemFixKit.Walk(new[] { st }, e =>
                            {
                                if (!h && e is EX_LocalVirtualFunction lf && lf.VirtualFunctionName.ToString() == "AddDamageModifier") h = true;
                            });
                            return h;
                        });
                        uint failOff = outFalseIdx >= 0 ? starts[outFalseIdx] : uint.MaxValue;
                        int freeAimGate = 0, freeAimGateToFail = 0, type2 = 0, keyRefs = 0, marked = 0;
                        int markGateToFail = 0, targetMarkCheck = 0;
                        foreach (var st in stmts)
                            MayhemFixKit.Walk(new[] { st }, e =>
                            {
                                if (e is EX_CallMath cm && cm.StackNode.IsImport()
                                    && ImportName(asset, cm.StackNode) == "EqualEqual_ByteByte"
                                    && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 3)
                                {
                                    freeAimGate++;
                                    if (cm.Parameters[0] is EX_Context rc
                                        && rc.ObjectExpression is EX_LocalOutVariable lov && FieldName(lov.Variable) == "BattleDamages"
                                        && FieldName(rc.RValuePointer) == "DamageReason"
                                        && ImportName(asset, rc.RValuePointer!.New!.ResolvedOwner) == BattleDamagesClass)
                                        freeAimGate++;
                                }
                                if (e is EX_Let let && PartyFiveKit.FieldName(let.Value)?.StartsWith("Type_", StringComparison.Ordinal) == true
                                    && let.Expression is EX_ByteConst b && b.Value == 2) type2++;
                                if (e is EX_NameConst nc && nc.Value.ToString() == key) keyRefs++;
                                if (e is EX_ObjectConst oc && oc.Value.IsImport()
                                    && ImportName(asset, oc.Value) == MarkedClass) marked++;
                            });
                        for (int i = 0; i < stmts.Count; i++)
                        {
                            if (stmts[i] is EX_JumpIfNot jn)
                            {
                                if (jn.BooleanExpression is EX_CallMath cm && cm.StackNode.IsImport()
                                    && ImportName(asset, cm.StackNode) == "EqualEqual_ByteByte"
                                    && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 3
                                    && jn.CodeOffset == failOff) freeAimGateToFail++;
                                if (jn.BooleanExpression is EX_LocalVariable lv
                                    && FieldName(lv.Variable) == "CallFunc_HasBuffOfClass_ReturnValue"
                                    && jn.CodeOffset == failOff) markGateToFail++;
                            }
                            if (stmts[i] is EX_LetBool lb && lb.AssignmentExpression is EX_Context ctx
                                && ctx.ContextExpression is EX_LocalVirtualFunction vf
                                && vf.VirtualFunctionName.ToString() == "HasBuffOfClass")
                            {
                                bool target = false;
                                MayhemFixKit.Walk(new[] { ctx.ObjectExpression }, e =>
                                {
                                    if (e is EX_LocalVariable lv && FieldName(lv.Variable) == "CallFunc_GetTargetCharacter_NewParam")
                                        target = true;
                                });
                                if (target) targetMarkCheck++;
                            }
                        }
                        check(freeAimGate == 2, "SnipersMark gates on BattleDamages.DamageReason == 3 (FreeAim)");
                        check(freeAimGateToFail == 1, "SnipersMark FreeAim gate jumps to fail/Out=false");
                        check(type2 == 1, "SnipersMark uses direct x3 multiplier");
                        check(keyRefs == 1, "SnipersMark reads its own balancing key");
                        check(marked >= 1 && targetMarkCheck >= 1, "SnipersMark checks target Mark");
                        check(outFalseIdx > addModIdx && addModIdx >= 0, "SnipersMark fail path skips the multiplier");
                        check(markGateToFail == 1, "SnipersMark target-Mark gate jumps to fail/Out=false");
                        break;
                    }
                    case "EchoMark":
                    {
                        check((float?)bal[EchoKey]?["FloatValue"] == 0.01f, "EchoMark balancing row is 0.01");
                        var fn = FindFn(asset, "ProcessDealtRawDamages");
                        var stmts = fn.ScriptBytecode!.ToList();
                        var starts = StatementStarts(asset, stmts);
                        int marked = 0, addCount = 0, cap = 0, keyRefs = 0, falseGates = 0;
                        int addIdx = -1, incIdx = -1, resetIdx = -1, firstIdx = -1, zeroCompare = 0;
                        int reason2 = 0, reason6 = 0;
                        for (int i = 0; i < stmts.Count; i++)
                        {
                            bool hasAddMod = false;
                            MayhemFixKit.Walk(new[] { stmts[i] }, e =>
                            {
                                if (e is EX_ObjectConst oc && oc.Value.IsImport()
                                    && ImportName(asset, oc.Value) == MarkedClass) marked++;
                                if (e is EX_LocalVirtualFunction lf && lf.VirtualFunctionName.ToString() == "AddDamageModifier") hasAddMod = true;
                                if (e is EX_NameConst nc && nc.Value.ToString() == EchoKey) keyRefs++;
                                if (e is EX_CallMath cm && cm.StackNode.IsImport())
                                {
                                    var nm = ImportName(asset, cm.StackNode);
                                    if (nm == "Add_IntInt" && cm.Parameters.Length == 2
                                        && cm.Parameters[0] is EX_InstanceVariable iv
                                        && FieldName(iv.Variable) == "ParrySuccessCount")
                                    {
                                        addCount++;
                                        incIdx = i;
                                    }
                                    if (nm == "Greater_IntInt" && cm.Parameters.Length == 2)
                                    {
                                        if (cm.Parameters[1] is EX_IntConst ic && ic.Value == 100) cap++;
                                        if (cm.Parameters[1] is EX_IntConst iz && iz.Value == 0) zeroCompare++;
                                    }
                                    if (nm == "NotEqual_ByteByte" && cm.Parameters.Length == 2
                                        && cm.Parameters[1] is EX_ByteConst rbc)
                                    {
                                        if (rbc.Value == 2) reason2++;
                                        if (rbc.Value == 6) reason6++;
                                    }
                                }
                            });
                            if (hasAddMod) addIdx = i;
                            if (stmts[i] is EX_Let let && FieldName(let.Value) == "ParrySuccessCount"
                                && let.Expression is EX_IntConst ic0 && ic0.Value == 0) resetIdx = i;
                            if (stmts[i] is EX_Let let1 && FieldName(let1.Value) == "ParrySuccessCount"
                                && let1.Expression is EX_IntConst ic1 && ic1.Value == 1) firstIdx = i;
                        }
                        check(marked >= 1, "EchoMark checks target Mark");
                        check(addCount == 1, "EchoMark increments streak per Marked hit");
                        check(cap == 1, "EchoMark caps streak at 100");
                        check(keyRefs == 1, "EchoMark reads its own balancing key");
                        check(zeroCompare >= 1, "EchoMark tests count > 0 before applying bonus");
                        check(addIdx >= 0 && incIdx > addIdx,
                            "EchoMark increments streak after adding modifier (first hit +0%)");
                        check(reason2 >= 1 && reason6 >= 1,
                            "EchoMark ignores non-attack damage reasons 2 and 6");
                        check(resetIdx >= 0 && firstIdx >= 0, "EchoMark has reset-to-0 and first-hit-to-1 paths");
                        if (resetIdx >= 0)
                        {
                            uint resetOff = starts[resetIdx];
                            int resetGate = 0;
                            foreach (var st in stmts)
                                if (st is EX_JumpIfNot jn && jn.BooleanExpression is EX_LocalVariable lv
                                    && FieldName(lv.Variable) == "B03EchoMarked" && jn.CodeOffset == resetOff)
                                    resetGate++;
                            check(resetGate == 1, "EchoMark unmarked-target path jumps to count = 0 reset");
                        }
                        var uber = asset.Exports.OfType<FunctionExport>()
                            .First(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph", StringComparison.Ordinal));
                        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
                            MayhemFixKit.Walk(new[] { st }, e =>
                            {
                                if (e is EX_JumpIfNot jn && jn.BooleanExpression is EX_False) falseGates++;
                            });
                        check(falseGates >= 2, "EchoMark neuters parry/turn-end reset gates");
                        break;
                    }
                    case "ContagionMark":
                    {
                        var fn = FindFn(asset, "ProcessReceivedRawDamages");
                        var stmts = fn.ScriptBytecode!.ToList();
                        var starts = StatementStarts(asset, stmts);
                        int parentIdx = -1;
                        for (int i = 0; i < stmts.Count; i++)
                        {
                            bool hit = false;
                            MayhemFixKit.Walk(new[] { stmts[i] }, e =>
                            {
                                if (!hit && e is EX_LocalFinalFunction lf && lf.StackNode.IsImport()
                                    && ImportName(asset, lf.StackNode) == "ProcessReceivedRawDamages") hit = true;
                            });
                            if (hit) { parentIdx = i; break; }
                        }
                        uint parentOff = parentIdx >= 0 ? starts[parentIdx] : uint.MaxValue;
                        int marked = 0, spawn = 0, activate = 0, notSelf = 0, notNull = 0, parent = 0;
                        int onTarget = 0, onSource = 0, enemyProp = 0, baseCalls = 0;
                        int reason2 = 0, reason6 = 0, boolAnd = 0, gateToParent = 0;
                        int activateSourceReceiver = 0, activateWearerInstigator = 0;
                        foreach (var st in stmts)
                        {
                            MayhemFixKit.Walk(new[] { st }, e =>
                            {
                                if (e is EX_ObjectConst oc && oc.Value.IsImport()
                                    && ImportName(asset, oc.Value) == MarkedClass) marked++;
                                if (e is EX_CallMath cm && cm.StackNode.IsImport())
                                {
                                    var nm = ImportName(asset, cm.StackNode);
                                    if (nm == "SpawnObject") spawn++;
                                    if (nm == "BooleanAND") boolAnd++;
                                    if (nm == "NotEqual_ObjectObject")
                                    {
                                        if (cm.Parameters.Any(p => p is EX_NoObject)) notNull++;
                                        else notSelf++;
                                    }
                                    if (nm == "NotEqual_ByteByte" && cm.Parameters.Length == 2
                                        && cm.Parameters[1] is EX_ByteConst bc)
                                    {
                                        if (bc.Value == 2) reason2++;
                                        if (bc.Value == 6) reason6++;
                                    }
                                }
                                if (e is EX_LocalVirtualFunction lv)
                                {
                                    if (lv.VirtualFunctionName.ToString() == "ActivateBuff") activate++;
                                    if (lv.VirtualFunctionName.ToString() == "GetCharacterBattleBase") baseCalls++;
                                    if (lv.VirtualFunctionName.ToString() == "HasBuffOfClass")
                                        foreach (var p in lv.Parameters)
                                            if (p is not EX_ObjectConst) onTarget++;
                                }
                                if (e is EX_InstanceVariable iv && FieldName(iv.Variable) == "Enemy?") enemyProp++;
                                if (e is EX_JumpIfNot jn && jn.CodeOffset == parentOff) gateToParent++;
                                if (e is EX_Context ctx && ctx.ContextExpression is EX_LocalVirtualFunction vf
                                    && vf.VirtualFunctionName.ToString() == "ActivateBuff"
                                    && vf.Parameters.Length == 4)
                                {
                                    if (ctx.ObjectExpression is EX_LocalVariable recv
                                        && FieldName(recv.Variable) == "CallFunc_GetSourceCharacter_SourceCharacter")
                                        activateSourceReceiver++;
                                    if (vf.Parameters[2] is EX_LocalVariable inst
                                        && FieldName(inst.Variable) == "CallFunc_GetTargetCharacter_NewParam"
                                        && vf.Parameters[1] is EX_ByteConst b4 && b4.Value == 4)
                                        activateWearerInstigator++;
                                }
                            });
                            if (st is EX_LetBool lb && lb.AssignmentExpression is EX_Context ctx
                                && ctx.ContextExpression is EX_LocalVirtualFunction vf
                                && vf.VirtualFunctionName.ToString() == "HasBuffOfClass")
                            {
                                bool targetLocal = false, sourceLocal = false;
                                MayhemFixKit.Walk(new[] { ctx.ObjectExpression }, e =>
                                {
                                    if (e is EX_LocalVariable lv)
                                    {
                                        if (FieldName(lv.Variable) == "CallFunc_GetTargetCharacter_NewParam") targetLocal = true;
                                        if (FieldName(lv.Variable) == "CallFunc_GetSourceCharacter_SourceCharacter") sourceLocal = true;
                                    }
                                });
                                if (targetLocal) onTarget++;
                                if (sourceLocal) onSource++;
                            }
                            if (st is EX_LocalFinalFunction lf && lf.StackNode.IsImport()
                                && ImportName(asset, lf.StackNode) == "ProcessReceivedRawDamages") parent++;
                        }
                        check(marked >= 1, "ContagionMark references Mark buff");
                        check(spawn == 1 && activate == 1, "ContagionMark spawns and applies Mark");
                        check(notSelf == 1 && notNull == 1, "ContagionMark excludes self and null attacker");
                        check(baseCalls >= 1 && enemyProp >= 1, "ContagionMark resolves attacker battle base and Enemy? flag");
                        check(reason2 >= 1 && reason6 >= 1 && boolAnd >= 1,
                            "ContagionMark excludes non-attack damage reasons 2 and 6");
                        check(gateToParent >= 6, "ContagionMark gates jump to parent damage call");
                        check(parent == 1, "ContagionMark chains parent damage processing");
                        check(onTarget >= 1 && onSource == 0, "ContagionMark checks wearer Mark, not attacker Mark");
                        check(activateSourceReceiver == 1 && activateWearerInstigator == 1,
                            "ContagionMark applies Mark to attacker with wearer as instigator");
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                check(false, $"{id} verification threw: {ex.Message}");
            }
        }

    }

    // ═════════════════════════════════════════════════════════════════════
    //  Bytecode / asset helpers
    // ═════════════════════════════════════════════════════════════════════

    private static string? FieldName(KismetPropertyPointer? p) =>
        p?.New?.Path is { Length: > 0 } path ? path[^1].ToString() : null;

    private static string? FieldName(Exception _) => null;

    private static FunctionExport FindFn(UAsset asset, string name) =>
        asset.Exports.OfType<FunctionExport>().FirstOrDefault(f => f.ObjectName.ToString() == name)
        ?? throw new InvalidDataException("function not found: " + name);

    private static string ImportName(UAsset asset, FPackageIndex idx) =>
        idx.IsImport() && Math.Abs(idx.Index) - 1 < asset.Imports.Count
            ? asset.Imports[Math.Abs(idx.Index) - 1].ObjectName.ToString()
            : "";

    private static KismetPropertyPointer EmptyPtr() => new(new FFieldPath());

    private static KismetPropertyPointer ClonePtr(UAsset asset, KismetPropertyPointer src)
    {
        var path = (src.New?.Path ?? Array.Empty<FName>())
            .Select(n => FName.FromString(asset, n.ToString())).ToArray();
        var owner = src.New?.ResolvedOwner ?? FPackageIndex.FromRawIndex(0);
        return new KismetPropertyPointer(new FFieldPath(path, owner));
    }

    private static EX_LocalVariable L(KismetPropertyPointer p) => new()
    {
        Variable = new KismetPropertyPointer(new FFieldPath(
            (p.New?.Path ?? Array.Empty<FName>()).ToArray(),
            p.New?.ResolvedOwner ?? FPackageIndex.FromRawIndex(0)))
    };

    private static EX_LocalVariable L(KismetPropertyPointer p, UAsset asset) =>
        new() { Variable = ClonePtr(asset, p) };

    private static KismetPropertyPointer LocalPtr(UAsset asset, FunctionExport fn, string name) =>
        new(new FFieldPath(new[] { FName.FromString(asset, name) },
            FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));

    private static EX_LocalOutVariable CloneBattleDamagesOutVar(FunctionExport fn, string name)
    {
        EX_LocalOutVariable? found = null;
        foreach (var st in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (found is null && e is EX_LocalOutVariable lov
                    && FieldName(lov.Variable) == name)
                    found = lov;
            });
        if (found is null)
            throw new InvalidDataException("BattleDamages out-variable not found");
        return (EX_LocalOutVariable)MayhemFixKit.CloneKismet(found);
    }

    private static FPackageIndex EnsurePackage(UAsset asset, string pkgPath)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ClassName.ToString() == "Package" && imp.ObjectName.ToString() == pkgPath)
                return FPackageIndex.FromImport(i);
        }
        return asset.AddImport(new Import("/Script/CoreUObject", "Package",
            FPackageIndex.FromRawIndex(0), pkgPath, false, asset));
    }

    private static FPackageIndex EnsureBlueprintClass(UAsset asset, string pkgPath, string className)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == className && imp.ClassName.ToString() == "BlueprintGeneratedClass")
                return FPackageIndex.FromImport(i);
        }
        var pkg = EnsurePackage(asset, pkgPath);
        return asset.AddImport(new Import("/Script/Engine", "BlueprintGeneratedClass", pkg, className, false, asset));
    }

    private static FPackageIndex EnsureCdo(UAsset asset, string pkgPath, string className, string classPackage)
    {
        var cdoName = "Default__" + className;
        for (int i = 0; i < asset.Imports.Count; i++)
            if (asset.Imports[i].ObjectName.ToString() == cdoName)
                return FPackageIndex.FromImport(i);
        var pkg = EnsurePackage(asset, pkgPath);
        return asset.AddImport(new Import(classPackage, className, pkg, cdoName, false, asset));
    }

    private static FPackageIndex EnsureArrayLibraryCdo(UAsset asset)
    {
        return EnsureCdo(asset, "/Script/Engine", "KismetArrayLibrary", "/Script/Engine");
    }

    private static FPackageIndex EnsureEngineLibFn(UAsset asset, string library, string fnName)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() != fnName) continue;
            if (!imp.OuterIndex.IsImport()) continue;
            if (asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1].ObjectName.ToString() == library)
                return FPackageIndex.FromImport(i);
        }
        var enginePkg = EnsurePackage(asset, "/Script/Engine");
        FPackageIndex? lib = null;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == library && imp.ClassName.ToString() == "Class"
                && imp.OuterIndex.IsImport()
                && asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1].ObjectName.ToString() == "/Script/Engine")
            { lib = FPackageIndex.FromImport(i); break; }
        }
        lib ??= asset.AddImport(new Import("/Script/CoreUObject", "Class", enginePkg, library, false, asset));
        return asset.AddImport(new Import("/Script/CoreUObject", "Object", lib, fnName, false, asset));
    }

    private static FProperty MakeIntProp(UAsset asset) => new FGenericProperty
    {
        SerializedType = FName.FromString(asset, "IntProperty"),
        ElementSize = 4,
        ArrayDim = EArrayDim.TArray,
    };

    private static FProperty MakeObjectProp(UAsset asset, FPackageIndex cls) => new FObjectProperty
    {
        SerializedType = FName.FromString(asset, "ObjectProperty"),
        ElementSize = 8,
        PropertyClass = cls,
        ArrayDim = EArrayDim.TArray,
    };

    private static FProperty MakeArrayProp(UAsset asset, FPackageIndex innerClass) => new FArrayProperty
    {
        SerializedType = FName.FromString(asset, "ArrayProperty"),
        ElementSize = 16,
        ArrayDim = EArrayDim.TArray,
        Inner = new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"),
            ElementSize = 8,
            PropertyClass = innerClass,
            ArrayDim = EArrayDim.TArray,
        },
    };

    private static FProperty CloneBoolProp(UAsset asset, FunctionExport fn)
    {
        FBoolProperty? tpl = (fn.LoadedProperties ?? Array.Empty<FProperty>())
            .OfType<FBoolProperty>().FirstOrDefault(p => (p.PropertyFlags & EPropertyFlags.CPF_Parm) == 0);
        if (tpl is null)
        {
            foreach (var f in asset.Exports.OfType<FunctionExport>())
            {
                tpl = (f.LoadedProperties ?? Array.Empty<FProperty>())
                    .OfType<FBoolProperty>().FirstOrDefault(p => (p.PropertyFlags & EPropertyFlags.CPF_Parm) == 0);
                if (tpl is not null) break;
            }
        }
        if (tpl is null)
            throw new InvalidDataException("no bool local template available");
        var clone = new FBoolProperty
        {
            SerializedType = FName.FromString(asset, "BoolProperty"),
            ElementSize = tpl.ElementSize,
            ArrayDim = EArrayDim.TArray,
            FieldSize = tpl.FieldSize,
            ByteOffset = tpl.ByteOffset,
            ByteMask = tpl.ByteMask,
            FieldMask = tpl.FieldMask,
            NativeBool = tpl.NativeBool,
            Value = tpl.Value,
            PropertyFlags = EPropertyFlags.CPF_None,
            RepIndex = 0,
        };
        return clone;
    }

    private static KismetPropertyPointer AddLocal(UAsset asset, FunctionExport fn, string name, FProperty prop)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (!props.Any(p => p.Name.ToString() == name))
        {
            prop.Name = FName.FromString(asset, name);
            prop.PropertyFlags = EPropertyFlags.CPF_None;
            prop.RepIndex = 0;
            NormalizeLocalProp(prop, asset, name);
            props.Add(prop);
            fn.LoadedProperties = props.ToArray();
        }
        return LocalPtr(asset, fn, name);
    }

    private static object ShallowClone(object o)
    {
        var m = o.GetType().GetMethod("MemberwiseClone",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        return m.Invoke(o, null)!;
    }


    private static void NormalizeLocalProp(FProperty prop, UAsset asset, string name)
    {
        prop.ArrayDim = EArrayDim.TArray;
        prop.Name = FName.FromString(asset, name);
        if (prop is FArrayProperty a && a.Inner is not null)
            NormalizeLocalProp(a.Inner, asset, name);
    }

    private static EX_Context MakePropertyRead(UAsset asset, KismetExpression objExpr, string propName, FPackageIndex owner)
    {
        var ptr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, propName) }, owner));
        return new EX_Context
        {
            ObjectExpression = objExpr,
            RValuePointer = ClonePtr(asset, ptr),
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(asset, ptr) },
        };
    }

    private static EX_Context MakeBuffComponentRead(UAsset asset, KismetPropertyPointer statsPtr, FPackageIndex statsClass)
    {
        var obj = new EX_LocalVariable { Variable = ClonePtr(asset, statsPtr) };
        return MakePropertyRead(asset, obj, "BattleBuffComponent", statsClass);
    }

    private static EX_LetObj MakeObjectPropertyReadLetObj(UAsset asset, KismetPropertyPointer fromPtr,
        KismetPropertyPointer toPtr, string propName, FPackageIndex owner)
    {
        return new EX_LetObj
        {
            VariableExpression = new EX_LocalVariable { Variable = ClonePtr(asset, toPtr) },
            AssignmentExpression = MakePropertyRead(asset, new EX_LocalVariable { Variable = ClonePtr(asset, fromPtr) }, propName, owner),
        };
    }

    private static EX_Let MakeIntLet(UAsset asset, KismetPropertyPointer dst, KismetExpression expr) =>
        new()
        {
            Value = ClonePtr(asset, dst),
            Variable = new EX_LocalVariable { Variable = ClonePtr(asset, dst) },
            Expression = expr,
        };

    private static EX_LetBool MakeBoolLet(UAsset asset, KismetPropertyPointer dst, KismetExpression expr) =>
        new()
        {
            VariableExpression = new EX_LocalVariable { Variable = ClonePtr(asset, dst) },
            AssignmentExpression = expr,
        };

    private static EX_Context MakeGetAllAliveEnemies(UAsset asset, FPackageIndex helperCdo, KismetPropertyPointer enemiesPtr) =>
        new()
        {
            ObjectExpression = new EX_ObjectConst { Value = helperCdo },
            RValuePointer = EmptyPtr(),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetAllAliveEnemies"),
                Parameters = new KismetExpression[]
                {
                    new EX_Self(),
                    new EX_LocalVariable { Variable = ClonePtr(asset, enemiesPtr) },
                },
            },
        };

    private static EX_Let MakeArrayLength(UAsset asset, FPackageIndex arrayCdo, FPackageIndex arrayLenFn,
        KismetPropertyPointer arrayPtr, KismetPropertyPointer lenPtr) =>
        new()
        {
            Value = ClonePtr(asset, lenPtr),
            Variable = new EX_LocalVariable { Variable = ClonePtr(asset, lenPtr) },
            Expression = new EX_Context
            {
                ObjectExpression = new EX_ObjectConst { Value = arrayCdo },
                RValuePointer = ClonePtr(asset, lenPtr),
                ContextExpression = new EX_FinalFunction
                {
                    StackNode = arrayLenFn,
                    Parameters = new KismetExpression[]
                    {
                        new EX_LocalVariable { Variable = ClonePtr(asset, arrayPtr) },
                    },
                },
            },
        };

    private static EX_LetBool MakeHasBuffOfClass(UAsset asset, KismetPropertyPointer statsPtr,
        KismetPropertyPointer resultBoolPtr, FPackageIndex buffClass, FPackageIndex statsClass)
    {
        return new EX_LetBool
        {
            VariableExpression = new EX_LocalVariable { Variable = ClonePtr(asset, resultBoolPtr) },
            AssignmentExpression = new EX_Context
            {
                ObjectExpression = MakeBuffComponentRead(asset, statsPtr, statsClass),
                RValuePointer = ClonePtr(asset, resultBoolPtr),
                ContextExpression = new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = FName.FromString(asset, "HasBuffOfClass"),
                    Parameters = new KismetExpression[] { new EX_ObjectConst { Value = buffClass } },
                },
            },
        };
    }

    private static KismetPropertyPointer? FindInstancePtr(UAsset asset, FunctionExport fn, string field)
    {
        KismetPropertyPointer? found = null;
        foreach (var st in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (found is null && e is EX_InstanceVariable iv && FieldName(iv.Variable) == field)
                    found = ClonePtr(asset, iv.Variable);
            });
        return found;
    }

    private static EX_InstanceVariable InstVar(UAsset asset, KismetPropertyPointer ptr) =>
        new() { Variable = ClonePtr(asset, ptr) };

    private static EX_Let SetInstanceInt(UAsset asset, KismetPropertyPointer ptr, KismetExpression value) =>
        new()
        {
            Value = ClonePtr(asset, ptr),
            Variable = InstVar(asset, ptr),
            Expression = value,
        };

    private static EX_CallMath CallMathFn(FPackageIndex fn, params KismetExpression[] args) =>
        new() { StackNode = fn, Parameters = args };

    private static EX_Context MakeGetCharacterBattleBase(UAsset asset, KismetPropertyPointer statsPtr,
        KismetPropertyPointer basePtr, KismetPropertyPointer validPtr) =>
        new()
        {
            ObjectExpression = L(statsPtr),
            RValuePointer = EmptyPtr(),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetCharacterBattleBase"),
                Parameters = new KismetExpression[] { L(basePtr), L(validPtr) },
            },
        };

    /// <summary>Decimal-place selector (1,10,...,1e9) for an enemy BattleSpotIndex.</summary>
    private static KismetExpression MakeSelectPow10(FPackageIndex eqIntFn, FPackageIndex selectIntFn,
        KismetPropertyPointer indexPtr)
    {
        KismetExpression acc = new EX_IntConst { Value = 0 };
        int[] pow = { 1, 10, 100, 1000, 10000, 100000, 1000000, 10000000, 100000000, 1000000000 };
        for (int i = 9; i >= 0; i--)
        {
            var cond = new EX_CallMath
            {
                StackNode = eqIntFn,
                Parameters = new KismetExpression[] { L(indexPtr), new EX_IntConst { Value = i } },
            };
            acc = new EX_CallMath
            {
                StackNode = selectIntFn,
                Parameters = new KismetExpression[] { new EX_IntConst { Value = pow[i] }, acc, cond },
            };
        }
        return acc;
    }

    private static uint[] StatementStarts(UAsset asset, IReadOnlyList<KismetExpression> stmts)
    {
        var list = new uint[stmts.Count];
        uint pos = 0;
        for (int i = 0; i < stmts.Count; i++)
        {
            list[i] = pos;
            pos += (uint)stmts[i].GetSize(asset);
        }
        return list;
    }

    private static uint BlockOffset(UAsset asset, IReadOnlyList<KismetExpression> block, int idx)
    {
        uint o = 0;
        for (int i = 0; i < idx; i++) o += (uint)block[i].GetSize(asset);
        return o;
    }

    private static void InsertBlock(UAsset asset, FunctionExport fn, int index,
        List<KismetExpression> block, Action<uint, uint, uint[]> resolve)
    {
        var stmts = fn.ScriptBytecode!.ToList();
        var oldStarts = StatementStarts(asset, stmts);
        uint insertOff = index < oldStarts.Length
            ? oldStarts[index]
            : (uint)stmts.Sum(s => (long)s.GetSize(asset));
        uint blockSize = (uint)block.Sum(s => (long)s.GetSize(asset));
        resolve(insertOff, blockSize, oldStarts);
        // block sizes are fixed (jumps are fixed-width), so resolve before shifting
        if (blockSize > 0)
            ShiftOffsetsAtOrAfter(asset, fn, insertOff, blockSize);
        stmts.InsertRange(index, block);
        fn.ScriptBytecode = stmts.ToArray();
        MayhemFixKit.RecalcContextSkips(asset, fn);
        ValidateJumpTargets(asset, fn, fn.ObjectName.ToString());
    }

    private static void ShiftOffsetsAtOrAfter(UAsset asset, FunctionExport fn, uint point, uint delta)
    {
        if (delta == 0) return;
        uint pos = 0;
        foreach (var st in fn.ScriptBytecode!)
            st.Visit(asset, ref pos, (e, _) =>
            {
                switch (e)
                {
                    case EX_Jump j when j.CodeOffset >= point: j.CodeOffset += delta; break;
                    case EX_JumpIfNot jn when jn.CodeOffset >= point: jn.CodeOffset += delta; break;
                    case EX_PushExecutionFlow pf when pf.PushingAddress >= point: pf.PushingAddress += delta; break;
                    case EX_SwitchValue sv:
                        if (sv.EndGotoOffset >= point) sv.EndGotoOffset += delta;
                        for (int i = 0; i < sv.Cases.Length; i++)
                            if (sv.Cases[i].NextOffset >= point) sv.Cases[i].NextOffset += delta;
                        break;
                }
            });
    }

    private static int NeuterGates(UAsset asset, FunctionExport fn, Func<EX_LocalVariable, bool> match)
    {
        int n = 0;
        var stmts = fn.ScriptBytecode!;
        for (int i = 0; i < stmts.Length; i++)
        {
            if (stmts[i] is not EX_JumpIfNot jn || jn.BooleanExpression is not EX_LocalVariable lv) continue;
            if (!match(lv)) continue;
            uint start = 0;
            for (int j = 0; j < i; j++) start += (uint)stmts[j].GetSize(asset);
            uint oldSize = (uint)stmts[i].GetSize(asset);
            jn.BooleanExpression = new EX_False();
            uint newSize = (uint)stmts[i].GetSize(asset);
            if (newSize < oldSize)
                LuneSkillsKit.ShiftAbsoluteSigned(asset, fn, start + newSize, oldSize - newSize);
            else if (newSize > oldSize)
                ShiftOffsetsAtOrAfter(asset, fn, start + oldSize, newSize - oldSize);
            n++;
        }
        return n;
    }

    private static void ValidateJumpTargets(UAsset asset, FunctionExport fn, string tag)
    {
        var starts = new HashSet<uint>();
        uint pos = 0;
        foreach (var st in fn.ScriptBytecode!)
        {
            starts.Add(pos);
            pos += (uint)st.GetSize(asset);
        }
        var bad = new List<string>();
        uint p = 0;
        foreach (var st in fn.ScriptBytecode!)
            st.Visit(asset, ref p, (e, _) =>
            {
                switch (e)
                {
                    case EX_Jump j when !starts.Contains(j.CodeOffset): bad.Add($"Jump->{j.CodeOffset}"); break;
                    case EX_JumpIfNot jn when !starts.Contains(jn.CodeOffset): bad.Add($"JumpIfNot->{jn.CodeOffset}"); break;
                    case EX_PushExecutionFlow pf when !starts.Contains(pf.PushingAddress): bad.Add($"PushFlow->{pf.PushingAddress}"); break;
                    case EX_SwitchValue sv:
                        if (!starts.Contains(sv.EndGotoOffset)) bad.Add($"SwitchEnd->{sv.EndGotoOffset}");
                        if (sv.Cases != null)
                            for (int i = 0; i < sv.Cases.Length; i++)
                                if (!starts.Contains(sv.Cases[i].NextOffset)) bad.Add($"SwitchCase->{sv.Cases[i].NextOffset}");
                        break;
                }
            });
        if (bad.Count > 0)
            throw new InvalidDataException($"{tag} has {bad.Count} dangling jump target(s): {string.Join(", ", bad)}");
    }

    private static void RepointUbergraphEntries(UAsset asset, FunctionExport uber,
        List<uint> before, List<uint> after, string tag)
    {
        var map = new Dictionary<uint, uint>();
        for (int i = 0; i < before.Count && i < after.Count; i++) map[before[i]] = after[i];
        var startsAfter = new HashSet<uint>(after);
        int repointed = 0;
        foreach (var f in asset.Exports.OfType<FunctionExport>())
        {
            if (ReferenceEquals(f, uber)) continue;
            foreach (var st in f.ScriptBytecode ?? Array.Empty<KismetExpression>())
                MayhemFixKit.Walk(new[] { st }, e =>
                {
                    if (e is not EX_FinalFunction ff || ff.StackNode.IsImport()) return;
                    if (Math.Abs(ff.StackNode.Index) - 1 != asset.Exports.IndexOf(uber)) return;
                    for (int i = 0; i < ff.Parameters.Length; i++)
                        if (ff.Parameters[i] is EX_IntConst ic)
                        {
                            if (map.TryGetValue((uint)ic.Value, out var neu)) { ic.Value = (int)neu; repointed++; }
                            if (!startsAfter.Contains((uint)ic.Value))
                                throw new InvalidDataException(
                                    $"{tag}: ubergraph entry {ic.Value} is not a statement start");
                        }
                });
        }
        Console.WriteLine($"[{tag}] ubergraph entry offsets repointed: {repointed}");
    }

    private static List<uint> StatementStarts(UAsset asset, FunctionExport fn) =>
        StatementStarts(asset, fn.ScriptBytecode!).ToList();
}
