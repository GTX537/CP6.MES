namespace Mes.Domain;

public record LotPosition(decimal Reserved,decimal LineSide,decimal Consumed)
{
    // Reserved includes line-side stock. Only warehouse stock is available for staging.
    public static LotPosition From(IEnumerable<Journal> rows)
    {
        var held=0m;
        var staged=0m;
        var used=0m;
        foreach(var e in rows)
        {
            switch(e.Action)
            {
                case "Reserve":held+=e.Qty;break;
                case "Unreserve":held-=e.Qty;break;
                case "Stage":staged+=e.Qty;break;
                case "Unstage":staged-=e.Qty;break;
                case "Consume":staged-=e.Qty;held-=e.Qty;used+=e.Qty;break;
                case "Return":used-=e.Qty;break;
            }
        }
        return new(held,staged,used);
    }
    public void Validate(Change input,decimal available,decimal outstanding)
    {
        var limit=input.Action switch
        {
            "Reserve"=>Math.Min(available,outstanding),
            "Stage" or "Unreserve"=>Reserved-LineSide,
            "Unstage" or "Consume"=>LineSide,
            "Return"=>Consumed,
            _=>0
        };
        PlantEntity.Rule(input.Qty>0&&input.Qty<=limit,$"批次可操作数量为 {limit:0.###}，请核对预留、线边和净耗。");
    }
}
