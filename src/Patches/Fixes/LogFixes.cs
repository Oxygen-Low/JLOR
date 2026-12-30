#nullable disable
using System.Collections.Generic;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches.Fixes;

// NullReferenceException: room-bound tech requirement refreshed while no build-mode room is targeted.
[HarmonyPatch(typeof(TechGroupConfigTechRequirementNotificationController), "UpdateTechRequirements")]
internal static class TechRequirementNoRoomPatch
{
    private static bool Prefix(TechGroupConfig ____techGroupData, BuildModeManager ____buildModeManager,
        ref bool techRequirementsFulfilled, ref PlaceableConfig techRequirement)
    {
        if (____techGroupData == null
            || ____techGroupData.TechRequirement.IsGlobalRequirement
            || ____buildModeManager.TargetRoomData != null)
        {
            return true;
        }

        techRequirementsFulfilled = true;
        techRequirement = null;
        return false;
    }
}

// The two VFX controllers log "missing anim state" even after they found and set the state.
[HarmonyPatch(typeof(SpacecraftBayVFXController), "SetAnimationState")]
internal static class SpacecraftBayWarningPatch
{
    private static bool Prefix(MissionStateType missionStateType, Animator ____animator,
        List<SpacecraftBayVFXController.MissionStateAnimatorParameter> ____missionStateTriggers)
    {
        var match = ____missionStateTriggers.Find(t => t.MissionStateType == missionStateType);
        if (match == null)
        {
            return true;
        }

        ____animator.SetTrigger(match.Parameter.ParameterHash);
        return false;
    }
}

[HarmonyPatch(typeof(HangarBayVFXController), "SetAnimationState")]
internal static class HangarBayWarningPatch
{
    private static bool Prefix(Animator animator, MissionStateType missionStateType,
        List<SpacecraftBayVFXController.MissionStateAnimatorParameter> animatorParametersList)
    {
        var match = animatorParametersList.Find(t => t.MissionStateType == missionStateType);
        if (match == null)
        {
            return true;
        }

        animator.SetTrigger(match.Parameter.ParameterHash);
        return false;
    }
}
