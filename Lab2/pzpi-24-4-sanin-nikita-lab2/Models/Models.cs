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
}

[Index(nameof(Code), IsUnique = true)]
public class Enclosure : Record
{
    [Required, MaxLength(24)] public required string Code { get; set; }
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
}

public class CareTask : Record
{
    public required int StayId { get; set; }
    [Required, MaxLength(120)] public required string Title { get; set; }
    public required bool Done { get; set; }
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
