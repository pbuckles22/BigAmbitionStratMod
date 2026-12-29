namespace ChaoticCEO.Tests;

public class EdgeDiffTests
{
    private const string A = "ba:street_twentythirdstreet 11";
    private const string B = "ba:street_twelfthstreet 7";
    private const string Store = "ba:street_fifthavenue 57";
    private const string Other = "ba:street_thirdavenue 11";
    private const string Bags = "ba:itemname_paperbag";
    private const string Head = "edge_diff version=" + LoadLog.Version + " day=72 hour=0 phase=restock ";

    private static Edge E(string from, int target, int rank = 1, string to = Store, string kind = EdgeDiff.HubToStore)
        => new Edge(from, to, Bags, target, rank, kind);

    private static EdgeBatch Batch(string entry = "Live") => new EdgeBatch(72, 0, "restock", entry);

    private static IReadOnlyList<string> Diff(string mutator, Edge[] before, Edge[] after, string gate = "")
    {
        var batch = Batch();
        batch.Record(mutator, before, after, gate);
        return batch.Lines;
    }

    [Fact]
    public void EdgeDiff_apply_records_an_added_route()
    {
        Assert.Equal(
            Head + "action=route_add caller=ConnectBridge.Apply entry=Live kind=hub_to_store to_id=" + Store
                + " item_id=" + Bags + " from_before=none from_after=" + A
                + " target_before=0 target_after=805 rank_before=0 rank_after=1 reason=connect",
            Assert.Single(Diff(EdgeDiff.Apply, Array.Empty<Edge>(), new[] { E(A, 805) })));
    }

    [Fact]
    public void EdgeDiff_unchanged_edges_write_nothing()
    {
        Assert.Empty(Diff(EdgeDiff.Apply, new[] { E(A, 805) }, new[] { E(A, 805) }));
        Assert.Empty(Diff(EdgeDiff.DropFeed, Array.Empty<Edge>(), Array.Empty<Edge>()));
    }

    [Fact]
    public void EdgeDiff_target_change_names_write_target()
    {
        var line = Assert.Single(Diff(EdgeDiff.Apply, new[] { E(A, 805) }, new[] { E(A, 1610) }, " reason=refresh"));
        Assert.Contains("action=route_target_change caller=ConnectBridge.WriteTarget ", line);
        Assert.Contains("target_before=805 target_after=1610 ", line);
        Assert.EndsWith(" reason=refresh", line);
    }

    [Fact]
    public void EdgeDiff_move_is_one_line_with_both_hubs()
    {
        var line = Assert.Single(Diff(EdgeDiff.Apply, new[] { E(A, 805, 2) }, new[] { E(B, 900, 1) }));
        Assert.Contains("action=route_move caller=ConnectBridge.MoveFromOtherPlans ", line);
        Assert.Contains("from_before=" + A + " from_after=" + B + " target_before=805 target_after=900 rank_before=2 rank_after=1 ", line);
    }

    [Fact]
    public void EdgeDiff_route_lost_at_the_stop_cap_is_a_cap_drop()
    {
        var line = Assert.Single(Diff(EdgeDiff.Apply, new[] { E(A, 805) }, Array.Empty<Edge>(), EdgeGate.Cap(8, 8)));
        Assert.Contains("action=route_drop_cap caller=ConnectBridge.Apply ", line);
        Assert.Contains("from_after=none ", line);
        Assert.EndsWith(" reason=stop_cap stops=8 maxStops=8", line);
    }

    [Theory]
    [InlineData(EdgeDiff.DropFeed, "route_pause", "short")]
    [InlineData(EdgeDiff.PruneForeignFeeds, "route_prune", "foreign_sku")]
    [InlineData(EdgeDiff.DropItem, "contract_drop", "drop_ready")]
    public void EdgeDiff_each_removing_mutator_has_its_own_action(string mutator, string action, string reason)
    {
        var line = Assert.Single(Diff(mutator, new[] { E(A, 9, 1, B, EdgeDiff.HubToHub) }, Array.Empty<Edge>()));
        Assert.Contains("action=" + action + " caller=ConnectBridge." + mutator + " ", line);
        Assert.Contains("kind=hub_to_hub ", line);
        Assert.EndsWith(" reason=" + reason, line);
    }

    [Fact]
    public void EdgeDiff_contract_drop_keeps_the_next_delivery_day()
    {
        var contract = new Edge("ba:street_firststreet 37", Store, Bags, 300, 0, EdgeDiff.Wholesaler, next: 73);
        var line = Assert.Single(Diff(EdgeDiff.DropItem, new[] { contract }, Array.Empty<Edge>()));
        Assert.Contains("kind=wholesaler_to_store ", line);
        Assert.Contains(" target_before=300 target_after=0 ", line);
        Assert.Contains(" next=73 ", line);
    }

    [Fact]
    public void EdgeDiff_rank_reports_only_stops_that_changed_order()
    {
        var before = new[] { E(A, 10, 1, Store), E(A, 10, 2, Other), E(A, 10, 3, B) };
        var after = new[] { E(A, 10, 1, Other), E(A, 10, 2, Store), E(A, 10, 3, B) };
        var lines = Diff(EdgeDiff.RankPlans, before, after);
        Assert.Equal(2, lines.Count);
        Assert.Contains("action=plan_rank caller=ConnectBridge.RankPlans ", lines[0]);
        Assert.Contains("to_id=" + Other + " item_id=all ", lines[0]);
        Assert.Contains("rank_before=2 rank_after=1 reason=profit_rank", lines[0]);
        Assert.DoesNotContain(lines, line => line.Contains("to_id=" + B));
    }

    [Fact]
    public void EdgeDiff_blocked_add_is_written_once_per_day()
    {
        var seen = new EdgeMemory();
        var first = new EdgeBatch(72, 0, "restock", "Live", seen);
        first.Blocked(A, Store, Bags, EdgeDiff.HubToStore, 805, EdgeGate.Cap(8, 8));
        first.Blocked(A, Store, Bags, EdgeDiff.HubToStore, 805, EdgeGate.Cap(8, 8));
        var line = Assert.Single(first.Lines);
        Assert.Contains("action=route_blocked ", line);
        Assert.Contains("wanted=" + A + " wantedTarget=805 reason=stop_cap stops=8 maxStops=8", line);
        var next = new EdgeBatch(73, 0, "restock", "Live", seen);
        next.Blocked(A, Store, Bags, EdgeDiff.HubToStore, 805, EdgeGate.Cap(8, 8));
        Assert.Single(next.Lines);
    }

    [Theory]
    [InlineData(100, 700, "rebalance_ready")]
    [InlineData(50, 300, "emergency_failover")]
    [InlineData(400, 300, "typed_short")]
    public void EdgeGate_spoke_names_the_rule_that_chose_the_hub(int import, int typed, string reason)
    {
        Assert.Equal(
            " reason=" + reason + " importOnHand=" + import + " typedOnHand=" + typed + " daily=100 need=700",
            EdgeGate.Spoke(BusinessTypes.ClothingStore, import, typed, 100));
    }

    [Fact]
    public void EdgeGate_feed_prints_both_sides_of_the_cover_test()
    {
        Assert.Equal(" reason=feed_ready importOnHand=700 daily=100 need=700", EdgeGate.Feed(700, 100));
        Assert.Equal(" reason=short importOnHand=699 daily=100 need=700", EdgeGate.Feed(699, 100));
        Assert.Equal(" reason=drop_ready onHand=800 daily=100 need=700", EdgeGate.Drop(800, 100));
    }

    [Fact]
    public void Chain_spoke_decision_then_relocated_route_then_edge_diff_on_ceo_log()
    {
        // Chain: hub.stock snapshot → offline foreign SKU bug file → rebalance only if needed
        // Edge path: TypedHub failover → StoreConnect.Relocate → edge_diff. Winner when both
        // rules could apply: rebalance_ready outranks emergency_failover.
        Assert.Contains("reason=rebalance_ready", EdgeGate.Spoke(BusinessTypes.ClothingStore, 0, 700, 100));
        var link = TypedHub.SpokeLink(Store, BusinessTypes.ClothingStore, B, A, 300, 100, Bags, A, importOnHand: 0);
        Assert.NotNull(link);
        var moved = StoreConnect.Relocate(new[] { new DeliveryStop(A, Store, Bags, null, "") }, new[] { link! });
        var after = moved.Select(stop => E(stop.Warehouse, link!.Target, 1, stop.Destination)).ToArray();
        var memory = new EdgeMemory();
        memory.Note(Store, Bags, EdgeGate.Spoke(BusinessTypes.ClothingStore, 0, 300, 100));
        var batch = new EdgeBatch(72, 0, "restock", "Live", memory);
        batch.Record(EdgeDiff.Apply, new[] { E(A, 805) }, after, memory.Gate(Store, Bags));

        var dir = Directory.CreateTempSubdirectory("chaotic-edge").FullName;
        try
        {
            batch.Flush(dir);
            batch.Flush(dir);
            var line = Assert.Single(LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir)));
            Assert.Contains("action=route_move ", line);
            Assert.Contains("from_after=" + B + " target_before=805 target_after=805 ", line);
            Assert.EndsWith("reason=emergency_failover importOnHand=0 typedOnHand=300 daily=100 need=700", line);
        }
        finally
        {
            LoadLog.CloseUnder(dir);
            Directory.Delete(dir, recursive: true);
        }
    }
}
