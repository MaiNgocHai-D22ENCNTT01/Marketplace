namespace Marketplace.Application.Accounts;

public record SocialProvider(string Name, string ClientId, string Callback);
public record SocialCode(string Provider, string Code, string Verifier, bool Link);
