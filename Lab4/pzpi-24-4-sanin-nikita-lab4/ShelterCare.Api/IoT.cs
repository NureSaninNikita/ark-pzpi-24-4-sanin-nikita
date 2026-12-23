using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

public record Packet(string Id, int SensorId, DateTime MeasuredAt, string Type,
    decimal? Celsius, decimal? Humidity, int? Water, long? Duration);

public class IotEvent
{
    [Key,MaxLength(80)] public required string Id {get;set;}
    public int SensorId {get;set;}
    public DateTime MeasuredAt {get;set;}
    [MaxLength(12)] public required string Type {get;set;}
    [Precision(5,2)] public decimal? Humidity {get;set;}
    public int? Water {get;set;}
    public long? Duration {get;set;}
    public int? ReadingId {get;set;}
    public Reading? Reading {get;set;}
    public bool Abnormal {get;set;}
}

public static class IoT
{
    // EnsureCreated не розширює наявну базу ЛР3. Додаємо лише нову таблицю.
    public const string Upgrade = """
        CREATE TABLE IF NOT EXISTS IotEvent (
          Id varchar(80) NOT NULL PRIMARY KEY,
          SensorId int NOT NULL,
          MeasuredAt datetime(6) NOT NULL,
          Type varchar(12) NOT NULL,
          Humidity decimal(5,2) NULL,
          Water int NULL,
          Duration bigint NULL,
          ReadingId int NULL,
          Abnormal tinyint(1) NOT NULL,
          INDEX ix_iot_time (SensorId,MeasuredAt),
          FOREIGN KEY (SensorId) REFERENCES Sensor(Id),
          FOREIGN KEY (ReadingId) REFERENCES Reading(Id)
        ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4
        """;

    public static bool Valid(Packet p)
    {
        if(string.IsNullOrWhiteSpace(p.Id) || p.Id.Length>80 || p.SensorId<1 ||
           p.MeasuredAt.Kind!=DateTimeKind.Utc || p.MeasuredAt>DateTime.UtcNow.AddMinutes(1)
           || p.MeasuredAt.Year<2000) return false;
        if(p.Type=="sample")
            return p.Celsius is >= -50 and <= 80 && p.Humidity is >= 0 and <= 100
                && decimal.Round(p.Celsius.Value,2)==p.Celsius
                && decimal.Round(p.Humidity.Value,2)==p.Humidity
                && p.Water is >=0 && p.Duration==null;
        if(p.Celsius!=null || p.Humidity!=null || p.Water!=null) return false;
        return p.Type=="close" ? p.Duration is >=0 :
            (p.Type=="call" || p.Type=="open") && p.Duration==null;
    }
}
