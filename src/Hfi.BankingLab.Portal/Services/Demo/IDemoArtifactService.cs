namespace Hfi.BankingLab.Portal.Services.Demo;

/// <summary>Portable artifact contract for local and cloud execution.</summary>
public interface IDemoArtifactService
{
    Task<string?> GetProgressAsync(Guid runId, CancellationToken cancellationToken = default);
    Task<byte[]?> GetScreenshotAsync(Guid runId, string fileName,
        CancellationToken cancellationToken = default);
}
