using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace JLOR.Performance;

// Keep the game's per-route order. ResourcesValues.ReduceByAggregate needs the
// individual amounts, while the inventory capacity check needs only their sum.
internal sealed class HaulRouteIndex<TRequest, TAmount> where TRequest : class
{
    private readonly struct Key : IEquatable<Key>
    {
        private readonly TRequest _request;
        private readonly bool _collecting;

        public Key(TRequest request, bool collecting) => (_request, _collecting) = (request, collecting);

        // The game compares references, including for destroyed Unity objects.
        public bool Equals(Key other) =>
            ReferenceEquals(_request, other._request) && _collecting == other._collecting;

        public override bool Equals(object? obj) => obj is Key other && Equals(other);
        public override int GetHashCode() => RuntimeHelpers.GetHashCode(_request) ^ (_collecting ? -1 : 0);
    }

    internal sealed class Bucket
    {
        public readonly List<TAmount> Amounts = new();
        public int Total { get; private set; }
        public bool Dirty;
        private int _lastRoute = -1;

        public void Add(int route, TAmount amount, int count)
        {
            // TryGetAmountAtRAR returns only the first matching stop on a route.
            if (_lastRoute == route) return;
            _lastRoute = route;
            Amounts.Add(amount);
            Total += count;
        }

        public void Reset()
        {
            _lastRoute = -1;
            Total = 0;
            Dirty = false;
            Amounts.Clear();
        }
    }

    private readonly Dictionary<Key, Bucket> _index = new();
    private readonly Stack<Bucket> _pool = new();

    public Bucket? Find(TRequest request, bool collecting) =>
        _index.TryGetValue(new Key(request, collecting), out var bucket) ? bucket : null;

    public Bucket GetOrAdd(TRequest request, bool collecting)
    {
        var key = new Key(request, collecting);
        if (!_index.TryGetValue(key, out var bucket))
            _index.Add(key, bucket = _pool.Count > 0 ? _pool.Pop() : new Bucket());
        return bucket;
    }

    public void RouteChanged(TRequest source, TRequest destination)
    {
        GetOrAdd(source, true).Dirty = true;
        GetOrAdd(destination, false).Dirty = true;
    }

    public void Clear()
    {
        foreach (var bucket in _index.Values)
        {
            bucket.Reset();
            _pool.Push(bucket);
        }
        _index.Clear();
    }
}
