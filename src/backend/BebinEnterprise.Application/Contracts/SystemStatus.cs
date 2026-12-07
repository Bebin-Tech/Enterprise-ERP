namespace BebinEnterprise.Application.Contracts;

public sealed record SystemStatus(string Product, string Version, string DatabaseStatus, DateTimeOffset CheckedAt);
