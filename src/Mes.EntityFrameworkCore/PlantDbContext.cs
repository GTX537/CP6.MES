using Mes.Domain;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace Mes.Infrastructure;

public class PlantDbContext(DbContextOptions<PlantDbContext> options):AbpDbContext<PlantDbContext>(options)
{
    public DbSet<Slot> Slots=>Set<Slot>();
    public DbSet<Stop> Stops=>Set<Stop>();
    public DbSet<Rate> Rates=>Set<Rate>();
    public DbSet<Finding> Findings=>Set<Finding>();
    public DbSet<Specification> Specifications=>Set<Specification>();
    public DbSet<Reading> Readings=>Set<Reading>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Slot>(x=>{x.ConfigureByConvention();x.HasIndex(v=>new{v.TenantId,v.OrderId,v.Step}).IsUnique();x.HasIndex(v=>new{v.TenantId,v.Machine,v.Start});});
        b.Entity<Rate>(x=>{x.ConfigureByConvention();x.HasIndex(v=>new{v.TenantId,v.Center,v.From}).IsUnique();});
        b.Entity<Stop>(x=>{x.ConfigureByConvention();x.HasIndex(v=>new{v.TenantId,v.Machine,v.Start});});
        b.Entity<Finding>(x=>{x.ConfigureByConvention();x.HasIndex(v=>new{v.TenantId,v.OrderId});});
        b.Entity<Specification>(x=>{x.ConfigureByConvention();x.HasIndex(v=>new{v.TenantId,v.Route,v.Step});});
        b.Entity<Reading>(x=>{x.ConfigureByConvention();x.HasIndex(v=>new{v.TenantId,v.OrderId,v.Revision,v.SpecId}).IsUnique();});
    }

    // Add only the new module's tables to the existing MES database.
    public async Task BootstrapAsync()
    {
        var exists=await Database.SqlQueryRaw<int>("""SELECT count(*)::int AS "Value" FROM information_schema.tables WHERE table_schema='public' AND table_name='Slots'""").SingleAsync();
        if(exists==0)await Database.ExecuteSqlRawAsync(Database.GenerateCreateScript());
    }
}
