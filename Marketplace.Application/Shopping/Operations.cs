using System.ComponentModel.DataAnnotations;

namespace Marketplace.Application.Shopping;

public record Rules(decimal Fee, int ReturnDays, int ConfirmDays,int ReceiptDays=3);
public record Department(string Name, string[] Grants);
public record Access(string Email, string? GroupName, string[]? Grants = null);
public record AdminAccount(Guid Id, string Name, string Email, string Status, string? GroupName, string[] Grants);
public record CategoryRow(Guid Id, string Name, string Slug, Guid? ParentId, string? Attributes);
public record ShopProfile(string Name, string? Description, string? Logo, string? Banner);
public record Coupon(string Code, decimal Value, decimal Minimum, int Uses, DateTime Start, DateTime End, bool Percent);
public record Ticket(Guid Id, Guid OrderId, string Reason, string Evidence, string Status, decimal Total, decimal Refund, string? Note);
public record Decision(string Note, decimal Amount);
public record Alert(Guid Id, string Title, string Content, string Type, bool Read);
public record Daily(DateTime Day, int Orders, decimal Revenue, decimal Fees, int NewUsers, int Visits, long? UnitsSold = null);

public static class Permissions
{
    public static readonly string[] All = ["users","shops","products","reviews","categories","returns","reports","flash-sales"];
}

public record Device(DateTime Date,string? Agent);
public record Member(string Name,string Email,string? Phone,List<Device> Devices,List<NamedRow> Orders);
