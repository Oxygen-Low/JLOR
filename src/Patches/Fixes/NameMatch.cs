#nullable disable
using System.Collections.Generic;

namespace JLOR.Patches.Fixes;

// UnityEngine.Object.name allocates a new string on every read. The patched methods run
// every frame for every character, so remember the answer per config asset instead.
internal sealed class NameMatch
{
    private readonly string _part;
    private readonly Dictionary<UnityEngine.Object, bool> _known = new();

    public NameMatch(string part) => _part = part;

    public bool Matches(UnityEngine.Object asset)
    {
        if (!_known.TryGetValue(asset, out bool match))
        {
            _known[asset] = match = asset.name.Contains(_part);
        }
        return match;
    }
}
