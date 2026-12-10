using ChaoticCEO;

namespace ChaoticCEO.Tests;

// 19.4.7: the three cluster thresholds each name their rule. Values are unchanged.
public class ClusterThresholdTests
{
    [Fact]
    public void Site_cluster_min_is_two()
    {
        Assert.Equal(2, Where.SiteClusterMin);
    }

    [Fact]
    public void Clone_cluster_min_is_three()
    {
        Assert.Equal(3, Layout.CloneClusterMin);
    }

    [Fact]
    public void Advice_cluster_min_is_three()
    {
        Assert.Equal(3, Advisor.AdviceClusterMin);
    }

    [Fact]
    public void Site_cluster_min_decides_when_a_street_wins_on_cluster()
    {
        // Chain: SiteClusterMin → SiteCandidate.FamilyOnStreet → Where.Decide
        var lonelyRatio = new SiteCandidate("ba:street_lonely", 9, familyOnStreet: Where.SiteClusterMin - 1, traffic: 100m, dailyRent: 10m, cost: 100m);
        var cluster = new SiteCandidate("ba:street_cluster", 3, familyOnStreet: Where.SiteClusterMin, traffic: 20m, dailyRent: 10m, cost: 100m);

        var pick = Where.Decide(new[] { lonelyRatio, cluster }, cash: 1000m, reserve: 100m);

        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_cluster", pick.Street);
    }

    [Fact]
    public void Advice_cluster_feeds_the_clone_rule_at_the_same_count()
    {
        // Chain: portfolio → Advisor.StreetClusters (AdviceClusterMin) → Layout.Lock (CloneClusterMin)
        var threeFood = new[]
        {
            new PortfolioBusiness("Food 1", "food", "ba:street_main", 1),
            new PortfolioBusiness("Food 2", "food", "ba:street_main", 2),
            new PortfolioBusiness("Food 3", "food", "ba:street_main", 3),
        };
        var twoFood = threeFood.Take(2).ToArray();

        var clone = Layout.Lock(
            new StaffPlan("food", "hr", "hr-soda", 40),
            Advisor.StreetClusters(threeFood),
            new[]
            {
                new ChainLayout("ba:street_main", "food", 1, "soda-line", 12, false),
                new ChainLayout("ba:street_main", "food", 4, "", 0, true),
            });

        Assert.Equal("ba:street_main", clone.Street);
        Assert.Equal(4, clone.Destination);

        var none = Layout.Lock(
            new StaffPlan("food", "hr", "hr-soda", 40),
            Advisor.StreetClusters(twoFood),
            new[]
            {
                new ChainLayout("ba:street_main", "food", 1, "soda-line", 12, false),
                new ChainLayout("ba:street_main", "food", 4, "", 0, true),
            });

        Assert.Equal("", none.Street);
    }

    [Fact]
    public void Advice_two_of_one_family_does_not_group()
    {
        var twoFood = new[]
        {
            new PortfolioBusiness("Food 1", "food", "ba:street_main", 1),
            new PortfolioBusiness("Food 2", "food", "ba:street_main", 2),
        };

        Assert.Empty(Advisor.StreetClusters(twoFood));
    }
}
