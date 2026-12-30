using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ArenaX;

var builder=WebApplication.CreateBuilder(args);
var mode=builder.Configuration["Arena:Mode"]??"readonly";
if(mode!="readonly"&&mode!="local")throw new InvalidOperationException("Arena mode must be readonly or local.");
if(mode=="local"&&!builder.Environment.IsDevelopment())throw new InvalidOperationException("Local demo accounts are restricted to Development.");
var pg=builder.Configuration.GetConnectionString("Postgres");
builder.Services.AddDbContext<ArenaDb>(o=>{
    if(string.IsNullOrWhiteSpace(pg))o.UseSqlite(builder.Configuration.GetConnectionString("Sqlite")??"Data Source=arenax.db");
    else o.UseNpgsql(pg);
});
var secret=builder.Configuration["Jwt:Secret"]??Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
if(Encoding.UTF8.GetByteCount(secret)<32)throw new InvalidOperationException("JWT secret requires 32 bytes or more.");
var key=new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o=>{
    o.TokenValidationParameters=new(){ValidateIssuer=true,ValidIssuer="ArenaX",ValidateAudience=true,ValidAudience="ArenaX.Client",ValidateLifetime=true,ValidateIssuerSigningKey=true,IssuerSigningKey=key,ClockSkew=TimeSpan.FromSeconds(15)};
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(o=>{
    o.RejectionStatusCode=429;
    o.AddPolicy("auth",c=>System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new(){PermitLimit=20,Window=TimeSpan.FromMinutes(1)}));
});
var app=builder.Build();
app.UseExceptionHandler(e=>e.Run(async ctx=>{ctx.Response.StatusCode=500;await ctx.Response.WriteAsJsonAsync(new{error="An unexpected server error occurred."});}));
app.UseDefaultFiles();app.UseStaticFiles();app.UseRateLimiter();app.UseAuthentication();app.UseAuthorization();
using(var scope=app.Services.CreateScope()){
    var db=scope.ServiceProvider.GetRequiredService<ArenaDb>();await db.Database.EnsureCreatedAsync();await Seed.Fill(db,mode);
}
var gate=new SemaphoreSlim(1,1);
long revision=0;
var api=app.MapGroup("/api");
api.MapGet("/health",()=>Results.Ok(new{status="ok",mode}));
api.MapGet("/snapshot",async (ArenaDb db)=>{
    // Public data only; account email/password never included.
    var teams=await db.Teams.AsNoTracking().OrderBy(t=>t.Id).Select(t=>new{t.Id,t.Name,t.Tag,t.Region,t.Color,t.Players,t.OwnerId}).ToListAsync();
    var tournaments=await db.Tournaments.AsNoTracking().OrderBy(t=>t.StartAt).ToListAsync();
    var entries=await db.Entries.AsNoTracking().OrderBy(e=>e.Seed).ToListAsync();
    var matches=await db.Matches.AsNoTracking().OrderBy(m=>m.Round).ThenBy(m=>m.Slot).ToListAsync();
    return Results.Ok(new{mode,teams,tournaments,entries,matches});
});
api.MapGet("/events",async (HttpContext ctx)=>{
    ctx.Response.ContentType="text/event-stream";ctx.Response.Headers.CacheControl="no-cache";ctx.Response.Headers["X-Accel-Buffering"]="no";
    var token=ctx.RequestAborted;
    try{
        long last=-1;
        // Short-lived stream; EventSource reconnects automatically.
        for(int i=0;i<120&&!token.IsCancellationRequested;i++){
            var current=Interlocked.Read(ref revision);
            if(current!=last){await ctx.Response.WriteAsync($"event: change\ndata: {current}\n\n",token);last=current;}
            else if(i%15==0)await ctx.Response.WriteAsync(": heartbeat\n\n",token);
            await ctx.Response.Body.FlushAsync(token);await Task.Delay(1000,token);
        }
    }catch(OperationCanceledException){}
});
var write=api.MapGroup("");
write.AddEndpointFilter(async (inv,next)=>{
    if(mode!="local")return Results.Json(new{error="This hosted demo is read-only. Run locally to edit."},statusCode:403);
    await gate.WaitAsync(inv.HttpContext.RequestAborted);
    try{return await next(inv);}finally{gate.Release();}
});
write.MapPost("/auth/login",async(Login input,ArenaDb db)=>{
    var email=input.Email?.Trim().ToLowerInvariant();
    if(string.IsNullOrWhiteSpace(email)||string.IsNullOrWhiteSpace(input.Password)||input.Password.Length>128)return Bad("Enter email and password.");
    var a=await db.Accounts.SingleOrDefaultAsync(x=>x.Email==email);
    if(a==null||new PasswordHasher<Account>().VerifyHashedPassword(a,a.PasswordHash,input.Password)==PasswordVerificationResult.Failed)
        return Results.Json(new{error="Invalid email or password."},statusCode:401);
    return Results.Ok(Session(a));
}).RequireRateLimiting("auth");
write.MapPost("/auth/register",async(Signup input,ArenaDb db)=>{
    var name=input.Name?.Trim()??"";var email=input.Email?.Trim().ToLowerInvariant()??"";
    if(name.Length is <2 or >60 || email.Length>160 || !System.Net.Mail.MailAddress.TryCreate(email,out var address)||address.Address!=email || input.Password is null||input.Password.Length is <12 or >128)
        return Bad("Use a 2–60 character name, valid email and password of 12–128 characters.");
    if(await db.Accounts.AnyAsync(x=>x.Email==email))return Bad("Email already in use.");
    var a=new Account{Name=name,Email=email};a.PasswordHash=new PasswordHasher<Account>().HashPassword(a,input.Password);
    db.Accounts.Add(a);await db.SaveChangesAsync();return Results.Ok(Session(a));
}).RequireRateLimiting("auth");
api.MapGet("/me",async(ClaimsPrincipal u,ArenaDb db)=>{
    var account=await db.Accounts.FindAsync(Id(u));
    return account==null?Results.Unauthorized():Results.Ok(new{account.Id,account.Name,account.Role});
}).RequireAuthorization();
write.MapPost("/teams",async(TeamInput input,ClaimsPrincipal u,ArenaDb db)=>{
    var error=TeamError(input);if(error!=null)return Bad(error);
    var tag=input.Tag!.Trim().ToUpperInvariant();
    if(await db.Teams.AnyAsync(x=>x.Tag==tag))return Bad("Team tag already exists.");
    var team=new Team{OwnerId=Id(u)};ApplyTeam(team,input);
    db.Teams.Add(team);await db.SaveChangesAsync();Changed();return Results.Created($"/api/teams/{team.Id}",new{team.Id});
}).RequireAuthorization();
write.MapPut("/teams/{id:int}",async(int id,TeamInput input,ClaimsPrincipal u,ArenaDb db)=>{
    var team=await db.Teams.FindAsync(id);if(team==null)return Results.NotFound();
    if(team.OwnerId!=Id(u)&&!u.IsInRole("Admin"))return Results.Forbid();
    var error=TeamError(input);if(error!=null)return Bad(error);
    var tag=input.Tag!.Trim().ToUpperInvariant();
    if(await db.Teams.AnyAsync(x=>x.Tag==tag&&x.Id!=id))return Bad("Team tag already exists.");
    if(await db.Entries.AnyAsync(e=>e.TeamId==id && db.Tournaments.Any(t=>t.Id==e.TournamentId&&t.Status=="Active")))return Bad("Roster is locked while competing.");
    ApplyTeam(team,input);await db.SaveChangesAsync();Changed();return Results.Ok(new{team.Id});
}).RequireAuthorization();
write.MapPost("/tournaments",async(TournamentInput input,ArenaDb db)=>{
    if(string.IsNullOrWhiteSpace(input.Name)||input.Name.Trim().Length>80||string.IsNullOrWhiteSpace(input.Game)||input.Game.Trim().Length>60||
       input.Description?.Length>600||input.Capacity is not(4 or 8 or 16)||input.StartAt.ToUniversalTime()<DateTime.UtcNow.AddMinutes(-5))
       return Bad("Provide a name, game, future start date and 4, 8 or 16 team slots.");
    var t=new Tournament{Name=input.Name.Trim(),Game=input.Game.Trim(),Description=input.Description?.Trim()??"",Capacity=input.Capacity,StartAt=input.StartAt.ToUniversalTime()};
    db.Tournaments.Add(t);await db.SaveChangesAsync();Changed();return Results.Created($"/api/tournaments/{t.Id}",new{t.Id});
}).RequireAuthorization(p=>p.RequireRole("Admin"));
write.MapPost("/tournaments/{id:int}/entries",async(int id,EntryInput input,ClaimsPrincipal u,ArenaDb db)=>{
    var t=await db.Tournaments.FindAsync(id);var team=await db.Teams.FindAsync(input.TeamId);
    if(t==null||team==null)return Results.NotFound();
    if(team.OwnerId!=Id(u)&&!u.IsInRole("Admin"))return Results.Forbid();
    if(t.Status!="Registration")return Bad("Registration is closed.");
    var entries=await db.Entries.Where(e=>e.TournamentId==id).ToListAsync();
    if(entries.Count>=t.Capacity)return Bad("Tournament is full.");
    if(entries.Any(e=>e.TeamId==team.Id))return Bad("Team is already registered.");
    db.Entries.Add(new Entry{TournamentId=id,TeamId=team.Id,Seed=entries.Count+1});await db.SaveChangesAsync();Changed();return Results.Ok(new{ok=true});
}).RequireAuthorization();
write.MapDelete("/tournaments/{id:int}/entries/{teamId:int}",async(int id,int teamId,ClaimsPrincipal u,ArenaDb db)=>{
    var t=await db.Tournaments.FindAsync(id);var team=await db.Teams.FindAsync(teamId);
    if(t==null||team==null)return Results.NotFound();
    if(team.OwnerId!=Id(u)&&!u.IsInRole("Admin"))return Results.Forbid();
    if(t.Status!="Registration")return Bad("Registration is closed.");
    var entries=await db.Entries.Where(e=>e.TournamentId==id).OrderBy(e=>e.Seed).ToListAsync();
    var remove=entries.Find(e=>e.TeamId==teamId);if(remove==null)return Results.NotFound();
    db.Entries.Remove(remove);entries.Remove(remove);for(int i=0;i<entries.Count;i++)entries[i].Seed=i+1;
    await db.SaveChangesAsync();Changed();return Results.Ok(new{ok=true});
}).RequireAuthorization();
write.MapPost("/tournaments/{id:int}/start",async(int id,ArenaDb db)=>{
    var t=await db.Tournaments.FindAsync(id);if(t==null)return Results.NotFound();
    if(t.Status!="Registration")return Bad("Tournament already started.");
    var entries=await db.Entries.Where(e=>e.TournamentId==id).ToListAsync();
    if(entries.Count!=t.Capacity)return Bad("Fill every team slot first.");
    db.Matches.AddRange(Bracket.Create(t,entries));t.Status="Active";
    await db.SaveChangesAsync();Changed();return Results.Ok(new{ok=true});
}).RequireAuthorization(p=>p.RequireRole("Admin"));
write.MapPost("/matches/{id:int}/result",async(int id,ResultInput input,ArenaDb db)=>{
    var m=await db.Matches.FindAsync(id);if(m==null)return Results.NotFound();
    var t=await db.Tournaments.FindAsync(m.TournamentId);
    if(t==null||t.Status!="Active")return Bad("Tournament is not active.");
    var error=Bracket.Validate(m,input.ScoreA,input.ScoreB);if(error!=null)return Bad(error);
    var all=await db.Matches.Where(x=>x.TournamentId==t.Id).ToListAsync();
    Bracket.Report(t,m,all,input.ScoreA,input.ScoreB);
    await db.SaveChangesAsync();Changed();return Results.Ok(new{ok=true});
}).RequireAuthorization(p=>p.RequireRole("Admin"));
app.MapFallbackToFile("index.html");
app.Run();

void Changed()=>Interlocked.Increment(ref revision);
static int Id(ClaimsPrincipal u)=>int.Parse(u.FindFirstValue(ClaimTypes.NameIdentifier)!);
object Session(Account a){
    var claims=new[]{new Claim(ClaimTypes.NameIdentifier,a.Id.ToString()),new Claim(ClaimTypes.Name,a.Name),new Claim(ClaimTypes.Role,a.Role)};
    var token=new JwtSecurityToken("ArenaX","ArenaX.Client",claims,expires:DateTime.UtcNow.AddHours(8),signingCredentials:new(key,SecurityAlgorithms.HmacSha256));
    return new{token=new JwtSecurityTokenHandler().WriteToken(token),user=new{a.Id,a.Name,a.Role}};
}
static IResult Bad(string message)=>Results.BadRequest(new{error=message});
static string? TeamError(TeamInput i){
    if(string.IsNullOrWhiteSpace(i.Name)||i.Name.Trim().Length>60||!Regex.IsMatch(i.Tag?.Trim()??"","^[A-Za-z0-9]{2,5}$")||
       string.IsNullOrWhiteSpace(i.Region)||i.Region.Length>40||!Regex.IsMatch(i.Color??"","^#[a-fA-F0-9]{6}$")||
       i.Players==null||i.Players.Length is <1 or >8||i.Players.Any(p=>string.IsNullOrWhiteSpace(p)||p.Trim().Length>30)||i.Players.Select(p=>p.Trim().ToLowerInvariant()).Distinct().Count()!=i.Players.Length)
        return "Use a team name, 2–5 letter/number tag, region, color and 1–8 distinct player nicknames.";
    return null;
}
static void ApplyTeam(Team t,TeamInput i){t.Name=i.Name!.Trim();t.Tag=i.Tag!.Trim().ToUpperInvariant();t.Region=i.Region!.Trim();t.Color=i.Color!;t.Players=string.Join("\n",i.Players!.Select(x=>x.Trim()));}
