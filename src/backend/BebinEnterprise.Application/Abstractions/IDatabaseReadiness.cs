namespace BebinEnterprise.Application.Abstractions;

public interface IDatabaseReadiness
{
    Task<bool> IsReadyAsync(CancellationToken cancellationToken);
}
