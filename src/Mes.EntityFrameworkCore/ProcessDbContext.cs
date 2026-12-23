using Mes.Domain;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;
namespace Mes.Infrastructure;

public class ProcessDbContext(DbContextOptions<ProcessDbContext> options):AbpDbContext<ProcessDbContext>(options)
{
    public DbSet<ProcessRecord> ProcessRecords=>Set<ProcessRecord>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<ProcessRecord>(e=>{
            e.ConfigureByConvention();
            e.HasIndex(x=>new{x.TenantId,x.Kind,x.Number}).IsUnique();
            e.HasIndex(x=>new{x.TenantId,x.Subject,x.CreationTime});
        });
    }
    public async Task BootstrapAsync()
    {
        var exists=await Database.SqlQueryRaw<int>("""SELECT count(*)::int AS "Value" FROM information_schema.tables WHERE table_schema='public' AND table_name='ProcessRecords'""").SingleAsync();
        if(exists==0)await Database.ExecuteSqlRawAsync(Database.GenerateCreateScript());
    }
}
