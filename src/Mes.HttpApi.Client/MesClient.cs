using System.Net.Http.Json;
using Mes.Application;
using Mes.Domain;
using Volo.Abp.Modularity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

[DependsOn(typeof(MesContractsModule),typeof(Volo.Abp.Http.Client.AbpHttpClientModule))]
public class MesClientModule:AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
        {
        // Each signed-in client owns a private CookieContainer.
        context.Services.AddTransient(sp => new MesClient(new HttpClient(new HttpClientHandler())
        {
            BaseAddress = new Uri(sp.GetRequiredService<IConfiguration>()["RemoteServices:Mes:BaseUrl"]
                                  ?? "http://127.0.0.1:5310/")
        }));
    }
}

public class MesClient(HttpClient http):IOrdersAppService, IDisposable
{
    public void Dispose() => http.Dispose();
    public async Task LoginAsync(Login login)=>await Send("api/access/login",login);
    private async Task Send(string path,object data)
    {
        using var response=await http.PostAsJsonAsync(path,data);
        response.EnsureSuccessStatusCode();

    }
    public async Task<object> GetMastersAsync()=> (await http.GetFromJsonAsync<object>("api/orders/masters"))!;
    public async Task AddMasterAsync(Asset input)=>await Send("api/orders/masters",input);
    public async Task SetActiveAsync(Toggle input)=>await Send("api/orders/active",input);
    public async Task<List<OrderView>> GetListAsync(int page=1,string? lot=null,Guid? id=null)=>
        await http.GetFromJsonAsync<List<OrderView>>($"api/orders?page={page}&lot={Uri.EscapeDataString(lot??"")}&id={id}")??[];
    public async Task<Guid> CreateAsync(NewOrder input)
    {
        using var response = await http.PostAsJsonAsync("api/orders", input);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Guid>();
    }
    public async Task ExecuteAsync(Guid id,Change input)=>await Send($"api/orders/{id}/actions",input);
    public async Task<object> GetBoardAsync()=>(await http.GetFromJsonAsync<object>("api/orders/board"))!;
}
