using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp.Security.Claims;
using System.Security.Claims;

[ApiController,Route("api/access"),Authorize]
public class AccessController(IDirectory directory) : ControllerBase
{
    [AllowAnonymous,HttpPost("login")]
    public async Task<IActionResult> LoginAsync(Login input)
    {
        var principal=await directory.Authenticate(input);
        if(principal==null)return Unauthorized();
        await HttpContext.SignInAsync("MesCookie",principal);
        return Ok();
    }
    [HttpPost("logout"),AllowAnonymous]
    public async Task LogoutAsync()=>await HttpContext.SignOutAsync("MesCookie");
    [HttpGet("me")]
    public object Me()=>new {name=User.Identity!.Name,site=User.FindFirstValue("site"),
        roles=User.FindAll(AbpClaimTypes.Role).Select(x=>x.Value),
        permissions=User.FindAll("mes.grant").Select(x=>x.Value.Split('/')[1]).Distinct()};
    [Authorize(Policy="HostOnly"),HttpGet("sites")]
    public Task<object> SitesAsync()=>directory.SitesAsync();
    [Authorize(Policy="HostOnly"),HttpPost("sites")]
    public Task CreateAsync(NewSite input)=>directory.CreateSite(input);
    [Authorize(Policy="HostOnly"),HttpPost("status")]
    public Task ChangeAsync(SiteState input)=>directory.ChangeAsync(input);
    [Authorize("Mes.Admin"),HttpGet("team")]
    public Task<object> TeamAsync()=>directory.TeamAsync();
    [Authorize("Mes.Admin"),HttpPost("roles")]
    public Task RoleAsync(RoleChange input)=>directory.SetRole(input);
    [Authorize("Mes.Admin"),HttpPost("users")]
    public Task UserAsync(Account input)=>directory.SetUser(input);
}
