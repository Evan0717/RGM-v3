using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Exiled.API.Features;
using Exiled.Events.Features;
using HarmonyLib;
using LightContainmentZoneDecontamination;

namespace RGM.Patches;

/// <summary>
/// SCP:SL 15.0 Public-Beta-2에서 DecontaminationController.UpdateCountdown의 IL 구조가 변경됨에 따라
/// Exiled.Events v10.0.0-beta1의 FixDecontaminationSpam 트랜스파일러가 잘못된 IL(stfld)을 생성하는 오류를 방지합니다.
/// </summary>
public static class ExiledDecontaminationPatchFix
{
    private const string FixPatchTypeName = "Exiled.Events.Patches.Fixes.FixDecontaminationSpam";

    /// <summary>
    /// Exiled.Events.OnEnabled()가 Patcher.PatchAll()을 호출하기 전(플러그인 생성 시점)에 실행해야 합니다.
    /// </summary>
    public static void Apply()
    {
        try
        {
            Type fixPatchType = typeof(Patcher).Assembly.GetType(FixPatchTypeName);
            if (fixPatchType == null)
                return;

            MethodInfo updateCountdown = AccessTools.Method(
                typeof(DecontaminationController),
                nameof(DecontaminationController.UpdateCountdown));
            if (updateCountdown == null)
                return;

            // 구버전(Public-Beta-1 등)처럼 FixDecontaminationSpam이 기대하는 앞부분 5개 IL이 그대로라면
            // 기존 Exiled 패치가 정상 동작하므로 건드리지 않습니다.
            if (MatchesLegacyUpdateCountdownPrologue(updateCountdown))
                return;

            if (Patcher.UnpatchedTypes.Remove(fixPatchType))
            {
                Log.Info("[ExiledDecontaminationPatchFix] Skipped incompatible Exiled.Events FixDecontaminationSpam patch.");
            }
        }
        catch (Exception e)
        {
            Log.Error($"[ExiledDecontaminationPatchFix] Failed to skip FixDecontaminationSpam patch: {e}");
        }
    }

    private static bool MatchesLegacyUpdateCountdownPrologue(MethodBase updateCountdown)
    {
        List<CodeInstruction> instructions = PatchProcessor.GetOriginalInstructions(updateCountdown);
        if (instructions is not { Count: >= 5 })
            return false;

        MethodInfo overrideGetter = AccessTools.PropertyGetter(
            typeof(DecontaminationController),
            nameof(DecontaminationController.DecontaminationOverride));

        return instructions[0].opcode == OpCodes.Ldarg_0
            && instructions[1].opcode == OpCodes.Call
            && Equals(instructions[1].operand, overrideGetter)
            && instructions[2].opcode == OpCodes.Ldc_I4_1
            && (instructions[3].opcode == OpCodes.Bne_Un_S || instructions[3].opcode == OpCodes.Bne_Un)
            && instructions[4].opcode == OpCodes.Ret;
    }
}
