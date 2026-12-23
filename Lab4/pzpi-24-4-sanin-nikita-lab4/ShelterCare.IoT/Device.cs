namespace ShelterCare.IoT;

public record Config(int Zero=1000, decimal Scale=10, decimal Tare=150, int Interval=10, string Ssid="ShelterNet")
{
    public bool Valid() => Zero is >= -10000000 and <= 10000000
        && Scale is >= 0.01m and <= 10000m && Tare is >= 0 and <= 5000
        && Interval is >= 2 and <= 3600 && !string.IsNullOrWhiteSpace(Ssid)
        && System.Text.Encoding.UTF8.GetByteCount(Ssid)<=32;
}

public record Event(string Id,int SensorId,DateTime MeasuredAt,string Type,
    decimal? Celsius=null,decimal? Humidity=null,int? Water=null,long? Duration=null,
    bool Abnormal=false,int? ReadingId=null);

public static class Device
{
    public static (int Median,int Water) Weigh(Config c,int[] raw)
    {
        if(!c.Valid() || raw.Length!=5 || raw.Any(x=>x is < -10000000 or > 10000000))
            throw new ArgumentException("Перевірте налаштування та п’ять відліків ваг.");
        int median=raw.Order().ElementAt(2);
        decimal gross=(median-c.Zero)/c.Scale;
        int water=(int)Math.Max(0,Math.Round(gross-c.Tare,MidpointRounding.AwayFromZero));
        return (median,water);
    }

    public static bool Climate(decimal t,decimal h) =>
        t is >= -50 and <= 80 && h is >= 0 and <= 100 &&
        decimal.Round(t,2)==t && decimal.Round(h,2)==h;

    public static Event Create(int sensor,string type) =>
        new(Guid.NewGuid().ToString("N"),sensor,DateTime.UtcNow,type);
}

public class Contact
{
    public bool Open {get;private set;}
    bool raw;
    long changed,opened;
    public long? Update(bool value,long now)
    {
        if(raw!=value){raw=value;changed=now;}
        if(value==Open || now-changed<50)return null;
        Open=value;
        if(Open)opened=now;
        return now-opened;
    }
}
