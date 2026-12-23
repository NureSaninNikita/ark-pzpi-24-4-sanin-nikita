using Microsoft.EntityFrameworkCore;

public class ShelterDb(DbContextOptions<ShelterDb> options) : DbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Properties<DateTime>().HaveConversion<UtcConverter>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Animal>();
        b.Entity<Account>();
        b.Entity<Settings>();
        b.Entity<Audit>();
        b.Entity<Alert>().HasOne<Reading>().WithMany().HasForeignKey(x => x.ReadingId);
        b.Entity<Alert>().HasOne<Enclosure>().WithMany().HasForeignKey(x => x.EnclosureId);
        b.Entity<CareTask>().HasOne<Account>().WithMany().HasForeignKey(x => x.AssigneeId);
        b.Entity<Stay>().HasOne<Animal>().WithMany().HasForeignKey(x => x.AnimalId);
        b.Entity<Stay>().HasOne<Enclosure>().WithMany().HasForeignKey(x => x.EnclosureId);
        b.Entity<Observation>().HasOne<Stay>().WithMany().HasForeignKey(x => x.StayId);
        b.Entity<CareTask>().HasOne<Stay>().WithMany().HasForeignKey(x => x.StayId);
        b.Entity<Sensor>().HasOne<Enclosure>().WithMany().HasForeignKey(x => x.EnclosureId);
        b.Entity<Reading>().HasOne<Sensor>().WithMany().HasForeignKey(x => x.SensorId);
        b.Entity<IotEvent>().HasOne<Sensor>().WithMany().HasForeignKey(x=>x.SensorId);
        b.Entity<IotEvent>().HasIndex(x=>new {x.SensorId,x.MeasuredAt});
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        b.Entity<Stay>().ToTable(t => t.HasCheckConstraint("ck_period", "`End` IS NULL OR `End` > `Start`"));
        b.Entity<Reading>().ToTable(t => t.HasCheckConstraint("ck_temp", "`Celsius` BETWEEN -50 AND 80"));
    }
}

public sealed class UtcConverter() :
    Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
        value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
