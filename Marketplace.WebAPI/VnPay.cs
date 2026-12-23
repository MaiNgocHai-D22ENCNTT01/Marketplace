using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Marketplace.Infrastructure;

namespace Marketplace.WebAPI;

public sealed class VnPay(IConfiguration config)
{
    private readonly string merchant = config["VnPay:TmnCode"]?.Trim() ?? "";
    private readonly string secret = config["VnPay:HashSecret"]?.Trim() ?? "";
    private readonly string returnUrl = config["VnPay:ReturnUrl"]?.Trim() ?? "";
    public bool Available => merchant.Length == 8 && merchant.All(char.IsAsciiLetterOrDigit)
        && secret.Length > 0 && Uri.TryCreate(returnUrl, UriKind.Absolute, out var uri)
        && (uri.Scheme == "https" || (uri.Scheme == "http" && uri.IsLoopback))
        && uri.AbsolutePath == "/payments/vnpay/return" && uri.Query == "" && uri.Fragment == "";

    private static string Encode(Dictionary<string,string> fields) =>
        string.Join("&", fields.Where(x => x.Value.Length > 0).OrderBy(x => x.Key, StringComparer.Ordinal)
            .Select(x => x.Key + "=" + WebUtility.UrlEncode(x.Value)));

    private byte[] Sign(string data) =>
        HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(data));

    public string Create(Guid group, decimal amount, IPAddress? ip)
    {
        if (!Available) throw new ShoppingConflict("VNPAY is unavailable. Choose cash on delivery.");
        if (amount < 5000 || amount != decimal.Truncate(amount))
            throw new ShoppingConflict("VNPAY requires a whole amount of at least 5,000 VND.");
        var now = DateTime.UtcNow.AddHours(7);
        var reference = group.ToString("N");
        var query = Encode(new()
        {
            ["vnp_Version"]="2.1.0", ["vnp_Command"]="pay", ["vnp_TmnCode"]=merchant,
            ["vnp_Amount"]=(amount * 100).ToString("0", CultureInfo.InvariantCulture),
            ["vnp_CreateDate"]=now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
            ["vnp_ExpireDate"]=now.AddMinutes(15).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
            ["vnp_CurrCode"]="VND", ["vnp_Locale"]="vn", ["vnp_OrderType"]="other",
            ["vnp_IpAddr"]=(ip?.IsIPv4MappedToIPv6 == true ? ip.MapToIPv4() : ip)?.ToString() ?? "127.0.0.1",
            ["vnp_OrderInfo"]="Thanh toan don hang " + reference, ["vnp_TxnRef"]=reference,
            ["vnp_ReturnUrl"]=returnUrl
        });
        return "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?" + query +
            "&vnp_SecureHash=" + Convert.ToHexString(Sign(query)).ToLowerInvariant();
    }

    public record Result(Guid Group, long Amount, string Transaction, bool Success);
    public Result? Verify(IQueryCollection query)
    {
        if (!Available) return null;
        var fields = new Dictionary<string,string>(StringComparer.Ordinal);
        foreach (var (key, values) in query)
        {
            if (!key.StartsWith("vnp_",StringComparison.Ordinal)) continue;
            if (values.Count != 1 || !key[4..].All(char.IsAsciiLetterOrDigit)) return null;
            fields.Add(key, values.ToString());
        }
        fields.Remove("vnp_SecureHashType");
        if (!fields.Remove("vnp_SecureHash", out var hash) || hash.Length != 128 ||
            !hash.All(Uri.IsHexDigit) || !CryptographicOperations.FixedTimeEquals(Sign(Encode(fields)), Convert.FromHexString(hash))
            || fields.GetValueOrDefault("vnp_TmnCode") != merchant
            || !Guid.TryParseExact(fields.GetValueOrDefault("vnp_TxnRef"),"N",out var group)
            || !long.TryParse(fields.GetValueOrDefault("vnp_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out var amount)
            || fields.GetValueOrDefault("vnp_ResponseCode") is not { Length: 2 } code
            || fields.GetValueOrDefault("vnp_TransactionStatus") is not { Length: 2 } status) return null;
        var transaction = fields.GetValueOrDefault("vnp_TransactionNo") ?? "";
        var success = code == "00" && status == "00";
        if (success && (transaction.Length is 0 or > 20 || !transaction.All(char.IsAsciiDigit) || transaction == "0")) return null;
        return new(group, amount, transaction, success);
    }
}
