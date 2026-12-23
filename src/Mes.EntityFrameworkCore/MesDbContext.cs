using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.TenantManagement.EntityFrameworkCore;
using Mes.Domain;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace Mes.Infrastructure;

public class MesDbContext(DbContextOptions<MesDbContext> options) : AbpDbContext<MesDbContext>(options)
{
    public DbSet<WorkOrder> Orders => Set<WorkOrder>();
    public DbSet<Journal> Journals => Set<Journal>();
    public DbSet<Master> Masters => Set<Master>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.ConfigureIdentity();
        b.ConfigureTenantManagement();
        b.Entity<Master>(m=>{m.ConfigureByConvention();m.HasIndex(x=>new{x.TenantId,x.Kind,x.Code}).IsUnique();});
        b.Entity<WorkOrder>(o => {
            o.ConfigureByConvention();
            o.Property(x => x.Revision).IsConcurrencyToken();
            o.HasIndex(x => new {x.TenantId, x.CreationTime});
        });
        b.Entity<Journal>(j => {
            j.ConfigureByConvention();
            j.HasIndex(x=>new{x.TenantId,x.Lot});
            j.HasIndex(x => new {x.TenantId,x.OrderId,x.Revision}).IsUnique();
        });
    }
}
