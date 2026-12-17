using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using Marketplace.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.WebAPI.Controllers;

public sealed partial class AuthController
{
    public record CodeRequest([param: EmailAddress,Required,StringLength(255)] string Email,string Purpose);
    public record ResetRequest([param: EmailAddress,Required] string Email,string Code,[param: StringLength(128,MinimumLength=8)] string Password);

    private bool MailReady => !string.IsNullOrWhiteSpace(config["Smtp:Host"]) && !string.IsNullOrWhiteSpace(config["Smtp:From"]);
    [HttpGet("mail-ready")]
    public bool MailEnabled() => MailReady;

    [HttpPost("code")]
    public async Task<IActionResult> Send(CodeRequest input,CancellationToken ct)
    {
        if (!MailReady) return StatusCode(503,"Email delivery is not configured.");
        if (input.Purpose is not ("register" or "reset")) return BadRequest();
        var email=input.Email.Trim().ToLowerInvariant();
        if (!MailAddress.TryCreate(email,out var recipient) || recipient.Address!=email) return BadRequest();
        if (input.Purpose=="reset" && !await db.Users.AnyAsync(u=>u.Email==email,ct)) return NoContent();
        var code=RandomNumberGenerator.GetInt32(100000,1000000).ToString();
        var digest=new PasswordHasher<string>().HashPassword(email,code);
        int rows=await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO mail_codes(email,purpose,digest) VALUES ({email},{input.Purpose},{digest})
            ON CONFLICT(email,purpose) DO UPDATE SET digest=excluded.digest, issued=now(), attempts=0
            WHERE mail_codes.issued < now()-interval '60 seconds'
            """,ct);
        if(rows==0) return NoContent();
        using var mail=new MailMessage(config["Smtp:From"]!,email,"Marketplace verification",$"Your {input.Purpose} code is {code}. It expires in 10 minutes.");
        using var client=new SmtpClient(config["Smtp:Host"],config.GetValue("Smtp:Port",587))
        {
            EnableSsl=true,Credentials=new NetworkCredential(config["Smtp:User"],config["Smtp:Password"])
        };
        try { await client.SendMailAsync(mail,ct); }
        catch(SmtpException) { return StatusCode(503,"Email delivery unavailable."); }
        return NoContent();
    }

    private async Task<bool> Consume(string email,string purpose,string? code,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(code)) return false;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var hashes=await db.Database.SqlQuery<string>($"""
            SELECT digest FROM mail_codes WHERE email={email} AND purpose={purpose}
            AND issued>now()-interval '10 minutes' AND attempts<5 FOR UPDATE
            """).ToListAsync(ct);
        if(hashes.Count!=1) return false;
        var valid=new PasswordHasher<string>().VerifyHashedPassword(email,hashes[0],code)!=PasswordVerificationResult.Failed;
        if(valid) await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM mail_codes WHERE email={email} AND purpose={purpose}",ct);
        else await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE mail_codes SET attempts=attempts+1 WHERE email={email} AND purpose={purpose}",ct);
        await tx.CommitAsync(ct);
        return valid;
    }

    [HttpPost("reset")]
    public async Task<IActionResult> Reset(ResetRequest input,CancellationToken ct)
    {
        var email=input.Email.Trim().ToLowerInvariant();
        if(!MailReady || !input.Password.Any(char.IsLetter) || !input.Password.Any(char.IsDigit) ||
            !await Consume(email,"reset",input.Code,ct)) return Conflict("Invalid code or password.");
        var user=await db.Users.SingleOrDefaultAsync(u=>u.Email==email,ct);
        if(user==null) return BadRequest();
        user.PasswordHash=new PasswordHasher<User>().HashPassword(user,input.Password);
        db.Entry(user).Property<int>("failed_logins").CurrentValue=0;
        db.Entry(user).Property<DateTime?>("locked_until").CurrentValue=null;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
