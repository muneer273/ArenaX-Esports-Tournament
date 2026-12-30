using Microsoft.EntityFrameworkCore;

namespace ArenaX;
public sealed class Account
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "Captain";
}
public sealed class Team
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Tag { get; set; } = "";
    public string Region { get; set; } = "";
    public string Color { get; set; } = "#9b8cff";
    public string Players { get; set; } = "";
    public int OwnerId { get; set; }
}
public sealed class Tournament
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Game { get; set; } = "";
    public string Description { get; set; } = "";
    public int Capacity { get; set; } = 8;
    public DateTime StartAt { get; set; }
    public string Status { get; set; } = "Registration";
    public int? ChampionId { get; set; }
}
public sealed class Entry
{
    public int Id { get; set; }
    public int TournamentId { get; set; }
    public int TeamId { get; set; }
    public int Seed { get; set; }
}
public sealed class Match
{
    public int Id { get; set; }
    public int TournamentId { get; set; }
    public int Round { get; set; }
    public int Slot { get; set; }
    public int? TeamAId { get; set; }
    public int? TeamBId { get; set; }
    public int? ScoreA { get; set; }
    public int? ScoreB { get; set; }
    public int? WinnerId { get; set; }
    public DateTime ScheduledAt { get; set; }
}
public class ArenaDb(DbContextOptions<ArenaDb> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Tournament> Tournaments => Set<Tournament>();
    public DbSet<Entry> Entries => Set<Entry>();
    public DbSet<Match> Matches => Set<Match>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Tournament>().Property(t=>t.StartAt).HasConversion(v=>v.ToUniversalTime(),v=>DateTime.SpecifyKind(v,DateTimeKind.Utc));
        b.Entity<Match>().Property(m=>m.ScheduledAt).HasConversion(v=>v.ToUniversalTime(),v=>DateTime.SpecifyKind(v,DateTimeKind.Utc));
        b.Entity<Account>().HasIndex(x => x.Email).IsUnique();
        b.Entity<Team>().HasIndex(x => x.Tag).IsUnique();
        b.Entity<Entry>().HasIndex(x => new {x.TournamentId,x.TeamId}).IsUnique();
        b.Entity<Match>().HasIndex(x => new {x.TournamentId,x.Round,x.Slot}).IsUnique();
        b.Entity<Entry>().HasOne<Tournament>().WithMany().HasForeignKey(x => x.TournamentId);
        b.Entity<Entry>().HasOne<Team>().WithMany().HasForeignKey(x=>x.TeamId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Team>().HasOne<Account>().WithMany().HasForeignKey(x=>x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Match>().HasOne<Tournament>().WithMany().HasForeignKey(x=>x.TournamentId);
    }
}
public record Login(string? Email,string? Password);
public record Signup(string? Name,string? Email,string? Password);
public record TeamInput(string? Name,string? Tag,string? Region,string? Color,string[]? Players);
public record TournamentInput(string? Name,string? Game,string? Description,int Capacity,DateTime StartAt);
public record EntryInput(int TeamId);
public record ResultInput(int ScoreA,int ScoreB);

public static class Bracket
{
    public static List<Match> Create(Tournament t, IReadOnlyList<Entry> entries)
    {
        if(t.Capacity is not (4 or 8 or 16) || entries.Count!=t.Capacity)
            throw new InvalidOperationException("Fill every slot before starting.");
        var ordered=entries.OrderBy(x=>x.Seed).Select(x=>x.TeamId).ToArray();
        var result=new List<Match>();
        // Standard high/low seed distribution: 1vN, middle pair, etc.
        var seeds=new List<int>{1,2};
        while(seeds.Count<t.Capacity)
        {
            var n=seeds.Count*2+1;
            seeds=seeds.SelectMany(s=>new[]{s,n-s}).ToList();
        }
        for(int r=1,count=t.Capacity/2;count>=1;r++,count/=2)
        for(int s=0;s<count;s++)
            result.Add(new Match{TournamentId=t.Id,Round=r,Slot=s,TeamAId=r==1?ordered[seeds[s*2]-1]:null,TeamBId=r==1?ordered[seeds[s*2+1]-1]:null,ScheduledAt=t.StartAt.AddHours((r-1)*4+s*0.5)});
        return result;
    }
    public static string? Validate(Match m,int a,int b)
    {
        if(m.WinnerId!=null)return "Result is already final.";
        if(m.TeamAId==null||m.TeamBId==null)return "Both teams must qualify first.";
        if(a<0||b<0||a>3||b>3||a==b||Math.Max(a,b)!=2) return "Best of 3: winner needs 2, loser 0 or 1.";
        return null;
    }
    public static void Report(Tournament t,Match m,IEnumerable<Match> all,int a,int b)
    {
        var error=Validate(m,a,b);
        if(error!=null)throw new InvalidOperationException(error);
        m.ScoreA=a;m.ScoreB=b;m.WinnerId=a>b?m.TeamAId:m.TeamBId;
        var next=all.SingleOrDefault(x=>x.Round==m.Round+1&&x.Slot==m.Slot/2);
        if(next==null){t.ChampionId=m.WinnerId;t.Status="Completed";}
        else if(m.Slot%2==0)next.TeamAId=m.WinnerId;
        else next.TeamBId=m.WinnerId;
    }
}
