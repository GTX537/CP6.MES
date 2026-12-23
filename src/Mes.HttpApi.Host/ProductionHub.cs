using Mes.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

[Authorize]
public class ProductionHub(ICurrentTenant tenant):Hub
{
    public override async Task OnConnectedAsync()
    {
        if(tenant.Id is not Guid id){Context.Abort();return;}
        await Groups.AddToGroupAsync(Context.ConnectionId,id.ToString("N"));
        await base.OnConnectedAsync();
    }
}

// No customer or work-order payload is pushed. The next HTTP read rechecks tenant and user status.
public class ProductionUpdates(IHubContext<ProductionHub> hub,IUnitOfWorkManager units,ILogger<ProductionUpdates> logger)
    :ILocalEventHandler<OrderChanged>,ITransientDependency
{
    public Task HandleEventAsync(OrderChanged e)
    {
        units.Current!.OnCompleted(async ()=>{
            try {await hub.Clients.Group(e.Tenant.ToString("N")).SendAsync("ProductionChanged");}
            catch(Exception ex){logger.LogWarning(ex,"Could not notify control tower");}
        });
        return Task.CompletedTask;
    }
}
