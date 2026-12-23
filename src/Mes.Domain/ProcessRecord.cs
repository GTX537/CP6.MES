using System.Text.Json;
namespace Mes.Domain;

// Request and result are separate so retries cannot change an accepted decision.
public class ProcessRecord : PlantEntity
{
    public string Kind {get;private set;}="";
    public string Number {get;private set;}="";
    public Guid Subject {get;private set;}
    public string Actor {get;private set;}="";
    public string Request {get;private set;}="";
    public string Result {get;private set;}="";
    public string State {get;private set;}="Pending";
    public DateTime? DecidedAt {get;private set;}
    public string? DecidedBy {get;private set;}
    protected ProcessRecord(){}
    public ProcessRecord(Guid tenant,string kind,string number,Guid subject,string actor,object input):base(tenant)
    {
        Rule(!string.IsNullOrWhiteSpace(number)&&number.Length<=100,"业务流水号无效。");
        (Kind,Number,Subject,Actor,Request)=(kind,number,subject,actor,JsonSerializer.Serialize(input));
    }
    public T Read<T>()=>JsonSerializer.Deserialize<T>(Request)!;
    public void Decide(string actor,object result,bool accepted=true)
    {
        Rule(State=="Pending","该单据已处理。");
        State=accepted?"Accepted":"Rejected";
        Result=JsonSerializer.Serialize(result);
        DecidedBy=actor;
        DecidedAt=DateTime.UtcNow;
    }
}
