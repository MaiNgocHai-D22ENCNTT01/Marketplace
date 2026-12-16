using Marketplace.Application.Catalog;

namespace Marketplace.WebClient.Models;

public sealed record VisualItem(VisualResult? Result, string? Error, bool RateLimited = false);
