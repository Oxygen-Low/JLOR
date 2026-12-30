using JLOR.Performance;
using Xunit;

public class HaulRouteIndexTests
{
    private sealed record Request(string Name);

    [Fact]
    public void KeepsPickupsAndDeliveriesSeparateAndUsesReferenceIdentity()
    {
        var index = new HaulRouteIndex<Request, int>();
        var request = new Request("Store");
        index.GetOrAdd(request, true).Add(0, 3, 3);
        index.GetOrAdd(request, false).Add(0, 7, 7);

        Assert.Equal(3, index.Find(request, true)!.Total);
        Assert.Equal(7, index.Find(request, false)!.Total);
        Assert.Null(index.Find(new Request("Store"), true));
    }

    [Fact]
    public void PreservesRouteOrderAndOnlyCountsFirstMatchingStopPerRoute()
    {
        var index = new HaulRouteIndex<Request, string>();
        var delivery = index.GetOrAdd(new Request("Kitchen"), false);
        delivery.Add(1, "Food", 4);
        delivery.Add(1, "Duplicate", 11);
        delivery.Add(3, "Water", 2);

        Assert.Equal(new[] { "Food", "Water" }, delivery.Amounts);
        Assert.Equal(6, delivery.Total);
    }

    [Fact]
    public void RouteMergeInvalidatesOnlyAffectedEndpointsIncludingNewOnes()
    {
        var index = new HaulRouteIndex<Request, int>();
        var source = new Request("Store");
        var destination = new Request("Kitchen");
        index.GetOrAdd(source, true).Add(0, 1, 1);
        index.GetOrAdd(source, false).Add(1, 2, 2);

        index.RouteChanged(source, destination);

        Assert.True(index.Find(source, true)!.Dirty);
        Assert.True(index.Find(destination, false)!.Dirty);
        Assert.False(index.Find(source, false)!.Dirty);
        Assert.Null(index.Find(destination, true));
    }

    [Fact]
    public void RecycledBucketStartsEmptyAndAcceptsTheSameRouteNumber()
    {
        var index = new HaulRouteIndex<Request, int>();
        var request = new Request("Store");
        var previous = index.GetOrAdd(request, true);
        previous.Add(0, 8, 8);
        previous.Dirty = true;
        index.Clear();

        Assert.Null(index.Find(request, true));
        var next = index.GetOrAdd(new Request("Lab"), false);
        Assert.Same(previous, next);
        Assert.False(next.Dirty);
        Assert.Empty(next.Amounts);
        next.Add(0, 5, 5);
        Assert.Equal(5, next.Total);
    }
}
