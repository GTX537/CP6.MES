using System.Text.Json;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace Mes.Domain;
public class Master : AggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId {get;private set;}
    public string Kind {get;private set;}="";
    public string Code {get;private set;}="";
    public string Name {get;private set;}="";
    public string Parent {get;private set;}="";
    public bool Active {get;private set;}=true;
    public string Routing {get;private set;}="[]";
    protected Master(){}
    public Master(Guid tenant,string kind,string code,string name,string parent,Operation[] steps):base(Guid.NewGuid())
    {
        if(kind is not ("Product" or "Machine" or "Center" or "Route" or "Material") ||
          !System.Text.RegularExpressions.Regex.IsMatch(code??"","^[A-Z0-9_-]{1,24}$") ||
          string.IsNullOrWhiteSpace(name)||name.Length>60)
            throw new UserFriendlyException("名称必填，编码仅允许大写字母、数字、短横线和下划线，最多 24 位。",code:MesErrors.Rule);
        if(kind=="Route"&&(steps.Length is <1 or >20||steps.Any(x=>string.IsNullOrWhiteSpace(x.Name)||x.Name.Length>30||x.Cycle is <1 or >86400)))
            throw new UserFriendlyException("路线需 1–20 道工序，每道工序需要名称和有效的单件节拍（秒）。",code:MesErrors.Rule);
        TenantId=tenant; Kind=kind;Code=code!;Name=name.Trim();Parent=parent;
        Routing=JsonSerializer.Serialize(steps);
    }
    public void Edit(string name,string parent){if(string.IsNullOrWhiteSpace(name)||name.Length>60)throw new UserFriendlyException("名称无效。",code:MesErrors.Rule);Name=name;Parent=parent;}
    public void SetActive(bool value)=>Active=value;
    public Operation[] Steps()=>JsonSerializer.Deserialize<Operation[]>(Routing)!;
}
