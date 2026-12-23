using System.Text.Json;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace Mes.Domain;
public record OrderChanged(Guid OrderId, Guid Tenant, int Revision, Change Input, string Actor,int Step,string Machine,int Cycle,int FirstPass,int Total);

public class WorkOrder : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId {get;private set;}
    public string Product {get;private set;}="";
    public string Route {get;private set;}="";
    public string Snapshot {get;private set;}="";
    public int Plan {get;private set;}
    public int Target {get;private set;}
    public int Step {get;private set;}
    public int Good {get;private set;}
    public int Defect {get;private set;}
    public int FirstPass {get;private set;}
    public int Scrap {get;private set;}
    public Phase Phase {get;private set;}
    public int Revision {get;private set;}
    protected WorkOrder(){}
    static void Must(bool valid,string message)
    {
        if(!valid)throw new UserFriendlyException(message,code:MesErrors.Rule);
    }
    public WorkOrder(Guid tenant,string product,Master route,int plan,string actor):base(Guid.NewGuid())
    {
        Must(plan is >0 and <=1000000,"计划量范围 1–1000000 件。");
        TenantId=tenant;Product=product;Route=route.Code;Snapshot=route.Routing;
        Target=Plan=plan;
        Record(new("Create",0),actor,Steps()[0]);
    }
    public Operation[] Steps()=>JsonSerializer.Deserialize<Operation[]>(Snapshot)!;
    public void Execute(Change c,string actor)
    {
        if(c.Revision!=Revision)throw new UserFriendlyException("版本已更新，请刷新核对。",code:MesErrors.Conflict);
        Must(c.Note?.Length<=200 && c.Lot?.Length<=64,"备注最多 200 字，批次最多 64 字。");
        Must(c.Action is "Report" or "Repair" or "Flag" || (c.Good==0 && c.Defect==0),"该操作不能传入产量。");
        Must(c.Action=="Consume" || (c.Qty==0 && string.IsNullOrEmpty(c.Material)&&string.IsNullOrEmpty(c.Lot)),"仅领用时填写物料与批次。");
        Must(c.Action=="Approve" || (c.Runtime==0 && c.Scheduled==0),"仅放行时填写工时。");
        var steps=Steps();
        var op=steps[Step];
        switch(Phase,c.Action)
        {
            case (Phase.Draft,"Cancel"): Phase=Phase.Cancelled; break;
            case (Phase.Draft,"Release"): Phase=Phase.Released;break;
            case (Phase.Released,"Start"): Phase=Phase.Running;break;
            case (Phase.Running,"Pause"):
                Must(!string.IsNullOrWhiteSpace(c.Note),"请输入停机原因。");Phase=Phase.Paused;break;
            case (Phase.Paused,"Resume"): Phase=Phase.Running;break;
            case (Phase.Running,"Consume"):
                Must(!string.IsNullOrWhiteSpace(c.Lot)&&c.Qty is >0 and <=1000000 && decimal.Round(c.Qty,3)==c.Qty,"批次必填，领用量为正数，最多三位小数。");break;
            case (Phase.Running,"Report"):
                long delta=(long)c.Good+c.Defect;
                Must(c.Good>=0&&c.Defect>=0&&delta>0&&delta<=Target-Good-Defect,"报工不得为空、负数或超过本工序剩余量。");
                Must(c.Defect==0||!string.IsNullOrWhiteSpace(c.Note),"请输入不良原因。");
                Good+=c.Good;FirstPass+=c.Good;Defect+=c.Defect;break;
            case (Phase.Running,"Submit"):
                Must(Good+Defect==Target,"数量未核平，不能送检。");Phase=Phase.Inspection;break;
            case (Phase.Inspection,"Flag"):
                Must(c.Good==0 && c.Defect>0 && c.Defect<=Good && !string.IsNullOrWhiteSpace(c.Note),"检出数量需在良品范围内，请填写不良原因。");
                // Inspect first-pass units first. Previously repaired units never earn first-pass credit.
                Good-=c.Defect;
                FirstPass=Math.Max(0,FirstPass-c.Defect);
                Defect+=c.Defect;
                break;
            case (Phase.Inspection,"Reject"):
                Must(Defect>0&&!string.IsNullOrWhiteSpace(c.Note),"仅有不良件时可退回返工，需写明原因。");Phase=Phase.Rework;break;
            case (Phase.Rework,"Repair"):
                Must(c.Good>=0&&c.Defect>=0&&(long)c.Good+c.Defect==Defect,"返工合计必须等于本次待返工量。");
                Good+=c.Good;Defect=c.Defect;Phase=Phase.Inspection;break;
            case (Phase.Inspection,"Approve"):
                Must(!string.IsNullOrWhiteSpace(c.Note),"填写检验结论，剩余不良将计入报废。");
                Must(c.Scheduled>=c.Runtime && c.Runtime>0 && (long)c.Runtime*60>=(long)op.Cycle*Target,"计划分钟数须覆盖运行分钟数，运行时间不得小于理论加工时间。");
                Scrap+=Defect;
                Record(c,actor,op);
                if(Step==steps.Length-1||Good==0) Phase=Phase.Completed;
                else { Step++;Target=Good;FirstPass=Good=Defect=0;Phase=Phase.Released; }
                return;
            default:Must(false,"当前状态不允许此操作。");break;
        }
        Record(c,actor,op);
    }
    void Record(Change c,string actor,Operation op)=>AddLocalEvent(new OrderChanged(Id,TenantId!.Value,++Revision,c,actor,Step,op.Machine,op.Cycle,FirstPass,Target));
}
