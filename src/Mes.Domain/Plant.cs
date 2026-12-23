using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace Mes.Domain;
public abstract class PlantEntity : AuditedAggregateRoot<Guid>,IMultiTenant
{
    public Guid? TenantId {get;private set;}
    protected PlantEntity(){}
    protected PlantEntity(Guid tenant):base(Guid.NewGuid())=>TenantId=tenant;
    public static void Rule(bool test,string message)
    {
        if(!test) throw new UserFriendlyException(message,code:MesErrors.Rule);
    }
    public void Check(string? stamp)
    {
        if(stamp!=ConcurrencyStamp)throw new UserFriendlyException("记录已更新，请重新加载。",code:MesErrors.Conflict);
    }
}

public class Slot:PlantEntity
{
    public Guid OrderId {get;private set;}
    public int Step {get;private set;}
    public string Machine {get;private set;}="";
    public DateTime Start {get;private set;}
    public DateTime End {get;private set;}
    public string Planner {get;private set;}="";
    protected Slot(){}
    public Slot(Guid tenant,Guid order,int step,string machine):base(tenant)
        =>(OrderId,Step,Machine)=(order,step,machine);
    public void Move(DateTime start,DateTime end,string actor)
    {
        Rule(start<end&&start.Kind==DateTimeKind.Utc&&end.Kind==DateTimeKind.Utc,"排程时间无效。");
        (Start,End,Planner)=(start,end,actor);
    }
}

public class Rate:PlantEntity
{
    public string Center {get;private set;}="";
    public decimal Labor {get;private set;}
    public decimal Overhead {get;private set;}
    public DateOnly From {get;private set;}
    public DateOnly? Until {get;private set;}
    protected Rate(){}
    public Rate(Guid tenant,string center):base(tenant)=>Center=center;
    public void Set(decimal labor,decimal overhead,DateOnly from,DateOnly? until)
    {
        Rule(labor>=0 && overhead>=0 && from!=default && (until==null||until>=from),"费率不得为负，失效日期不能早于生效日。");
        (Labor,Overhead,From,Until)=(labor,overhead,from,until);
    }
}

public class Stop:PlantEntity
{
    public string Machine {get;private set;}="";
    public DateTime Start {get;private set;}
    public DateTime End {get;private set;}
    public string Reason {get;private set;}="";
    public string Operator {get;private set;}="";
    protected Stop(){}
    public Stop(Guid tenant,string machine,DateTime start,DateTime end,string reason,string actor):base(tenant)
    {
        Rule(start<end&&start.Kind==DateTimeKind.Utc&&end.Kind==DateTimeKind.Utc&&!string.IsNullOrWhiteSpace(reason),"停机时段或原因无效。");
        (Machine,Start,End,Reason,Operator)=(machine,start,end,reason,actor);
    }
}

public class Finding:PlantEntity
{
    public Guid OrderId {get;private set;}
    public int Step {get;private set;}
    public int Quantity {get;private set;}
    public string Issue {get;private set;}="";
    public string Category {get;private set;}="";
    public string Owner {get;private set;}="";
    public string Reporter {get;private set;}="";
    public string Cause {get;private set;}="";
    public string Resolution {get;private set;}="";
    public DateOnly? Due {get;private set;}
    public DateTime? Closed {get;private set;}
    protected Finding(){}
    public Finding(Guid tenant,WorkOrder order,int qty,string issue,string actor):base(tenant)
    {
        Rule(qty>0&&qty<=order.Target&&!string.IsNullOrWhiteSpace(issue),"请核对不良数量及描述。");
        (OrderId,Step,Quantity,Issue,Reporter)=(order.Id,order.Step,qty,issue,actor);
        Category="待分类";
    }
    public void Assign(string category,string owner,string cause,string resolution,DateOnly? due,bool close)
    {
        Rule(Closed==null,"已结案，不能重复处理。");
        Rule(!string.IsNullOrWhiteSpace(category)&&!string.IsNullOrWhiteSpace(owner),"请指定分类和负责人。");
        if(close){
            Rule(!string.IsNullOrWhiteSpace(cause)&&!string.IsNullOrWhiteSpace(resolution),"结案需要原因分析和纠正措施。");
            Closed=DateTime.UtcNow;
        }
        (Category,Owner,Cause,Resolution,Due)=(category,owner,cause,resolution,due);
    }
}

public class Specification:PlantEntity
{
    public string Route {get;private set;}="";
    public int Step {get;private set;}
    public string Item {get;private set;}="";
    public string Unit {get;private set;}="";
    public decimal Min {get;private set;}
    public decimal Max {get;private set;}
    public bool Active {get;private set;}=true;
    protected Specification(){}
    public Specification(Guid tenant,string route,int step,string item,string unit,decimal min,decimal max):base(tenant)
    {
        Rule(max>=min&&!string.IsNullOrWhiteSpace(item)&&!string.IsNullOrWhiteSpace(unit),"请核对检验项目、单位与上下限。");
        (Route,Step,Item,Unit,Min,Max)=(route,step,item,unit,min,max);
    }
    public void Retire()=>Active=false;
}

public class Reading:PlantEntity
{
    public Guid OrderId {get;private set;}
    public Guid SpecId {get;private set;}
    public int Step {get;private set;}
    public int Revision {get;private set;}
    public decimal Value {get;private set;}
    public bool Pass {get;private set;}
    public string Inspector {get;private set;}="";
    protected Reading(){}
    public Reading(Guid tenant,WorkOrder order,Specification spec,decimal value,string actor,bool? applicable=null):base(tenant)
    {
        Rule(order.Phase==Phase.Inspection && (applicable??spec.Active) && spec.Route==order.Route && spec.Step==order.Step,"当前工序不能使用此检验规格。");
        (OrderId,SpecId,Step,Revision,Value,Inspector)=(order.Id,spec.Id,order.Step,order.Revision,value,actor);
        Pass=value>=spec.Min&&value<=spec.Max;
    }
}
