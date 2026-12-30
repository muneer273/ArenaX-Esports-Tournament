using ArenaX;
using Xunit;
public class BracketTests
{
    [Theory]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    public void GeneratesBalancedBracket(int capacity)
    {
        var t=new Tournament{Id=1,Capacity=capacity,StartAt=DateTime.UtcNow};
        var entries=Enumerable.Range(1,capacity).Select(i=>new Entry{TeamId=i,Seed=i}).ToList();
        var matches=Bracket.Create(t,entries);
        Assert.Equal(capacity-1,matches.Count);
        Assert.Equal(capacity,matches.Where(m=>m.Round==1).SelectMany(m=>new[]{m.TeamAId,m.TeamBId}).Distinct().Count());
        Assert.Equal(1,matches[0].TeamAId);
        Assert.Equal(capacity,matches[0].TeamBId);
        Assert.All(matches.Where(m=>m.Round>1),m=>{Assert.Null(m.TeamAId);Assert.Null(m.TeamBId);});
    }
    [Fact]
    public void RejectsPartialRegistration()
    {
        Assert.Throws<InvalidOperationException>(()=>Bracket.Create(new(){Capacity=4},new List<Entry>()));
    }
    [Theory]
    [InlineData(2,0,true)]
    [InlineData(1,2,true)]
    [InlineData(2,2,false)]
    [InlineData(1,0,false)]
    [InlineData(-1,2,false)]
    [InlineData(3,1,false)]
    public void OnlyValidBestOfThree(int a,int b,bool valid)=>
        Assert.Equal(valid,Bracket.Validate(new Match{TeamAId=1,TeamBId=2},a,b)==null);
    [Fact]
    public void WinnerAdvancesAndFinalizes()
    {
        var t=new Tournament{Id=1,Capacity=4,Status="Active"};
        var matches=Bracket.Create(t,Enumerable.Range(1,4).Select(i=>new Entry{TeamId=i,Seed=i}).ToList());
        Bracket.Report(t,matches[0],matches,2,0);
        Bracket.Report(t,matches[1],matches,1,2);
        Assert.Equal(1,matches[2].TeamAId);
        Assert.Equal(matches[1].TeamBId,matches[2].TeamBId);
        Assert.NotNull(Bracket.Validate(matches[0],2,1));
        Bracket.Report(t,matches[2],matches,2,1);
        Assert.Equal("Completed",t.Status);
        Assert.Equal(1,t.ChampionId);
    }
}
