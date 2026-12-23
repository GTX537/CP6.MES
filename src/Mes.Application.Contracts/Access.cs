using System.Security.Claims;
public record Login(string Tenant,string Name,string Password);
public record NewSite(string Name,string Password);
public record RoleChange(string Name,string[] Permissions);
public record Account(string Name,string Role,bool Active,string? Password=null);
public record SiteState(Guid Id,bool Active);

public interface IDirectory
{
    Task<ClaimsPrincipal?> Authenticate(Login input);
    Task<ClaimsPrincipal?> Principal(Guid id,string stamp);
    Task<object> SitesAsync();
    Task CreateSite(NewSite input,bool examples=false);
    Task ChangeAsync(SiteState input);
    Task<object> TeamAsync();
    Task SetRole(RoleChange input,bool seed=false);
    Task SetUser(Account input,bool seed=false);
}
