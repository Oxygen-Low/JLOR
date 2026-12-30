using System;
using System.Collections.Generic;
using System.Reflection;
using Doozy.Runtime.UIManager.Components;
using HarmonyLib;
using JLOR.Performance;
using LoG.LBY.Game;
using UnityEngine;
using UnityEngine.UI;

namespace JLOR.Patches;

// The game owns tabs, sort order, selection and input. Only a mouse-driven,
// uniform scrolling layout can omit cards without breaking controller navigation.
internal sealed class ManifestViewport : IDisposable
{
    private static readonly FieldInfo? AwayHeader = AccessTools.Field(typeof(CharacterPickerThumbnail), "_onAwayMissionHeader");
    private static readonly FieldInfo? Unavailable = AccessTools.Field(typeof(CharacterPickerThumbnail), "_unavailableOverlay");
    internal readonly CharacterPickerUIController Picker;
    private readonly ManifestCardCache _cache;
    private readonly Dictionary<CharacterHandle, CharacterPickerThumbnail> _cards;
    private readonly List<CharacterHandle> _displayed;
    private readonly UIToggleGroup _group;
    private readonly Transform _storage;
    private readonly UIBehaviourContainer _container;
    private readonly Action<CharacterHandle> _tagsChanged;
    private readonly Action<CharacterPickerThumbnail> _highlight, _unhighlight, _click, _clear;
    private readonly Action<List<CharacterHandle>> _display;
    private readonly Func<CharacterHandle, CharacterPickerThumbnail> _create;
    private readonly HashSet<CharacterHandle> _deferred = new();
    private readonly HashSet<CharacterHandle> _changed = new();
    private readonly List<CharacterHandle> _window = new();
    private readonly HashSet<CharacterHandle> _wanted = new();
    private readonly List<CharacterHandle> _offscreen = new();
    private readonly object _input;
    private readonly PropertyInfo _device;
    private HorizontalOrVerticalLayoutGroup? _layout;
    private RectTransform? _view;
    private RectOffset? _padding;
    private bool _vertical, _scrolling, _failed;
    private int _columns;
    private float _pitch;
    private int _verifyAfter;
    private bool _trim;
    private ManifestRange _range;
    private List<CharacterHandle>? _roster;

    public ManifestViewport(CharacterPickerUIController picker, ManifestCardCache cache)
    {
        Picker = picker;
        _cache = cache;
        _cards = Field<Dictionary<CharacterHandle, CharacterPickerThumbnail>>("_allCharacterThumbnails");
        _displayed = Field<List<CharacterHandle>>("_charactersOnDisplay");
        _group = Field<UIToggleGroup>("_thumbnailDisplayToggleGroup");
        _storage = Field<Transform>("_thumbnailStorageContainer");
        _container = Field<UIBehaviourContainer>("_uiBehaviourContainer");
        _input = Field<object>("_inputManager");
        _device = AccessTools.Property(_input.GetType(), "CurrentInputDeviceGroup")
            ?? throw new MissingMemberException("CurrentInputDeviceGroup");
        _tagsChanged = Bind<Action<CharacterHandle>>("OnCharacterTagsChanged", typeof(CharacterHandle));
        _highlight = Bind<Action<CharacterPickerThumbnail>>("OnCharacterPickerThumbnailHighlighted", typeof(CharacterPickerThumbnail));
        _unhighlight = Bind<Action<CharacterPickerThumbnail>>("OnCharacterPickerThumbnailUnhighlighted", typeof(CharacterPickerThumbnail));
        _click = Bind<Action<CharacterPickerThumbnail>>("OnCharacterPickerThumbnailClicked", typeof(CharacterPickerThumbnail));
        _clear = Bind<Action<CharacterPickerThumbnail>>("ClearCharacter", typeof(CharacterPickerThumbnail));
        _display = Bind<Action<List<CharacterHandle>>>("DisplayCharacters", typeof(List<CharacterHandle>));
        _create = Bind<Func<CharacterHandle, CharacterPickerThumbnail>>("GetOrCreateThumbnail", typeof(CharacterHandle));
    }

    private T Field<T>(string name) => (T)AccessTools.Field(typeof(CharacterPickerUIController), name).GetValue(Picker);
    private T Bind<T>(string name, Type argument) where T : Delegate =>
        (T)AccessTools.DeclaredMethod(typeof(CharacterPickerUIController), name, new[] { argument }).CreateDelegate(typeof(T), Picker);

    private bool Mouse => Convert.ToInt32(_device.GetValue(_input)) == 1;

    public List<CharacterHandle> Prepare(List<CharacterHandle> roster)
    {
        if (roster.Count < 16 || Picker.StoredCharacterOnEntry != null || !Mouse) return roster;
        var scroll = _container.GetComponentInParent<ScrollRect>();
        var layout = _container.GetComponent<HorizontalOrVerticalLayoutGroup>();
        if (scroll == null || layout == null || !layout.enabled || scroll.content != _container.transform ||
            _group.transform != _container.transform || layout.reverseArrangement) return roster;
        _vertical = layout is VerticalLayoutGroup;
        if (!(_vertical ? scroll.vertical : scroll.horizontal)) return roster;
        _view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
        _columns = _container.ElementsPerRowOrColumn;
        if (_columns < 1 || (_columns > 1 && _container.GetComponent<UIExpandingGridLayout>() == null)) return roster;
        var prefab = (RectTransform)Field<CharacterPickerThumbnail>("_thumbnailPickerPrefab").transform;
        float size = LayoutUtility.GetPreferredSize(prefab, _vertical ? 1 : 0);
        if (size <= 0) size = _vertical ? prefab.rect.height : prefab.rect.width;
        _pitch = size + layout.spacing;
        if (_pitch <= 1 || Extent <= 1 || roster.Count <= (Mathf.CeilToInt(Extent / _pitch) + 2) * _columns)
            return roster;

        _layout = layout;
        _padding = layout.padding;
        _verifyAfter = Time.frameCount + 2;
        // Deferred crew still have to participate in tab and favourite changes.
        // Once materialized, the game's normal hide/removal hooks own this subscription.
        foreach (var character in roster)
            if (_deferred.Add(character)) character.Tags.OnTagsUpdated += _tagsChanged;
        return new List<CharacterHandle>();
    }

    private float Extent => _vertical ? _view!.rect.height : _view!.rect.width;

    private ManifestRange Range(int count)
    {
        var content = (RectTransform)_container.transform;
        var local = content.InverseTransformPoint(_view!.TransformPoint(new Vector3(_view.rect.xMin, _view.rect.yMax)));
        float offset = _vertical ? content.rect.yMax - local.y - _padding!.top : local.x - content.rect.xMin - _padding!.left;
        return ManifestRange.Visible(count, _columns, _pitch, offset, Extent);
    }

    private void Pad(ManifestRange range)
    {
        if (_layout == null || _padding == null) return;
        if (range.Before == _range.Before && range.After == _range.After) return;
        int before = Mathf.RoundToInt(range.Before * _pitch);
        int after = Mathf.RoundToInt(range.After * _pitch);
        var p = _padding;
        _layout.padding = _vertical
            ? new RectOffset(p.left, p.right, p.top + before, p.bottom + after)
            : new RectOffset(p.left + before, p.right + after, p.top, p.bottom);
    }

    public void CheckScroll()
    {
        if (_failed || _layout == null || _roster == null || !Picker.CurrentTabLoadedAndShown) return;
        if (((Time.frameCount & 3) == 0 && !Mouse) || !LayoutMatches())
        {
            Expand();
            _display(_roster);
            return;
        }
        if (_trim) TrimOffscreen();
        var next = Range(_roster.Count);
        if (next.Start == _range.Start && next.End == _range.End) return;
        _scrolling = true;
        try { _display(_roster); }
        finally { _scrolling = false; }
    }

    // Expanding grids create their rows after FindLayoutElements. Verify the
    // real spacing once layout has settled before trusting synthetic padding.
    private bool LayoutMatches()
    {
        if (_verifyAfter < 0 || Time.frameCount < _verifyAfter || _displayed.Count <= _columns) return true;
        _verifyAfter = -1;
        float Center(CharacterHandle character)
        {
            var rect = (RectTransform)_cards[character].transform;
            var point = _container.transform.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
            return _vertical ? point.y : point.x;
        }
        float distance = Mathf.Abs(Center(_displayed[0]) - Center(_displayed[_columns]));
        return Mathf.Abs(distance - _pitch) <= 1f;
    }

    private void TrimOffscreen()
    {
        _trim = false;
        // Keep one spare window for reversing direction. Walking from top to
        // bottom must not leave a fully instantiated roster in hidden storage.
        int capacity = Math.Max(16, 2 * (_range.End - _range.Start));
        if (_cards.Count <= capacity) return;
        var selected = Field<CharacterPickerThumbnail>("_characterThumbnailForCharacterInfoOnDisplay");
        _offscreen.Clear();
        foreach (var entry in _cards)
            if (entry.Value != selected && entry.Value.transform.parent == _storage)
                _offscreen.Add(entry.Key);
        foreach (var character in _offscreen)
        {
            if (_cards.Count <= capacity) break;
            if (!_cache.Evict(character)) continue;
            _cards.Remove(character);
            _deferred.Add(character);
        }
        _offscreen.Clear();
    }

    public bool Display(ref List<CharacterHandle> roster, bool refreshing)
    {
        if (_failed) return true;
        _roster = roster;
        if (roster == null || roster.Count == 0)
        {
            Pad(default);
            _range = default;
            return true;
        }
        var visible = roster;
        if (_layout != null)
        {
            if (!Mouse || Extent <= 1) Expand();
            else
            {
                var next = Range(roster.Count);
                Pad(next);
                _range = next;
                _window.Clear();
                for (int i = _range.Start; i < _range.End; i++)
                {
                    var character = roster[i];
                    if (_deferred.Contains(character)) Materialize(character);
                    if (_cards.ContainsKey(character)) _window.Add(character);
                }
                _trim = true;
                visible = _window;
            }
        }
        if (_changed.Count > 0)
        {
            foreach (var character in visible)
                if (_changed.Remove(character) && _cards.TryGetValue(character, out var card))
                    RefreshStatus(card, character);
        }
        // Let the game perform the first display, tab changes, explicit sorts
        // and controller selection. Use the smaller update for live changes.
        if ((_scrolling || refreshing) && Picker.CurrentTabLoadedAndShown && _displayed.Count > 0 &&
            visible.Count > 0 && Mouse && UpdateRows(visible)) return false;
        roster = visible;
        return true;
    }

    public void MarkChanged(CharacterHandle character)
    {
        if (_cards.ContainsKey(character)) _changed.Add(character);
    }

    private static void RefreshStatus(CharacterPickerThumbnail card, CharacterHandle character)
    {
        // These indicators are normally set only at injection. Updating them
        // directly avoids injecting the toggle and registering listeners again.
        bool away = character.CharacterMissionTracker?.IsOnActiveMission == true;
        if (AwayHeader?.GetValue(card) is GameObject header)
            header.SetActive(away);
        if (Unavailable?.GetValue(card) is Image overlay)
            overlay.gameObject.SetActive(away || character.CharacterBodyTracker.IsCharacterDead());
    }

    private void Materialize(CharacterHandle character)
    {
        if (!_cards.ContainsKey(character))
        {
            var card = _cache.Get(character, _storage);
            _cards.Add(character, card);
            // Portrait widgets populate independently once the card is shown.
            // The picker never needs to wait on a photo for a deferred card.
        }
        _deferred.Remove(character);
    }

    private bool UpdateRows(List<CharacterHandle> next)
    {
        bool changed = next.Count != _displayed.Count;
        _wanted.Clear();
        for (int i = 0; i < next.Count; i++)
        {
            if (!_cards.ContainsKey(next[i]) || !_wanted.Add(next[i])) return false;
            changed |= i >= _displayed.Count || !ReferenceEquals(next[i], _displayed[i]);
        }
        if (!changed) return true;

        for (int i = _displayed.Count - 1; i >= 0; i--)
        {
            var character = _displayed[i];
            if (!_wanted.Contains(character) && _cards.TryGetValue(character, out var card)) _clear(card);
        }
        _wanted.Clear();
        foreach (var character in _displayed) _wanted.Add(character);
        _displayed.Clear();
        for (int i = 0; i < next.Count; i++)
        {
            var card = _cards[next[i]];
            // The expanding grid may have moved surviving toggles into child rows.
            if (card.transform.parent != _group.transform) card.transform.SetParent(_group.transform, false);
            if (card.transform.GetSiblingIndex() != i) card.transform.SetSiblingIndex(i);
            if (!_wanted.Contains(next[i]))
            {
                card.OnHighlighted += _highlight;
                card.OnUnhighlighted += _unhighlight;
                card.OnClicked += _click;
                card.ThumbnailToggle.AddToToggleGroup(_group);
            }
            _displayed.Add(next[i]);
        }
        _container.FindLayoutElements();
        return true;
    }

    public void Remove(CharacterHandle character)
    {
        _changed.Remove(character);
        if (_deferred.Remove(character)) character.Tags.OnTagsUpdated -= _tagsChanged;
    }

    private void Expand()
    {
        RestorePadding();
        foreach (var character in new List<CharacterHandle>(_deferred)) Materialize(character);
    }

    private void RestorePadding()
    {
        if (_layout != null && _padding != null) _layout.padding = _padding;
        _layout = null;
    }

    public void Recover(Exception error)
    {
        _failed = true;
        Plugin.LogWarning($"Reverting to full manifest display: {error.Message}");
        try
        {
            RestorePadding();
            foreach (var character in new List<CharacterHandle>(_deferred))
            {
                if (!_cards.ContainsKey(character)) _cards.Add(character, _create(character));
                _deferred.Remove(character);
            }
            if (!_scrolling && _roster is { Count: > 0 }) _tagsChanged(_roster[0]);
        }
        catch (Exception ex) { Plugin.LogWarning($"Could not restore all manifest cards: {ex.Message}"); }
    }

    public void Dispose()
    {
        foreach (var character in _deferred) character.Tags.OnTagsUpdated -= _tagsChanged;
        _deferred.Clear();
        RestorePadding();
    }
}
