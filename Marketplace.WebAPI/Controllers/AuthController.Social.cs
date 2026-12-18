using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Marketplace.Application.Accounts;
using Marketplace.Application.Shopping;
using Marketplace.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Marketplace.WebAPI.Controllers;

public sealed partial class AuthController
{
    [HttpGet("providers")]
    public IEnumerable<SocialProvider> Providers()
    {
        if (!Uri.TryCreate(config["Social:WebOrigin"], UriKind.Absolute, out var origin) ||
            (origin.Scheme != "https" && !(origin.Scheme == "http" && origin.IsLoopback))) yield break;
        foreach (var name in new[] { "Google", "Facebook" })
        {
            var id = config[$"Social:{name}:ClientId"];
            if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(config[$"Social:{name}:ClientSecret"]))
                yield return new(name, id, $"{origin.GetLeftPart(UriPartial.Authority)}/Account/SocialCallback/{name}");
        }
    }

    private sealed record IdentityInfo(string Subject, string? Email, string? Name);

    private async Task<IdentityInfo?> Exchange(HttpClient client, SocialProvider provider, SocialCode input, CancellationToken ct)
    {
        var google = provider.Name == "Google";
        var fields = new Dictionary<string,string> {
            ["client_id"] = provider.ClientId,
            ["client_secret"] = config[$"Social:{provider.Name}:ClientSecret"]!,
            ["redirect_uri"] = provider.Callback,
            ["code"] = input.Code,
            ["grant_type"] = "authorization_code"
        };
        if (google) fields["code_verifier"] = input.Verifier;
        using var response = await client.PostAsync(google ? "https://oauth2.googleapis.com/token"
            : "https://graph.facebook.com/v24.0/oauth/access_token", new FormUrlEncodedContent(fields), ct);
        if (!response.IsSuccessStatusCode) return null;
        var token = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        if (!token.TryGetProperty("access_token", out var access) || string.IsNullOrEmpty(access.GetString())) return null;
        using var request = new HttpRequestMessage(HttpMethod.Get, google
            ? "https://openidconnect.googleapis.com/v1/userinfo"
            : "https://graph.facebook.com/v24.0/me?fields=id,name,email");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access.GetString());
        using var result = await client.SendAsync(request, ct);
        if (!result.IsSuccessStatusCode) return null;
        var profile = await result.Content.ReadFromJsonAsync<JsonElement>(ct);
        string? Field(string key) => profile.TryGetProperty(key, out var v) ? v.GetString()?.Trim() : null;
        var subject = Field(google ? "sub" : "id");
        if (string.IsNullOrEmpty(subject) || subject.Length > 255) return null;
        var email = Field("email")?.ToLowerInvariant();
        if (google && (!profile.TryGetProperty("email_verified", out var verified) || verified.ValueKind != JsonValueKind.True))
            email = null;
        return new(subject, email, Field("name"));
    }

    [HttpPost("social")]
    public async Task<ActionResult<LoginResult>> Social(SocialCode input, [FromServices] IHttpClientFactory clients, CancellationToken ct)
    {
        var provider = Providers().SingleOrDefault(p => p.Name == input.Provider);
        if (provider == null || string.IsNullOrWhiteSpace(input.Code) || input.Code.Length > 4096 ||
            input.Verifier.Length is < 43 or > 128) return BadRequest();
        if (input.Link && User.Identity?.IsAuthenticated != true) return Unauthorized();
        IdentityInfo? identity;
        try { identity = await Exchange(clients.CreateClient("Social"), provider, input, ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        { return StatusCode(502); }
        if (identity == null) return BadRequest();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var id = await db.Database.SqlQuery<Guid?>($"""
            SELECT user_id AS "Value" FROM social_logins
            WHERE provider={provider.Name} AND subject={identity.Subject}
            """).SingleOrDefaultAsync(ct);
        var email = identity.Email;
        try
        {
            if (input.Link)
            {
                var actor = Guid.Parse(User.Identity!.Name!);
                if (id != null && id != actor) return Conflict("This sign-in is linked to another account.");
                if (!await db.Users.AnyAsync(u => u.Id == actor && u.Email.ToLower() == email, ct))
                    return Conflict("Choose a provider account with the same email as your Marketplace account.");
            }
            if (id == null)
            {
                if (string.IsNullOrEmpty(email) || email.Length > 255 || !new EmailAddressAttribute().IsValid(email))
                    return Conflict("Allow access to your email address and try again.");
                if (input.Link) id = Guid.Parse(User.Identity!.Name!);
                else
                {
                    if (await db.Users.AnyAsync(u => u.Email.ToLower() == email, ct))
                        return Conflict("Sign in with your existing method, then connect this provider under My profile → Change password.");
                    var name = identity.Name is { Length: > 0 and <= 255 } ? identity.Name : email;
                    var customer = await AddCustomer(email, name, Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)), ct);
                    await db.SaveChangesAsync(ct);
                    id = customer.Id;
                }
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO social_logins(provider,subject,user_id) VALUES ({provider.Name},{identity.Subject},{id.Value})
                    """, ct);
            }
            var user = await db.Users.Include(u => u.UserRoles).ThenInclude(r => r.Role)
                .SingleOrDefaultAsync(u => u.Id == id && u.Status == UserStatus.ACTIVE, ct);
            if (user == null || db.Entry(user).Property<DateTime?>("locked_until").CurrentValue > DateTime.UtcNow)
                return Unauthorized();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO login_events(user_id,device) VALUES ({user.Id},{provider.Name})", ct);
            await tx.CommitAsync(ct);
            return tokens.Issue(user.Id, user.UserRoles.Select(r => r.Role.Name.ToString()).ToArray());
        }
        catch (Exception e) when ((e.InnerException ?? e) is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return Conflict("An account is already connected. Try your original sign-in method."); }
    }
}
