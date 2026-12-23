using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus;

namespace Mes.Domain;

public class Journal : Entity<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid OrderId { get; private set; }
    public int Revision { get; private set; }
    public string Action { get; private set; } = "";
    public string Actor { get; private set; } = "";
    public int Good { get; private set; }
    public int Defect { get; private set; }
    public DateTime At { get; private set; }
    public int Step {get;private set;}
    public string Machine {get;private set;}="";
    public string Lot {get;private set;}="";
    public string Material {get;private set;}="";
    public string Note {get;private set;}="";
    public decimal Qty {get;private set;}
    public int Scheduled {get;private set;}
    public int Runtime {get;private set;}
    public int Cycle {get;private set;}
    public int Total {get;private set;}
    public int FirstPass {get;private set;}
    protected Journal() {}
    public Journal(OrderChanged e) : base(Guid.NewGuid())
    {
        TenantId=e.Tenant; OrderId=e.OrderId; Revision=e.Revision;
        var c=e.Input;
        Step=e.Step; Machine=e.Machine; Cycle=e.Cycle; FirstPass=e.FirstPass; Total=e.Total;
        Note=c.Note; Material=c.Material; Lot=c.Lot.Trim(); Qty=c.Qty; Scheduled=c.Scheduled; Runtime=c.Runtime;
        Action=c.Action; Actor=e.Actor; Good=c.Good; Defect=c.Defect; At=DateTime.UtcNow;
    }
}

public class WriteJournal(IRepository<Journal, Guid> journals)
    : ILocalEventHandler<OrderChanged>, ITransientDependency
{
    public async Task HandleEventAsync(OrderChanged e) => await journals.InsertAsync(new Journal(e));
}
