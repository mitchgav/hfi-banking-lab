using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;

namespace Hfi.BankingLab.Portal.Services.Demo;

/// <summary>
/// Anonymous visitors can monitor only the run they launched. A short-lived,
/// authenticated cookie prevents anonymous arbitrary blob reads.
/// </summary>
public sealed class DemoCloudAccess(IDataProtectionProvider provider)
{
    private const string CookieName = "HfiDemoRun";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private readonly ITimeLimitedDataProtector _protector = provider
        .CreateProtector("HFI.BankingLab.DemoRunAccess.v1")
        .ToTimeLimitedDataProtector();

    public void Grant(HttpContext context, Guid runId)
    {
        context.Response.Cookies.Append(CookieName,
            _protector.Protect(runId.ToString("D"), Lifetime),
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                MaxAge = Lifetime,
                IsEssential = true
            });
    }

    public bool Allows(HttpContext context, Guid runId)
    {
        if (!context.Request.Cookies.TryGetValue(CookieName, out var token))
            return false;
        try
        {
            return Guid.TryParse(_protector.Unprotect(token), out var allowed)
                && allowed == runId;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
