using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Shelter")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Shelter");
builder.Services.AddDbContext<ShelterDb>(o => o.UseMySQL(connection));
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ShelterDb>();
    await db.Database.EnsureCreatedAsync();
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.Use(async (context, next) =>
{
    try { await next(); }
    catch (DbUpdateConcurrencyException)
    {
        await Results.Conflict(new { error = "Запис уже змінено або видалено" }).ExecuteAsync(context);
    }
    catch (DbUpdateException e) when (e.GetBaseException() is MySqlException { Number: 1062 or 1451 or 1452 })
    {
        await Results.Conflict(new { error = "Дублікат або порушення зовнішнього ключа" }).ExecuteAsync(context);
    }
});

MapCrud<Animal>("animals");
MapCrud<Enclosure>("enclosures");
MapCrud<Stay>("stays");
MapCrud<Observation>("observations");
MapCrud<CareTask>("tasks");
MapCrud<Sensor>("sensors");
MapCrud<Reading>("readings");
app.Run("http://127.0.0.1:5080");

void MapCrud<T>(string resource) where T : Record
{
    var group = app.MapGroup("/api/" + resource);
    group.MapGet("/", async (ShelterDb db) =>
        await db.Set<T>().AsNoTracking().OrderBy(x => x.Id).ToListAsync());

    group.MapGet("/{id:int}", async Task<IResult> (int id, ShelterDb db) =>
        await db.FindAsync<T>(id) is T item ? Results.Ok(item) : Results.NotFound());

    var createHandler = Create;
    group.MapPost("/", createHandler);

    async Task<IResult> Create(T item, ShelterDb db)
    {
        if (Validate(item) is string message)
            return Results.BadRequest(new { error = message });
        db.Add(item);
        await db.SaveChangesAsync();
        return Results.Created($"/api/{resource}/{item.Id}", item);
    }

    var replaceHandler = Replace;
    group.MapPut("/{id:int}", replaceHandler);

    async Task<IResult> Replace(int id, T item, ShelterDb db)
    {
        if (Validate(item) is string message)
            return Results.BadRequest(new { error = message });
        var current = await db.FindAsync<T>(id);
        if (current is null) return Results.NotFound();
        item.Id = id;
        db.Entry(current).CurrentValues.SetValues(item);
        await db.SaveChangesAsync();
        return Results.Ok(current);
    }

    group.MapDelete("/{id:int}", async Task<IResult> (int id, ShelterDb db) =>
    {
        var current = await db.FindAsync<T>(id);
        if (current is null) return Results.NotFound();
        db.Remove(current);
        await db.SaveChangesAsync();
        return Results.NoContent();
    });
}

static string? Validate(Record item)
{
    if (item.Id != 0) return "ID передається лише у шляху";
    var errors = new List<ValidationResult>();
    if (!Validator.TryValidateObject(item, new ValidationContext(item), errors, true))
        return errors[0].ErrorMessage;
    if (item is Stay s && (s.Start.Kind != DateTimeKind.Utc ||
        (s.End is DateTime end && (end.Kind != DateTimeKind.Utc || end <= s.Start))))
        return "Потрібні дати UTC та додатна тривалість";
    if (item is Reading r && (r.MeasuredAt.Kind != DateTimeKind.Utc ||
        decimal.Round(r.Celsius, 2) != r.Celsius))
        return "Укажіть час UTC та температуру з точністю до сотих";
    return null;
}
