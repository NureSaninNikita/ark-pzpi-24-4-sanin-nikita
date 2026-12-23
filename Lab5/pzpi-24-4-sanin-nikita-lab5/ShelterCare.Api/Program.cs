using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using MySql.Data.MySqlClient;
using System.Collections.Concurrent;
using System.Security.Cryptography;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Shelter")
    ?? throw new InvalidOperationException("Visual Studio: ShelterCare.Api → Manage User Secrets → ConnectionStrings:Shelter");
builder.Services.AddDbContext<ShelterDb>(o => o.UseMySQL(connection));
var app = builder.Build();
var hasher = new PasswordHasher<Account>();
var sessions = new ConcurrentDictionary<string, (int Id, DateTime Until)>();
var writeLock = new SemaphoreSlim(1);
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ShelterDb>();
    await db.Database.EnsureCreatedAsync();
    await db.Database.ExecuteSqlRawAsync(IoT.Upgrade);
    if (!await db.Set<Account>().AnyAsync())
    {
        var password = builder.Configuration["SHELTER_ADMIN_PASSWORD"];
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
            throw new InvalidOperationException("Set SHELTER_ADMIN_PASSWORD (12+ characters)");
        var initialAdmin = new Account { Login = "admin", Role = "admin", PasswordHash = "" };
        initialAdmin.PasswordHash = hasher.HashPassword(initialAdmin, password);
        db.Add(initialAdmin);
    }
    if (!await db.Set<Settings>().AnyAsync()) db.Add(new Settings());
    await db.SaveChangesAsync();
}
app.MapStaticAssets();
app.UseDefaultFiles();
app.UseStaticFiles();

// Усі зміни серіалізовані в межах одного екземпляра сервера.
app.Use(async (ctx, next) =>
{
    bool locked = ctx.Request.Method != "GET";
    if (locked) await writeLock.WaitAsync();
    try { await next(); }
    catch (DbUpdateException e) when (e.GetBaseException() is MySqlException { Number: 1062 or 1451 or 1452 })
    { await Results.Conflict(new { error = "Дублікат або порушення зв’язку" }).ExecuteAsync(ctx); }
    finally { if (locked) writeLock.Release(); }
});

app.Use(async (ctx, next) =>
{
    if (!ctx.Request.Path.StartsWithSegments("/api") || ctx.Request.Path == "/api/auth/login")
    { await next(); return; }
    var header = ctx.Request.Headers.Authorization.ToString();
    var key = header.StartsWith("Bearer ") ? Digest(header[7..]) : "";
    var db = ctx.RequestServices.GetRequiredService<ShelterDb>();
    if (!sessions.TryGetValue(key, out var session) || session.Until <= DateTime.UtcNow ||
        await db.FindAsync<Account>(session.Id) is not Account actor || !actor.Active)
    { await Results.Unauthorized().ExecuteAsync(ctx); return; }
    ctx.Items["actor"] = actor;
    ctx.Items["key"] = key;
    await next();
});

app.MapPost("/api/auth/login", async Task<IResult> (Credentials input, ShelterDb db) =>
{
    var name = input.Login?.Trim().ToLowerInvariant();
    var user = await db.Set<Account>().SingleOrDefaultAsync(x => x.Login == name);
    if (user is null || !user.Active || input.Password is null ||
        hasher.VerifyHashedPassword(user, user.PasswordHash, input.Password) == PasswordVerificationResult.Failed)
        return Results.Unauthorized();
    var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    foreach (var old in sessions.Where(x => x.Value.Until <= DateTime.UtcNow)) sessions.TryRemove(old.Key, out _);
    sessions[Digest(token)] = (user.Id, DateTime.UtcNow.AddHours(8));
    Log(db, user, "login", "Вхід до системи");
    await db.SaveChangesAsync();
    return Results.Ok(new { token, user = Public(user) });
});
app.MapPost("/api/auth/logout", (HttpContext ctx) =>
{
    sessions.TryRemove((string)ctx.Items["key"]!, out _);
    return Results.NoContent();
});

var admin = app.MapGroup("/api/admin");
admin.MapGet("/users", async Task<IResult> (HttpContext c, ShelterDb db) =>
    Is(c,"admin") ? Results.Ok((await db.Set<Account>().AsNoTracking().ToListAsync()).Select(Public)) : Results.StatusCode(403));
admin.MapGet("/users/{id:int}", async Task<IResult>(HttpContext c,int id,ShelterDb db) =>
{
    if(!Is(c,"admin")) return Results.StatusCode(403);
    return await db.FindAsync<Account>(id) is Account u ? Results.Ok(Public(u)) : Results.NotFound();
});
admin.MapPost("/users", async Task<IResult> (HttpContext c, NewUser v, ShelterDb db) =>
{
    if (!Is(c,"admin")) return Results.StatusCode(403);
    var login = v.Login?.Trim().ToLowerInvariant();
    if (string.IsNullOrWhiteSpace(login) || login.Length > 60 || v.Password is null || v.Password.Length < 12 ||
        !ValidRole(v.Role)) return Bad("Некоректний логін, роль або пароль (мін. 12 символів)");
    var u = new Account { Login = login, PasswordHash = "", Role = v.Role };
    u.PasswordHash = hasher.HashPassword(u, v.Password);
    db.Add(u); Log(db, Actor(c), "user.create", login);
    await db.SaveChangesAsync();
    return Results.Created($"/api/admin/users/{u.Id}", Public(u));
});
admin.MapPut("/users/{id:int}", async Task<IResult> (HttpContext c, int id, UserUpdate v, ShelterDb db) =>
{
    if (!Is(c,"admin")) return Results.StatusCode(403);
    if (!ValidRole(v.Role)) return Bad("Невідома роль");
    var u = await db.FindAsync<Account>(id);
    if (u is null) return Results.NotFound();
    if (id == Actor(c).Id && (!v.Active || v.Role != "admin")) return Conflict("Не можна заблокувати або понизити власний акаунт");
    u.Role = v.Role; u.Active = v.Active;
    Log(db, Actor(c), "user.update", u.Login);
    await db.SaveChangesAsync();
    foreach (var session in sessions.Where(x => x.Value.Id == id)) sessions.TryRemove(session.Key, out _);
    return Results.Ok(Public(u));
});
admin.MapGet("/settings", async Task<IResult> (HttpContext c, ShelterDb db) =>
    Is(c,"admin") ? Results.Ok(await db.Set<Settings>().SingleAsync()) : Results.StatusCode(403));
admin.MapPut("/settings", async Task<IResult> (HttpContext c, Limits v, ShelterDb db) =>
{
    if (!Is(c,"admin")) return Results.StatusCode(403);
    if (v.MinCelsius < -50 || v.MaxCelsius > 80 || v.MinCelsius >= v.MaxCelsius ||
        decimal.Round(v.MinCelsius,2)!=v.MinCelsius || decimal.Round(v.MaxCelsius,2)!=v.MaxCelsius)
        return Bad("Потрібні коректні межі температури");
    var s = await db.Set<Settings>().SingleAsync();
    s.MinCelsius = v.MinCelsius; s.MaxCelsius = v.MaxCelsius;
    Log(db, Actor(c), "settings.update", $"{v.MinCelsius}..{v.MaxCelsius}");
    await db.SaveChangesAsync(); return Results.Ok(s);
});
admin.MapGet("/audit", async Task<IResult> (HttpContext c, ShelterDb db) =>
    Is(c,"admin") ? Results.Ok(await db.Set<Audit>().OrderByDescending(x=>x.Id).Take(100).ToListAsync()) : Results.StatusCode(403));

Read<Animal>("animals"); Read<Enclosure>("enclosures"); Read<Stay>("stays");
Read<Sensor>("sensors"); Read<Reading>("readings"); Read<Observation>("observations");
Read<Alert>("alerts");

app.MapPost("/api/animals", async Task<IResult>(HttpContext c, AnimalInput v, ShelterDb db) =>
{
    if (!Staff(c)) return Results.StatusCode(403);
    if (!ValidText(v.Name,60) || !ValidText(v.Species,40)) return Bad("Кличка та вид обов’язкові");
    var a = new Animal { Name=v.Name.Trim(), Species=v.Species.Trim() };
    return await Add(db,c,a,"animals");
});
app.MapPut("/api/animals/{id:int}/archive", async Task<IResult>(HttpContext c,int id,ShelterDb db) =>
{
    if (!Staff(c)) return Results.StatusCode(403);
    var a=await db.FindAsync<Animal>(id);
    if(a is null) return Results.NotFound();
    if(await db.Set<Stay>().AnyAsync(s=>s.AnimalId==id && s.End==null)) return Conflict("Тварина ще перебуває у вольєрі");
    a.Archived=true; Log(db,Actor(c),"animal.archive",id.ToString()); await db.SaveChangesAsync();
    return Results.Ok(a);
});
app.MapPost("/api/enclosures", async Task<IResult>(HttpContext c, EnclosureInput v,ShelterDb db) =>
{
    if(!Staff(c)) return Results.StatusCode(403);
    if(!ValidText(v.Code,24)||v.Capacity<1||v.Capacity>100) return Bad("Код та місткість 1–100");
    return await Add(db,c,new Enclosure {Code=v.Code.Trim(), Capacity=v.Capacity},"enclosures");
});
app.MapPost("/api/sensors", async Task<IResult>(HttpContext c, SensorInput v,ShelterDb db) =>
{
    if(!Is(c,"admin")) return Results.StatusCode(403);
    if(!ValidText(v.Serial,32)) return Bad("Серійний номер обов’язковий");
    if(await db.FindAsync<Enclosure>(v.EnclosureId) is null) return Results.NotFound();
    return await Add(db,c,new Sensor{EnclosureId=v.EnclosureId,Serial=v.Serial.Trim()},"sensors");
});
app.MapPost("/api/stays/move", async Task<IResult>(HttpContext c, MoveInput v,ShelterDb db) =>
{
    if(!Staff(c)) return Results.StatusCode(403);
    var animal=await db.FindAsync<Animal>(v.AnimalId);
    var enclosure=await db.FindAsync<Enclosure>(v.EnclosureId);
    if(animal is null || enclosure is null) return Results.NotFound();
    if(animal.Archived) return Conflict("Тварину архівовано");
    var now=DateTime.UtcNow;
    var old=await db.Set<Stay>().SingleOrDefaultAsync(x=>x.AnimalId==v.AnimalId && x.End==null);
    if(old?.EnclosureId==v.EnclosureId) return Conflict("Вже в цьому вольєрі");
    var occupied=await db.Set<Stay>().CountAsync(x=>x.EnclosureId==v.EnclosureId && x.End==null);
    if(!BusinessRules.HasSpace(occupied,enclosure.Capacity)) return Conflict("Вольєр заповнений");
    if(old is not null) old.End=now;
    var stay=new Stay{AnimalId=v.AnimalId,EnclosureId=v.EnclosureId,Start=now};
    db.Add(stay); Log(db,Actor(c),"stay.move",$"{v.AnimalId} -> {v.EnclosureId}");
    await db.SaveChangesAsync(); return Results.Created($"/api/stays/{stay.Id}",stay);
});
app.MapPut("/api/stays/{id:int}/close", async Task<IResult>(HttpContext c,int id,ShelterDb db) =>
{
    if(!Staff(c)) return Results.StatusCode(403);
    var s=await db.FindAsync<Stay>(id); if(s is null) return Results.NotFound();
    if(s.End is not null) return Conflict("Період уже закритий");
    s.End=DateTime.UtcNow; Log(db,Actor(c),"stay.close",id.ToString()); await db.SaveChangesAsync(); return Results.Ok(s);
});

app.MapPost("/api/readings", async Task<IResult>(HttpContext c, ReadingInput v,ShelterDb db) =>
{
    if(!Is(c,"device","admin")) return Results.StatusCode(403);
    if(v.MeasuredAt.Kind!=DateTimeKind.Utc || v.MeasuredAt>DateTime.UtcNow.AddMinutes(1) ||
        v.Celsius < -50 || v.Celsius > 80 || decimal.Round(v.Celsius,2)!=v.Celsius) return Bad("Потрібні час UTC та температура -50..80");
    var sensor=await db.FindAsync<Sensor>(v.SensorId); if(sensor is null) return Results.NotFound();
    if(await db.Set<Reading>().AnyAsync(x=>x.SensorId==v.SensorId && x.MeasuredAt==v.MeasuredAt)) return Conflict("Повторне вимірювання");
    await using var tx=await db.Database.BeginTransactionAsync();
    var (r,abnormal)=await SaveReading(db,c,sensor,v);
    await db.SaveChangesAsync();
    await tx.CommitAsync();
    return Results.Created($"/api/readings/{r.Id}",new {reading=r,abnormal});
});

// Обидва маршрути використовують одну перевірку меж та створюють однакові оповіщення.
static async Task<(Reading,bool)> SaveReading(ShelterDb db,HttpContext c,Sensor sensor,ReadingInput v)
{
    var r=new Reading{SensorId=v.SensorId,MeasuredAt=v.MeasuredAt,Celsius=v.Celsius};
    var limits=await db.Set<Settings>().SingleAsync();
    db.Add(r);
    await db.SaveChangesAsync();
    var abnormal=BusinessRules.IsOutside(v.Celsius,limits.MinCelsius,limits.MaxCelsius);
    if(abnormal) db.Add(new Alert{ReadingId=r.Id,EnclosureId=sensor.EnclosureId,
        CreatedAt=DateTime.UtcNow,Message="Температура поза налаштованими межами"});
    Log(db,Actor(c),"reading.create",r.Id.ToString());
    return (r,abnormal);
}

app.MapPost("/api/iot/register",async Task<IResult>(HttpContext c,Registration v,ShelterDb db)=>{
    if(!Is(c,"admin"))return Results.StatusCode(403);
    if(!ValidText(v.Code,24)||!ValidText(v.Serial,32))return Bad("Перевірте код і номер");
    await using var tx=await db.Database.BeginTransactionAsync();
    var enc=new Enclosure{Code=v.Code.Trim(),Capacity=1};
    db.Add(enc);await db.SaveChangesAsync();
    var sensor=new Sensor{Serial=v.Serial.Trim(),EnclosureId=enc.Id};
    db.Add(sensor);Log(db,Actor(c),"iot.register",enc.Code+" "+sensor.Serial);
    await db.SaveChangesAsync();await tx.CommitAsync();
    return Results.Created($"/api/sensors/{sensor.Id}",new {sensor.Id});
});
app.MapGet("/api/iot/sensors",async Task<IResult>(HttpContext c,ShelterDb db)=>{
    if(!Is(c,"admin","staff","device"))return Results.StatusCode(403);
    return Results.Ok(await (from s in db.Set<Sensor>() join e in db.Set<Enclosure>()
        on s.EnclosureId equals e.Id orderby s.Id select new {s.Id,s.Serial,e.Code}).ToListAsync());
});
app.MapGet("/api/iot/events",async Task<IResult>(int sensorId,HttpContext c,ShelterDb db)=>{
    if(!Is(c,"admin","staff","device"))return Results.StatusCode(403);
    return Results.Ok(await db.Set<IotEvent>().AsNoTracking().Where(e=>e.SensorId==sensorId)
        .OrderByDescending(e=>e.MeasuredAt).Take(30).Select(e=>new {e.Id,e.SensorId,e.MeasuredAt,e.Type,
          e.Humidity,e.Water,e.Duration,e.Abnormal,e.ReadingId,Celsius=e.Reading==null?(decimal?)null:e.Reading.Celsius}).ToListAsync());
});
app.MapPost("/api/iot/events",async Task<IResult>(Packet p,HttpContext c,ShelterDb db)=>{
    if(!Is(c,"admin","device"))return Results.StatusCode(403);
    if(!IoT.Valid(p))return Bad("Перевірте дані вузла");
    var old=await db.Set<IotEvent>().Include(e=>e.Reading).FirstOrDefaultAsync(e=>e.Id==p.Id);
    if(old!=null){
        if(old.Id!=p.Id || old.SensorId!=p.SensorId || old.Type!=p.Type ||
           old.MeasuredAt.Ticks/10!=p.MeasuredAt.Ticks/10 || old.Water!=p.Water ||
           old.Humidity!=p.Humidity || old.Duration!=p.Duration || old.Reading?.Celsius!=p.Celsius)
           return Conflict("Ідентифікатор події вже використано");
        return Results.Ok(new {old.Id,old.ReadingId,old.Abnormal,duplicate=true});
    }
    var sensor=await db.FindAsync<Sensor>(p.SensorId);
    if(sensor==null)return Results.NotFound();
    await using var tx=await db.Database.BeginTransactionAsync();
    var item=new IotEvent{Id=p.Id,SensorId=p.SensorId,Type=p.Type,MeasuredAt=p.MeasuredAt,
        Humidity=p.Humidity,Water=p.Water,Duration=p.Duration};
    if(p.Type=="sample"){
        if(await db.Set<Reading>().AnyAsync(x=>x.SensorId==p.SensorId && x.MeasuredAt==p.MeasuredAt))
            return Conflict("Повторне вимірювання");
        var (r,abnormal)=await SaveReading(db,c,sensor,new ReadingInput(p.SensorId,p.MeasuredAt,p.Celsius!.Value));
        item.ReadingId=r.Id;
        item.Abnormal=abnormal;
    }
    db.Add(item);
    Log(db,Actor(c),"iot."+p.Type,p.Id);
    await db.SaveChangesAsync();
    await tx.CommitAsync();
    return Results.Created($"/api/iot/events?sensorId={p.SensorId}",new {item.Id,item.ReadingId,item.Abnormal});
});
app.MapPut("/api/alerts/{id:int}/resolve", async Task<IResult>(HttpContext c,int id,ShelterDb db) =>
{
    if(!Staff(c)) return Results.StatusCode(403);
    var a=await db.FindAsync<Alert>(id); if(a is null) return Results.NotFound();
    a.Resolved=true; Log(db,Actor(c),"alert.resolve",id.ToString()); await db.SaveChangesAsync(); return Results.Ok(a);
});
app.MapPost("/api/observations", async Task<IResult>(HttpContext c, ObservationInput v,ShelterDb db) =>
{
    if(!Is(c,"admin","staff","volunteer")) return Results.StatusCode(403);
    if(!ValidText(v.Note,500)) return Bad("Потрібна нотатка");
    var stay=await db.FindAsync<Stay>(v.StayId); if(stay is null) return Results.NotFound();
    if(stay.End is not null) return Conflict("Період закритий");
    return await Add(db,c,new Observation{StayId=v.StayId,Note=v.Note.Trim(),Author=Actor(c).Login,CreatedAt=DateTime.UtcNow},"observations");
});
app.MapGet("/api/tasks", async Task<IResult>(HttpContext c,ShelterDb db) =>
{
    if(!Is(c,"admin","staff","volunteer")) return Results.StatusCode(403);
    var q=db.Set<CareTask>().AsQueryable();
    if(Is(c,"volunteer")) { var actorId=Actor(c).Id; q=q.Where(x=>x.AssigneeId==actorId); }
    return Results.Ok(await q.OrderBy(x=>x.DueAt).ToListAsync());
});
app.MapGet("/api/tasks/{id:int}", async Task<IResult>(HttpContext c,int id,ShelterDb db) =>
{
    if(!Is(c,"admin","staff","volunteer")) return Results.StatusCode(403);
    var t=await db.FindAsync<CareTask>(id);
    if(t is null) return Results.NotFound();
    if(Is(c,"volunteer")&&t.AssigneeId!=Actor(c).Id) return Results.StatusCode(403);
    return Results.Ok(t);
});
app.MapPost("/api/tasks", async Task<IResult>(HttpContext c,TaskInput v,ShelterDb db) =>
{
    if(!Staff(c)) return Results.StatusCode(403);
    if(!ValidText(v.Title,120)||v.DueAt.Kind!=DateTimeKind.Utc||v.DueAt<=DateTime.UtcNow) return Bad("Назва та майбутній термін UTC");
    var stay=await db.FindAsync<Stay>(v.StayId); var assignee=await db.FindAsync<Account>(v.AssigneeId);
    if(stay is null || assignee is null) return Results.NotFound();
    if(stay.End is not null || !assignee.Active || assignee.Role is not ("staff" or "volunteer")) return Conflict("Період закритий або виконавець недоступний");
    return await Add(db,c,new CareTask{StayId=v.StayId,Title=v.Title.Trim(),AssigneeId=v.AssigneeId,DueAt=v.DueAt,Done=false},"tasks");
});
app.MapPut("/api/tasks/{id:int}/complete", async Task<IResult>(HttpContext c,int id,ShelterDb db) =>
{
    if(!Is(c,"admin","staff","volunteer")) return Results.StatusCode(403);
    var t=await db.FindAsync<CareTask>(id); if(t is null) return Results.NotFound();
    if(!Staff(c)&&t.AssigneeId!=Actor(c).Id) return Results.StatusCode(403);
    if(t.Done) return Conflict("Завдання вже виконано");
    t.Done=true; t.DoneAt=DateTime.UtcNow; Log(db,Actor(c),"task.complete",id.ToString()); await db.SaveChangesAsync(); return Results.Ok(t);
});
app.MapPut("/api/tasks/{id:int}/confirm", async Task<IResult>(HttpContext c,int id,ShelterDb db) =>
{
    if(!Staff(c)) return Results.StatusCode(403);
    var t=await db.FindAsync<CareTask>(id); if(t is null) return Results.NotFound();
    if(!t.Done||t.ConfirmedAt is not null) return Conflict("Потрібне виконане непідтверджене завдання");
    t.ConfirmedAt=DateTime.UtcNow; Log(db,Actor(c),"task.confirm",id.ToString()); await db.SaveChangesAsync(); return Results.Ok(t);
});
app.MapGet("/api/monitoring/queue", async Task<IResult>(HttpContext c,ShelterDb db) =>
{
    if(!Staff(c)) return Results.StatusCode(403);
    var now=DateTime.UtcNow;
    return Results.Ok(new {
        overdue=await db.Set<CareTask>().Where(x=>!x.Done&&x.DueAt<now).ToListAsync(),
        unconfirmed=await db.Set<CareTask>().Where(x=>x.Done&&x.ConfirmedAt==null).ToListAsync(),
        alerts=await db.Set<Alert>().Where(x=>!x.Resolved).ToListAsync()
    });
});
app.MapGet("/api/monitoring/animals/{id:int}", async Task<IResult>(HttpContext c,int id,ShelterDb db) =>
{
    if(!Staff(c)) return Results.StatusCode(403);
    if(await db.FindAsync<Animal>(id) is null) return Results.NotFound();
    var readings=await (from s in db.Set<Stay>() join sensor in db.Set<Sensor>() on s.EnclosureId equals sensor.EnclosureId
        join r in db.Set<Reading>() on sensor.Id equals r.SensorId
        where s.AnimalId==id && r.MeasuredAt>=s.Start && (s.End==null||r.MeasuredAt<s.End)
        select r).ToListAsync();
    var values=readings.Select(x=>x.Celsius).ToList();
    var tasks=await (from t in db.Set<CareTask>() join s in db.Set<Stay>() on t.StayId equals s.Id where s.AnimalId==id select t).ToListAsync();
    var done=tasks.Where(t=>t.DoneAt.HasValue).ToList();
    var summary=BusinessRules.Temperature(values);
    return Results.Ok(new {count=values.Count,min=summary.Min,max=summary.Max,average=summary.Average,
        completed=done.Count,onTimePercent=BusinessRules.OnTimePercent(done.Count(t=>t.DoneAt<=t.DueAt),done.Count),
        readingIds=readings.Select(x=>x.Id)});
});
app.MapGet("/health", async Task<IResult> (ShelterDb db) =>
    await db.Set<Settings>().AnyAsync() ? Results.Ok(new { status = "ready" }) : Results.StatusCode(503));
app.Run();

void Read<T>(string resource) where T:Record
{
    app.MapGet("/api/"+resource, async Task<IResult>(HttpContext c,ShelterDb db) =>
        Is(c,"admin","staff") ? Results.Ok(await db.Set<T>().AsNoTracking().OrderBy(x=>x.Id).ToListAsync()) : Results.StatusCode(403));
    app.MapGet("/api/"+resource+"/{id:int}", async Task<IResult>(HttpContext c,int id,ShelterDb db) =>
    {
        if(!Staff(c)) return Results.StatusCode(403);
        return await db.FindAsync<T>(id) is T item ? Results.Ok(item) : Results.NotFound();
    });
}
static async Task<IResult> Add<T>(ShelterDb db,HttpContext c,T item,string resource) where T:Record
{
    db.Add(item); Log(db,Actor(c),resource+".create",resource);
    await db.SaveChangesAsync(); return Results.Created($"/api/{resource}/{item.Id}",item);
}
static Account Actor(HttpContext c)=>(Account)c.Items["actor"]!;
static bool Is(HttpContext c,params string[] roles)=>roles.Contains(Actor(c).Role);
static bool Staff(HttpContext c)=>Is(c,"admin","staff");
static bool ValidRole(string role)=>role is "admin" or "staff" or "volunteer" or "device";
static bool ValidText(string? value,int n)=>!string.IsNullOrWhiteSpace(value)&&value.Trim().Length<=n;
static object Public(Account u)=>new {u.Id,u.Login,u.Role,u.Active};
static string Digest(string v)=>Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(v)));
static IResult Bad(string s)=>Results.BadRequest(new {error=s});
static IResult Conflict(string s)=>Results.Conflict(new {error=s});
static void Log(ShelterDb db,Account actor,string action,string detail)=>db.Add(new Audit{At=DateTime.UtcNow,Actor=actor.Login,Action=action,Detail=detail});

record Credentials(string Login,string Password);
record NewUser(string Login,string Password,string Role);
record UserUpdate(string Role,bool Active);
record Limits(decimal MinCelsius,decimal MaxCelsius);
record AnimalInput(string Name,string Species);
record EnclosureInput(string Code,int Capacity);
record SensorInput(int EnclosureId,string Serial);
record MoveInput(int AnimalId,int EnclosureId);
record ReadingInput(int SensorId,DateTime MeasuredAt,decimal Celsius);
record ObservationInput(int StayId,string Note);
record TaskInput(int StayId,string Title,int AssigneeId,DateTime DueAt);

record Registration(string Code,string Serial);
