using Marketplace.Application.Shopping;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Marketplace.WebAPI.Controllers;

[ApiController, Route("api/auth")]
public sealed partial class AuthController(AppDbContext db, AuthTokens tokens, IConfiguration config, IWebHostEnvironment env) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest input, CancellationToken ct)
    {
        var email = input.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email.ToLower() == email, ct))
            return Conflict("This email is already registered.");
        if (!input.Password.Any(char.IsLetter) || !input.Password.Any(char.IsDigit))
            return BadRequest("Use at least eight characters including letters and numbers.");
        if (MailReady && !await Consume(email,"register",input.Code,ct)) return Conflict("Enter a valid verification code.");
        if (!MailReady && !env.IsDevelopment()) return StatusCode(503,"Configure email verification before opening registration.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var customer = await AddCustomer(email, input.FullName.Trim(), input.Password, ct);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return Conflict("This email is already registered."); }
        return StatusCode(201, new { userId = customer.Id });
    }

    private async Task<User> AddCustomer(string email, string name, string password, CancellationToken ct)
    {
        var customer = new User { Email = email, FullName = name, Cart = new Cart() };
        customer.PasswordHash = new PasswordHasher<User>().HashPassword(customer, password);
        await db.Database.ExecuteSqlRawAsync("INSERT INTO roles (name) VALUES ('CUSTOMER') ON CONFLICT (name) DO NOTHING", ct);
        var role = await db.Roles.SingleAsync(r => r.Name == RoleName.CUSTOMER, ct);
        customer.UserRoles.Add(new UserRole { Role = role });
        db.Users.Add(customer);
        return customer;
    }

    [HttpPost("login")]
    public async Task<ActionResult<LoginResult>> Login(LoginRequest input, CancellationToken ct)
    {
        var email = input.Email.Trim().ToLowerInvariant();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM users WHERE lower(email)={email} FOR UPDATE",ct);
        var user = await db.Users.Include(u => u.UserRoles).ThenInclude(r => r.Role)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email && u.Status == UserStatus.ACTIVE, ct);
        if (user == null) return Unauthorized("Incorrect email or password.");
        var attempts = db.Entry(user).Property<int>("failed_logins");
        var locked = db.Entry(user).Property<DateTime?>("locked_until");
        if (locked.CurrentValue > DateTime.UtcNow) return Unauthorized("Try again in 15 minutes.");
        if (new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, input.Password) == PasswordVerificationResult.Failed)
        {
            if (++attempts.CurrentValue >= 5)
            {
                locked.CurrentValue = DateTime.UtcNow.AddMinutes(15);
                attempts.CurrentValue = 0;
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Unauthorized("Incorrect email or password.");
        }
        attempts.CurrentValue = 0;
        locked.CurrentValue = null;
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO login_events(user_id,device) VALUES ({user.Id},{Request.Headers.UserAgent.ToString()})",ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return tokens.Issue(user.Id, user.UserRoles.Select(r => r.Role.Name.ToString()).ToArray());
    }
}
