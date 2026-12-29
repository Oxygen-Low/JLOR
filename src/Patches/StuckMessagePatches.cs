using System;
using HarmonyLib;
using LoG.LBY.Game;

namespace JLOR.Patches
{
    // A view change hides a visible message (its manager then stops tracking it)
    // and re-shows it afterwards, so it never times out and stays on screen.
    // A message that was visible when its view got suppressed must not come back.
    public static class StuckMessagePatches
    {
        // UIContainerState: None = 0, QueuedShow = 1, Show = 2, QueuedHide = 3, Hide = 4
        private const int None = 0;
        private const int Show = 2;

        public static void ApplyPatches(Harmony harmony)
        {
            try
            {
                var method = AccessTools.Method(typeof(UIContainerUIController), "ParentViewSuppress");
                if (method == null || AccessTools.Field(typeof(UIContainerUIController), "_uiContainerState") == null)
                {
                    Plugin.LogWarning("UIContainerUIController.ParentViewSuppress not found.");
                    return;
                }

                harmony.Patch(method,
                    prefix: new HarmonyMethod(typeof(StuckMessagePatches), nameof(ParentViewSuppress_Prefix)),
                    postfix: new HarmonyMethod(typeof(StuckMessagePatches), nameof(ParentViewSuppress_Postfix)));
                Plugin.LogInfo("Successfully patched UIContainerUIController.ParentViewSuppress");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to apply stuck message patch: {ex}");
            }
        }

        private static AccessTools.FieldRef<object, int>? _stateRef;

        private static ref int State(UIContainerUIController controller)
        {
            _stateRef ??= AccessTools.FieldRefAccess<object, int>(
                AccessTools.Field(typeof(UIContainerUIController), "_uiContainerState"));
            return ref _stateRef(controller);
        }

        private static void ParentViewSuppress_Prefix(UIContainerUIController __instance, out bool __state)
        {
            __state = __instance is ActionReinforcementMessageWidget && State(__instance) == Show;
        }

        private static void ParentViewSuppress_Postfix(UIContainerUIController __instance, bool __state)
        {
            if (__state)
            {
                State(__instance) = None;
            }
        }
    }
}
