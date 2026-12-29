#nullable disable
using System.Collections.Generic;
using System.Linq;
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

// "Implement health group merging": the game never finished this. Move every member of the
// other group into this one and keep the total current health unchanged.
[HarmonyPatch(typeof(PlaceableHealth), "GroupWith")]
internal static class HealthGroupMergePatch
{
    private static readonly AccessTools.FieldRef<PlaceableHealth, PlaceableHealthGroup> Group =
        AccessTools.FieldRefAccess<PlaceableHealth, PlaceableHealthGroup>("_healthGroup");

    private static void Prefix(PlaceableHealth __instance, PlaceableHealth other)
    {
        if (other == null
            || !__instance.IsHealthGroupingAllowedInCurrentState
            || !other.IsHealthGroupingAllowedInCurrentState)
        {
            return;
        }

        PlaceableHealthGroup target = Group(__instance);
        PlaceableHealthGroup source = Group(other);
        if (target == null || source == null || target == source)
        {
            return;
        }

        List<PlaceableHealth> members = Object.FindObjectsOfType<Placeable>(true)
            .Select(placeable => placeable.Health)
            .Where(health => health != null && Group(health) == source)
            .ToList();

        float totalHealth = target.CurrentHealth + source.CurrentHealth;
        var remove = AccessTools.Method(typeof(PlaceableHealth), "RemoveFromHealthGroup");

        foreach (PlaceableHealth member in members)
        {
            remove.Invoke(member, new object[] { true });
            target.Add(member);
            Group(member) = target;
        }

        target.RegisterHealthEvent(new HealthEvent(totalHealth - target.CurrentHealth, null, false));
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
