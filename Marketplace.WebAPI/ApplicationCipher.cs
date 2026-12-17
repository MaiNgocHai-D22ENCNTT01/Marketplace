using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;

namespace Marketplace.WebAPI;

// Container-local key rings disappear on redeploy. Bind each encrypted document to its shop.
public sealed class ApplicationCipher(IConfiguration settings, IDataProtectionProvider local)
{
    private readonly byte[]? key = (settings["ShopDocuments:Key"] ?? settings["Jwt:Key"]) is string secret
        ? HKDF.DeriveKey(HashAlgorithmName.SHA256, Convert.FromBase64String(secret), 32,
            info: "Marketplace.ShopApplication.v1"u8.ToArray()) : null;

    public string Protect(Guid shop, string json)
    {
        if (key is null) return local.CreateProtector("ShopApplication.v1").Protect(json);
        var plain = Encoding.UTF8.GetBytes(json);
        var payload = new byte[28 + plain.Length];
        RandomNumberGenerator.Fill(payload.AsSpan(0, 12));
        using var cipher = new AesGcm(key, 16);
        cipher.Encrypt(payload.AsSpan(0, 12), plain, payload.AsSpan(28), payload.AsSpan(12, 16), shop.ToByteArray());
        return "v1." + Convert.ToBase64String(payload);
    }

    public string Unprotect(Guid shop, string payload)
    {
        if (!payload.StartsWith("v1.", StringComparison.Ordinal))
            return local.CreateProtector("ShopApplication.v1").Unprotect(payload);
        var bytes = Convert.FromBase64String(payload[3..]);
        var plain = new byte[bytes.Length - 28];
        using var cipher = new AesGcm(key ?? throw new CryptographicException("Missing document key."), 16);
        cipher.Decrypt(bytes.AsSpan(0, 12), bytes.AsSpan(28), bytes.AsSpan(12, 16), plain, shop.ToByteArray());
        return Encoding.UTF8.GetString(plain);
    }
}
