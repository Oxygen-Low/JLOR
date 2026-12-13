using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace JLOR.Patches
{
    public static class StatusVFXPatches
    {
        private static readonly FieldInfo? _prefabRefField = AccessTools.Field(typeof(SpawnCharacterVFXTaskModule), "_prefabToSpawnReference");
        private static readonly FieldInfo? _offsetField = AccessTools.Field(typeof(SpawnCharacterVFXTaskModule), "_offset");
        private static readonly FieldInfo? _scaleField = AccessTools.Field(typeof(SpawnCharacterVFXTaskModule), "_scale");
        private static readonly FieldInfo? _boneField = AccessTools.Field(typeof(SpawnCharacterVFXTaskModule), "_boneToFollow");
        private static readonly FieldInfo? _characterHandleField = AccessTools.Field(typeof(CharacterTags), "_characterHandle");

        private static readonly Dictionary<CharacterHandle, HashSet<VFXPoolableObject>> _trackedVfxByCharacter = new();
        private static readonly object _lock = new();

        public static void ApplyPatches(Harmony harmony)
        {
            try
            {
                // 1. Patch SpawnCharacterVFXTaskModule.EnterState to fix singleton overwrite & ensure safe per-character tracking
                var enterStateMethod = AccessTools.Method(
                    typeof(SpawnCharacterVFXTaskModule),
                    nameof(SpawnCharacterVFXTaskModule.EnterState),
                    new[] { typeof(TaskModuleContext), typeof(CancellationToken) }
                );

                if (enterStateMethod != null)
                {
                    harmony.Patch(enterStateMethod, prefix: new HarmonyMethod(typeof(StatusVFXPatches), nameof(EnterState_Prefix)));
                    Plugin.LogInfo("Successfully patched SpawnCharacterVFXTaskModule.EnterState");
                }
                else
                {
                    Plugin.LogWarning("SpawnCharacterVFXTaskModule.EnterState method not found.");
                }

                // 2. Postfix CharacterTags.RemoveTag to clean up any lingering hygiene VFX when tag is removed
                var removeTagMethod = AccessTools.Method(
                    typeof(CharacterTags),
                    nameof(CharacterTags.RemoveTag),
                    new[] { typeof(CharacterTagConfig), typeof(bool) }
                );

                if (removeTagMethod != null)
                {
                    harmony.Patch(removeTagMethod, postfix: new HarmonyMethod(typeof(StatusVFXPatches), nameof(RemoveTag_Postfix)));
                    Plugin.LogInfo("Successfully patched CharacterTags.RemoveTag");
                }
                else
                {
                    Plugin.LogWarning("CharacterTags.RemoveTag method not found.");
                }

                // 3. Postfix CharacterTags.OnPostDeserialize to clean up stuck hygiene VFX from previous save games
                var postDeserializeMethod = AccessTools.Method(
                    typeof(CharacterTags),
                    nameof(CharacterTags.OnPostDeserialize)
                );

                if (postDeserializeMethod != null)
                {
                    harmony.Patch(postDeserializeMethod, postfix: new HarmonyMethod(typeof(StatusVFXPatches), nameof(OnPostDeserialize_Postfix)));
                    Plugin.LogInfo("Successfully patched CharacterTags.OnPostDeserialize");
                }
                else
                {
                    Plugin.LogWarning("CharacterTags.OnPostDeserialize method not found.");
                }

                // 4. Transpile CharacterProp.Unequip to fix game bug: RemoveTag instead of AddTag
                var unequipMethod = AccessTools.Method(
                    typeof(CharacterProp),
                    nameof(CharacterProp.Unequip),
                    new[] { typeof(bool) }
                );

                if (unequipMethod != null)
                {
                    harmony.Patch(unequipMethod, transpiler: new HarmonyMethod(typeof(StatusVFXPatches), nameof(Unequip_Transpiler)));
                    Plugin.LogInfo("Successfully patched CharacterProp.Unequip");
                }
                else
                {
                    Plugin.LogWarning("CharacterProp.Unequip method not found.");
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to apply Status VFX patches: {ex}");
            }
        }

        public static bool EnterState_Prefix(
            SpawnCharacterVFXTaskModule __instance,
            TaskModuleContext context,
            CancellationToken cancellationToken,
            ref UniTask __result)
        {
            __result = SafeEnterState(__instance, context, cancellationToken);
            return false;
        }

        private static async UniTask SafeEnterState(
            SpawnCharacterVFXTaskModule module,
            TaskModuleContext context,
            CancellationToken cancellationToken)
        {
            CharacterHandle? character = context.Character;
            if (character == null)
            {
                return;
            }

            AssetReference? prefabRef = _prefabRefField?.GetValue(module) as AssetReference;
            if (prefabRef == null || string.IsNullOrEmpty(prefabRef.AssetGUID))
            {
                Plugin.LogWarning("SpawnCharacterVFXTaskModule: _prefabToSpawnReference is null or empty.");
                return;
            }

            Vector3 offset = _offsetField != null ? (Vector3)_offsetField.GetValue(module) : Vector3.zero;
            Vector3 scale = _scaleField != null ? (Vector3)_scaleField.GetValue(module) : Vector3.one;
            CharacterBone boneToFollow = _boneField != null ? (CharacterBone)_boneField.GetValue(module) : CharacterBone.Unassigned;

            GameObject? gameObject = null;
            try
            {
                gameObject = await prefabRef.LoadAssetAsyncWithLogging<GameObject>($"{module.GetType().FullName}.{prefabRef}");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"SpawnCharacterVFXTaskModule: Failed to load asset reference {prefabRef.AssetGUID}: {ex}");
                return;
            }

            if (gameObject == null || character == null || character.CharacterRig == null || character.CharacterRig.Skeleton == null)
            {
                return;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            VFXPoolableObject component = gameObject.GetComponent<VFXPoolableObject>();
            if (component == null)
            {
                Plugin.LogWarning($"SpawnCharacterVFXTaskModule: Loaded GameObject {gameObject.name} does not have VFXPoolableObject component.");
                return;
            }

            Transform boneTransform = character.CharacterRig.Skeleton.GetBone(boneToFollow);
            if (boneTransform == null)
            {
                Plugin.LogWarning($"SpawnCharacterVFXTaskModule: Couldn't find Character Bone {boneToFollow} under character {character.CharacterName}");
                return;
            }

            VFXPoolableObject spawned = component.Spawn(0f, playOnSpawn: true, character.Visibility, boneTransform, matchParentTransform: false);
            if (spawned == null)
            {
                Plugin.LogWarning("SpawnCharacterVFXTaskModule: Couldn't spawn VFX - PooledObjectManager returned null");
                return;
            }

            Transform spawnedTransform = spawned.transform;
            spawnedTransform.localRotation = Quaternion.identity;
            spawnedTransform.localPosition = offset;
            spawnedTransform.localScale = scale;

            TrackSpawnedVFX(character, spawned);

            VFXFireObject? fireVFX = spawned as VFXFireObject;
            if (fireVFX != null && character.OxygenTracker != null)
            {
                character.OxygenTracker.OnOxygenLevelChanged += fireVFX.UpdateOxygenLevel;
                fireVFX.UpdateOxygenLevel(character.OxygenTracker.OxygenLevel, instant: true);
            }

            try
            {
                await UniTask.WaitUntilCanceled(cancellationToken).SuppressCancellationThrow();
            }
            catch (OperationCanceledException)
            {
                // Expected when task is cancelled
            }
            catch (Exception ex)
            {
                Plugin.LogError($"SpawnCharacterVFXTaskModule: Error awaiting cancellation: {ex}");
            }
            finally
            {
                if (fireVFX != null && character.OxygenTracker != null)
                {
                    character.OxygenTracker.OnOxygenLevelChanged -= fireVFX.UpdateOxygenLevel;
                }

                if (spawned != null)
                {
                    UntrackSpawnedVFX(character, spawned);
                    CleanUpVFX(spawned);
                }
            }
        }

        public static void RemoveTag_Postfix(CharacterTags __instance, CharacterTagConfig tagConfig)
        {
            try
            {
                if (tagConfig == null) return;
                string name = tagConfig.name ?? "";
                if (IsUnhygienicName(name))
                {
                    CharacterHandle? character = _characterHandleField?.GetValue(__instance) as CharacterHandle;
                    if (character != null)
                    {
                        PurgeUnhygienicVFX(character);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error in RemoveTag_Postfix: {ex}");
            }
        }

        public static void OnPostDeserialize_Postfix(CharacterTags __instance)
        {
            try
            {
                CharacterHandle? character = _characterHandleField?.GetValue(__instance) as CharacterHandle;
                if (character == null) return;

                bool hasUnhygienic = false;
                foreach (var tag in __instance.GetTags())
                {
                    if (tag != null && IsUnhygienicName(tag.name))
                    {
                        hasUnhygienic = true;
                        break;
                    }
                }

                if (!hasUnhygienic)
                {
                    PurgeUnhygienicVFX(character);
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error in OnPostDeserialize_Postfix: {ex}");
            }
        }

        public static IEnumerable<CodeInstruction> Unequip_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var addTagMethod = AccessTools.Method(typeof(CharacterTags), nameof(CharacterTags.AddTag), new[] { typeof(CharacterTagConfig), typeof(bool) });
            var removeTagMethod = AccessTools.Method(typeof(CharacterTags), nameof(CharacterTags.RemoveTag), new[] { typeof(CharacterTagConfig), typeof(bool) });

            bool replaced = false;
            foreach (var instruction in instructions)
            {
                if (!replaced && instruction.opcode == OpCodes.Callvirt && instruction.operand is MethodInfo mi && mi == addTagMethod)
                {
                    instruction.operand = removeTagMethod;
                    replaced = true;
                    Plugin.LogInfo("Transpiled CharacterProp.Unequip: replaced AddTag with RemoveTag");
                }
                yield return instruction;
            }

            if (!replaced)
            {
                Plugin.LogWarning("Unequip_Transpiler: Did not find AddTag call to replace in CharacterProp.Unequip");
            }
        }

        public static void PurgeUnhygienicVFX(CharacterHandle character)
        {
            if (character == null) return;

            try
            {
                // 1. Clean up tracked VFX matching hygiene/stink
                List<VFXPoolableObject> toRemove = new();
                lock (_lock)
                {
                    if (_trackedVfxByCharacter.TryGetValue(character, out var set) && set != null)
                    {
                        foreach (var vfx in set)
                        {
                            if (vfx == null)
                            {
                                continue;
                            }
                            string vfxName = vfx.gameObject.name ?? "";
                            if (IsUnhygienicName(vfxName))
                            {
                                toRemove.Add(vfx);
                            }
                        }
                    }
                }

                foreach (var vfx in toRemove)
                {
                    UntrackSpawnedVFX(character, vfx);
                    CleanUpVFX(vfx);
                }

                // 2. Scan character rig hierarchy for any lingering orphaned VFX or particle systems
                if (character.CharacterRig != null)
                {
                    var rigTransform = character.CharacterRig.transform;
                    if (rigTransform != null)
                    {
                        var vfxComponents = rigTransform.GetComponentsInChildren<VFXPoolableObject>(true);
                        foreach (var vfx in vfxComponents)
                        {
                            if (vfx == null) continue;
                            string name = vfx.gameObject.name ?? "";
                            if (IsUnhygienicName(name))
                            {
                                Plugin.LogInfo($"Purging lingering hygiene VFX '{name}' from character '{character.CharacterName}'");
                                UntrackSpawnedVFX(character, vfx);
                                CleanUpVFX(vfx);
                            }
                        }

                        var particleSystems = rigTransform.GetComponentsInChildren<ParticleSystem>(true);
                        foreach (var ps in particleSystems)
                        {
                            if (ps == null) continue;
                            string name = ps.gameObject.name ?? "";
                            if (IsUnhygienicName(name))
                            {
                                Plugin.LogInfo($"Stopping lingering hygiene ParticleSystem '{name}' from character '{character.CharacterName}'");
                                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                                ps.gameObject.SetActive(false);
                                if (PoolableUtility.ContainerTransform != null)
                                {
                                    ps.transform.SetParent(PoolableUtility.ContainerTransform);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error in PurgeUnhygienicVFX for character {character?.CharacterName}: {ex}");
            }
        }

        public static void CleanUpVFX(VFXPoolableObject vfx)
        {
            if (vfx == null) return;
            try
            {
                // 1. Immediately stop all particle systems and clear running particles
                var particleSystems = vfx.GetComponentsInChildren<ParticleSystem>(true);
                foreach (var ps in particleSystems)
                {
                    if (ps != null)
                    {
                        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }

                // 2. Request emission stop with despawn override so it won't keep emitting
                vfx.StopVFXEmission(true);

                // 3. Cancel the VFX
                vfx.CancelVFX();

                // 4. Return to pool if still active
                if (vfx.ActiveInScene)
                {
                    vfx.Despawn(false);
                }

                // 5. If still in character hierarchy, deactivate and reparent to container
                if (vfx.gameObject != null && vfx.gameObject.activeSelf)
                {
                    vfx.gameObject.SetActive(false);
                    if (PoolableUtility.ContainerTransform != null)
                    {
                        vfx.transform.SetParent(PoolableUtility.ContainerTransform);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error in CleanUpVFX: {ex}");
            }
        }

        private static bool IsUnhygienicName(string? name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name!.IndexOf("unhyg", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name!.IndexOf("hygiene", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name!.IndexOf("stink", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void TrackSpawnedVFX(CharacterHandle character, VFXPoolableObject vfx)
        {
            if (character == null || vfx == null) return;
            lock (_lock)
            {
                if (!_trackedVfxByCharacter.TryGetValue(character, out var set) || set == null)
                {
                    set = new HashSet<VFXPoolableObject>();
                    _trackedVfxByCharacter[character] = set;
                }
                set!.Add(vfx);
            }
        }

        private static void UntrackSpawnedVFX(CharacterHandle character, VFXPoolableObject vfx)
        {
            if (character == null || vfx == null) return;
            lock (_lock)
            {
                if (_trackedVfxByCharacter.TryGetValue(character, out var set) && set != null)
                {
                    set.Remove(vfx);
                    if (set.Count == 0)
                    {
                        _trackedVfxByCharacter.Remove(character);
                    }
                }
            }
        }
    }
}
