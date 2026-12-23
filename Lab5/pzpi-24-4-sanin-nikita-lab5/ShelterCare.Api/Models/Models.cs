using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

public abstract class Record
{
    public int Id { get; set; }
}

public class Animal : Record
{
    [Required, MaxLength(60)] public required string Name { get; set; }
    [Required, MaxLength(40)] public required string Species { get; set; }
    public bool Archived { get; set; }
}

[Index(nameof(Code), IsUnique = true)]
public class Enclosure : Record
{
    [Required, MaxLength(24)] public required string Code { get; set; }
    public int Capacity { get; set; } = 1;
}

public class Stay : Record
{
    public required int AnimalId { get; set; }
    public required int EnclosureId { get; set; }
    public required DateTime Start { get; set; }
    public DateTime? End { get; set; }
}

public class Observation : Record
{
    public required int StayId { get; set; }
    [Required, MaxLength(500)] public required string Note { get; set; }
    [MaxLength(60)] public string Author { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class CareTask : Record
{
    public required int StayId { get; set; }
    [Required, MaxLength(120)] public required string Title { get; set; }
    public required bool Done { get; set; }
    public DateTime DueAt { get; set; }
    public int AssigneeId { get; set; }
    public DateTime? DoneAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }
}

[Index(nameof(Serial), IsUnique = true)]
public class Sensor : Record
{
    public required int EnclosureId { get; set; }
    [Required, MaxLength(32)] public required string Serial { get; set; }
}

[Index(nameof(SensorId), nameof(MeasuredAt), IsUnique = true)]
public class Reading : Record
{
    public required int SensorId { get; set; }
    public required DateTime MeasuredAt { get; set; }
    [Range(-50, 80), Precision(5,2)] public required decimal Celsius { get; set; }
}

[Index(nameof(Login), IsUnique = true)]
public class Account : Record
{
    [MaxLength(60)] public required string Login { get; set; }
    [MaxLength(500)] public required string PasswordHash { get; set; }
    [MaxLength(20)] public required string Role { get; set; }
    public bool Active { get; set; } = true;
}

public class Settings : Record
{
    [Precision(5,2)] public decimal MinCelsius { get; set; } = 18;
    [Precision(5,2)] public decimal MaxCelsius { get; set; } = 27;
}

public class Audit : Record
{
    public DateTime At { get; set; }
    [MaxLength(60)] public required string Actor { get; set; }
    [MaxLength(80)] public required string Action { get; set; }
    [MaxLength(200)] public required string Detail { get; set; }
}

public class Alert : Record
{
    public int ReadingId { get; set; }
    public int EnclosureId { get; set; }
    [MaxLength(100)] public required string Message { get; set; }
    public bool Resolved { get; set; }
    public DateTime CreatedAt { get; set; }
}
