using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace JLOR.Patches;

// GameSaveManager loads all slot metadata at startup. Keep JPEGs with the metadata,
// and give the load screen its own small cache of disposable, display-only textures.
internal static class SavePreviewCache
{
    private const int Capacity = 3;
    private sealed class Preview
    {
        public readonly byte[] Bytes;
        public readonly (int, int) Size;
        public Texture2D? Texture;
        public bool Failed;

        public Preview(byte[] bytes, (int, int) size) { Bytes = bytes; Size = size; }
    }

    private static readonly ConditionalWeakTable<MetaGameSaveBlock, Preview> Previews = new();
    private static readonly ConditionalWeakTable<Texture2D, object> SharedCaptures = new();
    private static readonly LinkedList<Preview> Recent = new();
    private static FieldInfo _bytes = null!;
    private static FieldInfo _size = null!;
    private static MethodInfo _setScreenshot = null!;
    private static bool _ready;

    public static void ApplyPatches(Harmony harmony)
    {
        var block = typeof(MetaGameSaveBlock);
        var progress = AccessTools.Inner(block, "ProgressSaveData");
        _bytes = AccessTools.Field(progress, "ScreenshotBytes");
        _size = AccessTools.Field(progress, "ScreenshotSize");
        _setScreenshot = AccessTools.PropertySetter(block, nameof(MetaGameSaveBlock.Screenshot));
        if (progress?.IsValueType != true || _bytes?.FieldType != typeof(byte[]) || _bytes.IsInitOnly ||
            _size?.FieldType != typeof((int, int)) || _size.IsInitOnly || _setScreenshot == null)
        {
            Plugin.LogWarning("Unrecognized save preview format. Keeping eager preview loading.");
            return;
        }

        HarmonyMethod Patch(string name) => new(typeof(SavePreviewCache), name);
        harmony.Patch(AccessTools.Constructor(block, new[] { block }), postfix: Patch(nameof(CopyPreview)));
        harmony.Patch(AccessTools.Method(typeof(LoadGameUIScreen), "UpdateScreenshotImageForSaveSlotData"),
            prefix: Patch(nameof(ShowPreview)));
        harmony.Patch(AccessTools.Method(typeof(LoadGameUIScreen), "OnHideEnd"), postfix: Patch(nameof(HidePreview)));
        harmony.Patch(AccessTools.Method(block, nameof(MetaGameSaveBlock.OnSerialize)),
            transpiler: Patch(nameof(SerializeProgress)));
        harmony.Patch(AccessTools.Method(block, nameof(MetaGameSaveBlock.OnDeserialize)),
            transpiler: Patch(nameof(DeserializeProgress)));
        _ready = true;
        Plugin.LogInfo("Enabled on-demand save previews.");
    }

    // Intercept just the game's private ProgressSaveData struct. Its serializer, field
    // names, other metadata and save file format remain under the game's control.
    private static IEnumerable<CodeInstruction> DeserializeProgress(IEnumerable<CodeInstruction> instructions)
    {
        var progress = _bytes.DeclaringType!;
        bool found = false;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (instruction.operand is MethodInfo method && method.DeclaringType == typeof(ISerializer) &&
                method.Name == nameof(ISerializer.Deserialize) && method.ReturnType == progress)
            {
                found = true;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call,
                    AccessTools.Method(typeof(SavePreviewCache), nameof(Defer)).MakeGenericMethod(progress));
            }
        }
        if (!found) throw new InvalidOperationException("Save preview deserializer changed.");
    }

    private static IEnumerable<CodeInstruction> SerializeProgress(IEnumerable<CodeInstruction> instructions)
    {
        bool found = false;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (instruction.opcode == OpCodes.Box && Equals(instruction.operand, _bytes.DeclaringType))
            {
                found = true;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SavePreviewCache), nameof(Preserve)));
            }
        }
        if (!found) throw new InvalidOperationException("Save preview serializer changed.");
    }

    private static T Defer<T>(T progress, MetaGameSaveBlock block) where T : struct
    {
        if (!_ready) return progress;
        Previews.Remove(block);
        try
        {
            object boxed = progress;
            if (ReadPreview(boxed) is Preview preview)
                Previews.Add(block, preview);
            // Only the temporary struct changes. Skip new Texture2D / LoadImage
            // even if a damaged slot has dimensions but no actual JPEG.
            _size.SetValue(boxed, (0, 0));
            return (T)boxed;
        }
        catch (Exception ex)
        {
            Previews.Remove(block);
            Plugin.LogWarning($"Using the game's preview loader. {ex.Message}");
            return progress;
        }
    }

    private static Preview? ReadPreview(object progress)
    {
        var size = ((int, int))_size.GetValue(progress)!;
        return size.Item1 > 0 && size.Item2 > 0 && _bytes.GetValue(progress) is byte[] bytes && bytes.Length > 0
            ? new Preview(bytes, size) : null;
    }

    private static object Preserve(object progress, MetaGameSaveBlock block)
    {
        if (!_ready) return progress;
        if (Previews.TryGetValue(block, out var preview))
        {
            // Re-serialization (including a standby copy) must not lose or re-encode the JPEG.
            _bytes.SetValue(progress, preview.Bytes);
            _size.SetValue(progress, preview.Size);
        }
        else if (block.Screenshot is Texture2D capture && capture != null &&
                 !SharedCaptures.TryGetValue(capture, out _))
        {
            // The game just encoded a fresh screenshot. Keep its bytes instead of
            // retaining a readable texture in every new slot for the whole session.
            try
            {
                if (ReadPreview(progress) is Preview fresh)
                {
                    Previews.Add(block, fresh);
                    _setScreenshot.Invoke(block, new object?[] { null });
                    Object.Destroy(capture);
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not release a save preview texture. {ex.Message}");
            }
        }
        return progress;
    }

    private static void CopyPreview(MetaGameSaveBlock __instance, MetaGameSaveBlock copyFrom)
    {
        if (!_ready) return;
        if (Previews.TryGetValue(copyFrom, out var preview))
            Previews.Add(__instance, preview);
        else if (copyFrom.Screenshot != null)
            // The standby request may still need its readable texture for another save.
            SharedCaptures.GetValue(copyFrom.Screenshot, _ => new object());
    }

    public static void ReleaseBeforeCapture(MetaGameSaveBlock block)
    {
        if (_ready) Previews.Remove(block);
        var capture = block.Screenshot;
        if (capture != null && (!_ready || !SharedCaptures.TryGetValue(capture, out _)))
            Object.Destroy(capture);
    }

    private static bool ShowPreview(MetaGameSaveData metaGameSaveData, RawImage ____saveSlotScreenshotImage)
    {
        if (!Previews.TryGetValue(metaGameSaveData.MetaGameSaveBlock, out var preview) || preview.Failed)
            return true;

        try
        {
            Recent.Remove(preview);
            if (preview.Texture == null)
            {
                preview.Texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!preview.Texture.LoadImage(preview.Bytes, markNonReadable: true))
                    throw new InvalidOperationException("Invalid save preview image.");
            }
            ____saveSlotScreenshotImage.texture = preview.Texture;
            Recent.AddFirst(preview);
            if (Recent.Count > Capacity) ReleaseOldest();
            return false;
        }
        catch (Exception ex)
        {
            preview.Failed = true;
            if (preview.Texture != null) Object.Destroy(preview.Texture);
            preview.Texture = null;
            Plugin.LogWarning($"Showing the default save preview. {ex.Message}");
            return true;
        }
    }

    private static void HidePreview(RawImage ____saveSlotScreenshotImage, Texture2D ____screenshotImageDefaultTexture)
    {
        // OnShowStart uses the current image as its default. Detach our textures
        // before disposing them so a reopened screen never points at an evicted slot.
        if (Recent.Count == 0) return;
        try
        {
            if (____saveSlotScreenshotImage != null)
                ____saveSlotScreenshotImage.texture = ____screenshotImageDefaultTexture;
            while (Recent.Count != 0) ReleaseOldest();
        }
        catch (Exception ex)
        {
            Plugin.LogWarning($"Could not clear the save preview cache. {ex.Message}");
        }
    }

    private static void ReleaseOldest()
    {
        var preview = Recent.Last!.Value;
        Recent.RemoveLast();
        if (preview.Texture != null) Object.Destroy(preview.Texture);
        preview.Texture = null;
    }
}
