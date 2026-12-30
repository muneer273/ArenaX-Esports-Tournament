using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace ArenaX;
public static class Seed
{
    public static async Task Fill(ArenaDb db,string mode)
    {
        if(await db.Accounts.AnyAsync())return;
        var admin=new Account{Name="Alex Rivera",Email="admin@arenax.test",Role="Admin"};
        var captain=new Account{Name="Jordan Kim",Email="captain@arenax.test"};
        var hasher=new PasswordHasher<Account>();
        // Hosted spectator demos never use a known password.
        admin.PasswordHash=hasher.HashPassword(admin,mode=="local"?"ArenaDemo123!":Guid.NewGuid().ToString("N"));
        captain.PasswordHash=hasher.HashPassword(captain,mode=="local"?"ArenaDemo123!":Guid.NewGuid().ToString("N"));
        db.Accounts.AddRange(admin,captain);await db.SaveChangesAsync();
        string[][] rows=[
          ["Neon Wolves","NW","Nordics","#a78bfa","Echo","Vex","Pixel","Orbit","Nova"],
          ["Iron Pulse","IP","Europe","#f7ad62","Rift","Blaze","Grit","Void","Milo"],
          ["Frost Syndicate","FS","Nordics","#69c7f0","Frost","Zero","Ice","Zen","Sable"],
          ["Crimson Apex","CA","Europe","#fa7794","Ace","Knox","Rook","Cinder","Ember"],
          ["Solar Rift","SR","Europe","#e5cb62","Sol","Lux","Pyro","Vega","Ray"],
          ["Ghost Circuit","GC","Nordics","#79d9be","Ghost","Byte","Cipher","Dash","Glitch"],
          ["Violet Storm","VS","Global","#ba8cf0","Storm","Haze","Tempest","Rain","Sky"],
          ["Titan Forge","TF","Europe","#d1a87a","Titan","Steel","Forge","Axel","Bolt"]
        ];
        var teams=rows.Select((r,i)=>new Team{Name=r[0],Tag=r[1],Region=r[2],Color=r[3],Players=string.Join("\n",r.Skip(4)),OwnerId=i==0?captain.Id:admin.Id}).ToArray();
        db.Teams.AddRange(teams);await db.SaveChangesAsync();
        var date=DateTime.UtcNow.Date.AddHours(18);
        var featured=new Tournament{Name="Nordic Championship",Game="Tactical Arena",Description="Eight teams compete in a single-elimination bracket. Best-of-three matches determine the Nordic champion.",Capacity=8,StartAt=date,Status="Active"};
        var second=new Tournament{Name="Winter Clash",Game="Rocket Circuit",Description="A four-team community tournament. Bring your roster and compete in the next season.",Capacity=4,StartAt=date.AddDays(7)};
        var third=new Tournament{Name="Rift Masters",Game="Rift Legends",Description="Open registration for our next strategy tournament.",Capacity=8,StartAt=date.AddDays(14)};
        db.Tournaments.AddRange(featured,second,third);await db.SaveChangesAsync();
        var entries=teams.Select((team,i)=>new Entry{TournamentId=featured.Id,TeamId=team.Id,Seed=i+1}).ToList();
        db.Entries.AddRange(entries);
        db.Entries.AddRange(teams.Skip(1).Take(2).Select((team,i)=>new Entry{TournamentId=second.Id,TeamId=team.Id,Seed=i+1}));
        db.Entries.AddRange(teams.Take(3).Select((team,i)=>new Entry{TournamentId=third.Id,TeamId=team.Id,Seed=i+1}));
        var matches=Bracket.Create(featured,entries);
        Bracket.Report(featured,matches[0],matches,2,0);
        Bracket.Report(featured,matches[1],matches,1,2);
        db.Matches.AddRange(matches);await db.SaveChangesAsync();
    }
}
