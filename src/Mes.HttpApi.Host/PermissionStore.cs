using Volo.Abp.Authorization.Permissions;

// Effective grants are rebuilt from the tenant's Identity roles on every request.
public class PermissionStore(IHttpContextAccessor http) : IPermissionStore
{
    public Task<bool> IsGrantedAsync(string name,string providerName,string providerKey) =>
        Task.FromResult(providerName=="R" && http.HttpContext?.User.HasClaim("mes.grant",providerKey+"/"+name)==true);

    public async Task<MultiplePermissionGrantResult> IsGrantedAsync(string[] names,string providerName,string providerKey)
    {
        var result=new MultiplePermissionGrantResult(names);
        foreach(var name in names)
            result.Result[name]=await IsGrantedAsync(name,providerName,providerKey) ? PermissionGrantResult.Granted : PermissionGrantResult.Undefined;
        return result;
    }
}
