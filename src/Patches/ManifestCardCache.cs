using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Doozy.Runtime.UIManager.Components;
using HarmonyLib;
using LoG.Core.Injection;
using LoG.Core.UIManager;
using LoG.LBY.Game;
using UnityEngine;
using Zenject;
using Object = UnityEngine.Object;

namespace JLOR.Patches
{
    // The game destroys the manifest and its picker on close. Keep only the
    // expensive, character-specific UI under an inactive object in this save.
    internal sealed class ManifestCardCache : IDisposable
    {
        private readonly CharacterManager _characters;
        private readonly CharacterPickerThumbnail _prefab;
        private readonly DiContainer _context;
        private readonly GameObject _storage;
        private readonly MethodInfo _clearDisplay;
        private readonly FieldInfo _toggleGroup;
        private Dictionary<CharacterHandle, Card> _parked = new();
        private Dictionary<CharacterHandle, Card> _inUse = new();
        private UIView? _view;

        public CharacterPickerUIController? Picker { get; private set; }
        public int Created { get; private set; }
        public int Reused { get; private set; }

        public ManifestCardCache(CharacterManager characters, DiContainer viewContext, CharacterPickerThumbnail prefab)
        {
            _characters = characters;
            _prefab = prefab;
            _clearDisplay = AccessTools.DeclaredMethod(typeof(CharacterPickerUIController), "ClearCharactersOnDisplay")
                ?? throw new MissingMethodException("ClearCharactersOnDisplay");
            _toggleGroup = AccessTools.Field(typeof(UIToggle), "ToggleGroup")
                ?? throw new MissingFieldException("UIToggle.ToggleGroup");
            // A child of the original view container would keep its destroyed
            // picker and view alive. Use the same gameplay parents instead.
            _context = new DiContainer(viewContext.ParentContainers);
            _storage = new GameObject("JLOR Manifest Cards");
            _storage.SetActive(false);
            _storage.transform.SetParent(characters.transform, false);
            _characters.OnCharacterRemoved += Remove;
        }

        public bool CanReuse(CharacterManager characters, DiContainer viewContext, CharacterPickerThumbnail prefab) =>
            Picker is null && _storage != null && ReferenceEquals(_characters, characters) &&
            ReferenceEquals(_prefab, prefab) &&
            _context.ParentContainers.SequenceEqual(viewContext.ParentContainers);

        public void Open(CharacterPickerUIController picker, UIView view)
        {
            Picker = picker;
            _view = view;
            _context.BindInstance(view);
            _context.BindInstance(picker);
            Created = Reused = 0;
        }

        public CharacterPickerThumbnail Get(CharacterHandle character, Transform storage)
        {
            if (_parked.TryGetValue(character, out var card))
            {
                _parked.Remove(character);
                if (card.Matches(character, _characters))
                {
                    card.Attach(storage, _view!);
                    _inUse.Add(character, card);
                    Reused++;
                    return card.Thumbnail;
                }
                card.Destroy();
            }

            // Match the game's character bindings, but leave the toggle in storage.
            // DisplayCharacters adds it to the group once the tab order is known.
            var container = _context.CreateSubContainer();
            var thumbnail = Object.Instantiate(_prefab, storage);
            try
            {
                var toggle = thumbnail.ThumbnailToggle;
                toggle.name = $"TGL_CharacterThumbnail_{toggle.GetInstanceID()}";
                container.BindAsHandle(character);
                container.BindInstance(character);
                container.BindInstance(thumbnail);
                var newCard = new Card(thumbnail, character, _characters);
                container.InjectGameObject(thumbnail.gameObject);
                _inUse.Add(character, newCard);
                Created++;
                return thumbnail;
            }
            catch
            {
                Object.Destroy(thumbnail.gameObject);
                throw;
            }
        }

        public void DiscardUnused()
        {
            // The game's fresh roster is authoritative, including changed filters.
            foreach (var card in _parked.Values) card.Destroy();
            _parked.Clear();
        }

        // Only evict cards created by this cache. Cards added by the game while
        // the picker is open retain their original photo and removal handlers.
        public bool Evict(CharacterHandle character)
        {
            if (!_inUse.TryGetValue(character, out var card)) return false;
            _inUse.Remove(character);
            card.Destroy();
            return true;
        }

        public void Close(UIToggleGroup display)
        {
            // This group belongs to the outgoing picker. Disconnect both ends at
            // once so Doozy doesn't sort and rescan the entire list per removal.
            foreach (var toggle in display.toggles)
                if (toggle != null && ReferenceEquals(toggle.toggleGroup, display))
                    _toggleGroup.SetValue(toggle, null);
            display.toggles.Clear();

            // Use the game's tab cleanup to detach highlight/click handlers and
            // clear selection. OnHideStart still unsubscribes tag and photo events.
            _clearDisplay.Invoke(Picker, null);
            foreach (var card in _inUse.Values) card.Park(_storage.transform);
            (_parked, _inUse) = (_inUse, _parked);
            _context.Unbind<CharacterPickerUIController>();
            _context.Unbind<UIView>();
            Picker = null;
            _view = null;
        }

        private void Remove(CharacterHandle character)
        {
            // The picker destroys active cards itself.
            _inUse.Remove(character);
            if (!_parked.TryGetValue(character, out var card)) return;
            _parked.Remove(character);
            card.Destroy();
        }

        public void Dispose()
        {
            _characters.OnCharacterRemoved -= Remove;
            if (_storage != null) Object.Destroy(_storage);
        }

        private sealed class Card
        {
            private static readonly FieldInfo View = AccessTools.Field(typeof(LBYUIControllerBase), "_view");
            private static readonly MethodInfo Focus = AccessTools.Method(typeof(LBYUIControllerBase), "OnParentViewFocusChanged");
            private static readonly FieldInfo LazyTooltip = AccessTools.Field(typeof(TooltipTargetUI), "_delayedInstantiateUntilShow");
            private readonly CharacterPhotoPictureWidgetUI _portrait;
            private readonly TooltipTargetUI[] _tooltips;
            private readonly LBYUIControllerBase[] _controllers;
            private readonly Action<bool>[] _focusHandlers;
            private readonly CharacterDivisionConfig _division;
            private readonly bool _dead, _away, _officer;
            private readonly string _name;
            private bool _wasAwake;

            public CharacterPickerThumbnail Thumbnail { get; }

            public Card(CharacterPickerThumbnail thumbnail, CharacterHandle character, CharacterManager characters)
            {
                Thumbnail = thumbnail;
                _division = character.DivisionConfig;
                _dead = character.CharacterBodyTracker.IsCharacterDead();
                _away = character.CharacterMissionTracker?.IsOnActiveMission == true;
                _officer = character.Tags.HasTag(characters.OfficerTag);
                _name = character.CharacterName;
                _portrait = thumbnail.GetComponentInChildren<CharacterPhotoPictureWidgetUI>(true);
                _tooltips = thumbnail.GetComponentsInChildren<TooltipTargetUI>(true);
                foreach (var tooltip in _tooltips)
                    if (tooltip.ShowCondition != TooltipShowCondition.AlwaysShow)
                        LazyTooltip.SetValue(tooltip, true);
                _controllers = thumbnail.GetComponentsInChildren<LBYUIControllerBase>(true);
                _focusHandlers = Array.ConvertAll(_controllers, controller =>
                    (Action<bool>)Delegate.CreateDelegate(typeof(Action<bool>), controller, Focus));
            }

            // These visuals are normally set only once during injection.
            public bool Matches(CharacterHandle character, CharacterManager characters) =>
                Thumbnail != null && _portrait != null && ReferenceEquals(Thumbnail.Character, character) &&
                ReferenceEquals(_division, character.DivisionConfig) && _name == character.CharacterName &&
                _dead == character.CharacterBodyTracker.IsCharacterDead() &&
                _away == (character.CharacterMissionTracker?.IsOnActiveMission == true) &&
                _officer == character.Tags.HasTag(characters.OfficerTag);

            public void Park(Transform storage)
            {
                Thumbnail.transform.SetParent(storage, false);
                _wasAwake = _portrait.Character != null;
                if (_wasAwake) _portrait.CleanUp();
                // Tooltip instances live on a separate canvas and refer to the old view.
                foreach (var tooltip in _tooltips)
                {
                    if (tooltip.ShowCondition == TooltipShowCondition.AlwaysShow) continue;
                    tooltip.DestroyTooltip();
                    LazyTooltip.SetValue(tooltip, true);
                }
                for (int i = 0; i < _controllers.Length; i++)
                {
                    if (View.GetValue(_controllers[i]) is UIView oldView)
                        oldView.OnFocusChanged -= _focusHandlers[i];
                    View.SetValue(_controllers[i], null);
                }
            }

            public void Attach(Transform storage, UIView view)
            {
                // Never re-inject an initialized card. Initialize adds listeners.
                for (int i = 0; i < _controllers.Length; i++)
                {
                    View.SetValue(_controllers[i], view);
                    view.OnFocusChanged += _focusHandlers[i];
                }
                if (_wasAwake)
                {
                    _portrait.SetData(Thumbnail.Character, new CameraBoothPhotoOptions
                    {
                        _cameraBoothContextType = CameraBoothContextType.Manifest
                    });
                    Thumbnail.FavoriteToggle.Start();
                }
                Thumbnail.transform.SetParent(storage, false);
            }

            public void Destroy()
            {
                if (Thumbnail != null) Object.Destroy(Thumbnail.gameObject);
            }
        }
    }
}
