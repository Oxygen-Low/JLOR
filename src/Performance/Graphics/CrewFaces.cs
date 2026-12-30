using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using JLOR.Performance;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches;

internal static class CrewFaces
{
    internal static void Install(Harmony harmony)
    {
        if (PerformanceSettings.OptimizeFaces)
        {
            foreach (string method in new[] { "UpdateEyes", "UpdateFace", "UpdateMouth" })
            {
                try
                {
                    harmony.Patch(AccessTools.DeclaredMethod(typeof(CharacterFaceRig), method),
                        transpiler: new HarmonyMethod(typeof(CrewFaces), nameof(OptimizeUpdates)));
                }
                catch (Exception ex) { Plugin.LogWarning($"Could not optimize {method}: {ex.Message}"); }
            }
        }
        if (!PerformanceSettings.ReduceDistantAnimations) return;
        try
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(CharacterFaceRig), nameof(CharacterFaceRig.OnUpdate)),
                prefix: new HarmonyMethod(typeof(CrewFaces), nameof(ShouldUpdate)));
        }
        catch (Exception ex) { Plugin.LogWarning($"Could not reduce distant face updates: {ex.Message}"); }
    }

    private static IEnumerable<CodeInstruction> OptimizeUpdates(IEnumerable<CodeInstruction> instructions,
        MethodBase __originalMethod)
    {
        var code = new List<CodeInstruction>(instructions);
        // GetMaterialCount is the same native accessor Unity uses to size the list in
        // GetSharedMaterials. No managed arrays or stale counts after outfit changes.
        var count = AccessTools.DeclaredMethod(typeof(Renderer), "GetMaterialCount", Type.EmptyTypes);
        var getter = AccessTools.PropertyGetter(typeof(Renderer), nameof(Renderer.sharedMaterials));
        int index = code.FindIndex(i => i.Calls(getter));
        if (count != null && !count.IsStatic && count.ReturnType == typeof(int) &&
            index >= 0 && index + 2 < code.Count &&
            code[index + 1].opcode == OpCodes.Ldlen && code[index + 2].opcode == OpCodes.Conv_I4)
        {
            code[index].opcode = OpCodes.Call;
            code[index].operand = count;
            code[index + 1].opcode = OpCodes.Nop;
            code[index + 2].opcode = OpCodes.Nop;
        }
        else Plugin.LogWarning($"Skipping unrecognized material check in {__originalMethod.Name}.");

        if (__originalMethod.Name == "UpdateEyes")
        {
            // Copy the local used to write the left pupil to the shader. The game
            // currently saves the right pupil in both caches, dirtying asymmetric poses.
            var leftId = AccessTools.Field(typeof(CharacterFaceRig), "_eyeTransformVectorL_ID");
            var left = AccessTools.Field(typeof(CharacterFaceRig), "_eyeTransformVectorL");
            int write = code.FindIndex(i => i.LoadsField(leftId));
            int cache = code.FindIndex(i => i.StoresField(left));
            if (write >= 0 && cache > write + 2 && LoadsLocal(code[write + 1].opcode) &&
                code[write + 2].operand is MethodInfo setter && setter.Name == nameof(MaterialPropertyBlock.SetVector) &&
                setter.DeclaringType == typeof(MaterialPropertyBlock) && LoadsLocal(code[cache - 1].opcode))
            {
                code[cache - 1].opcode = code[write + 1].opcode;
                code[cache - 1].operand = code[write + 1].operand;
            }
            else Plugin.LogWarning("Skipping unrecognized left eye cache.");
        }
        return code;
    }

    // Harmony's IsLdloc has a LocalBuilder argument even when omitted. That
    // would add a reference to ILGeneration.dll, absent from the game runtime.
    private static bool LoadsLocal(OpCode code) =>
        code == OpCodes.Ldloc || code == OpCodes.Ldloc_S || code == OpCodes.Ldloc_0 ||
        code == OpCodes.Ldloc_1 || code == OpCodes.Ldloc_2 || code == OpCodes.Ldloc_3;

    private static int _frame = -1;
    private static Vector3 _origin, _forward;
    private static float _distance;
    private static CharacterRig? _selected;

    internal static void PrepareFrame(ManagementModeHudUIController? hud)
    {
        _frame = -1;
        _selected = null;
        if (hud == null || !hud.IsVisible || hud.Suppressed) return;
        var camera = Camera.main;
        if (camera == null || !camera.isActiveAndEnabled || camera.pixelHeight <= 0) return;

        // Only thin facial expressions when a standing crew member projects to
        // less than ~72 pixels. All body animation, IK and gameplay still run.
        float pixelsAtUnitDepth = CharacterRig.DEFAULT_HEAD_HEIGHT * camera.pixelHeight *
                                  Mathf.Abs(camera.projectionMatrix.m11) * 0.5f;
        if (pixelsAtUnitDepth <= 0) return;
        if (camera.orthographic && pixelsAtUnitDepth >= 72f) return;
        _distance = camera.orthographic ? 0 : pixelsAtUnitDepth / 72f;
        var transform = camera.transform;
        _origin = transform.position;
        _forward = transform.forward;
        _selected = hud.CharacterProfilePanelUIController?.SelectedCharacter?.CharacterRig;
        _frame = Time.frameCount;
    }

    private static bool ShouldUpdate(CharacterFaceRig __instance)
    {
        if (_frame != Time.frameCount || ((_frame + (__instance.GetInstanceID() >> 1)) & 3) == 0) return true;
        var rig = __instance.CharacterRig;
        // BoothRig disables its CharacterRig and drives portraits manually.
        if (rig == null || !rig.isActiveAndEnabled || rig == _selected ||
            (rig.ActiveTimelineSequencer != null && rig.ActiveTimelineSequencer.PlayingSequence)) return true;
        return Vector3.Dot(rig.transform.position - _origin, _forward) <= _distance;
    }
}
