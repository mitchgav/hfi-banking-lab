
using System.Diagnostics;

namespace Hfi.BankingLab.Portal.Services.Demo;

/// <summary>
/// Represents the outcome of a demonstration launch request.
/// </summary>
public sealed record DemoLaunchResult(
    bool Accepted,
    Guid? RunId,
    string Message);

/// <summary>
/// Coordinates local Selenium automation execution, including
/// run initialization, concurrency control and process lifecycle.
/// </summary>
/// <remarks>
/// Intended for development environments only.
/// Cloud execution will use Azure Container Apps Jobs.
/// </remarks>
public sealed class DemoExecutionService
{
    private readonly DemoRunStore _runStore;
    private readonly ILogger<DemoExecutionService> _logger;
    private readonly IHostApplicationLifetime _applicationLifetime;

    private readonly string _workingDirectory;
    private readonly string _workerPath;

    private readonly SemaphoreSlim _executionGate = new(1, 1);

    private static readonly TimeSpan ExecutionTimeout =
        TimeSpan.FromSeconds(180);

    public DemoExecutionService(
        DemoRunStore runStore,
        IConfiguration configuration,
        IWebHostEnvironment environment,
        IHostApplicationLifetime applicationLifetime,
        ILogger<DemoExecutionService> logger)
    {
        _runStore = runStore;
        _logger = logger;
        _applicationLifetime = applicationLifetime;

        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Local demonstration execution is development-only.");
        }

        _workingDirectory = Path.GetFullPath(
            "../..",
            environment.ContentRootPath);

        var configuredWorkerPath = configuration["Demo:WorkerPath"]
            ?? throw new InvalidOperationException(
                "The automation worker path is not configured.");

        _workerPath = Path.GetFullPath(
            configuredWorkerPath,
            environment.ContentRootPath);
    }

    // ========================================================
    // Demonstration launch
    // ========================================================

    /// <summary>
    /// Attempts to initialize and launch an isolated demonstration.
    /// Concurrent execution requests are rejected immediately.
    /// </summary>
    public DemoLaunchResult TryStart()
    {
        if (_applicationLifetime.ApplicationStopping
            .IsCancellationRequested)
        {
            return new DemoLaunchResult(
                false,
                null,
                "The demonstration service is shutting down.");
        }

        if (!_executionGate.Wait(0))
        {
            return new DemoLaunchResult(
                false,
                null,
                "A demonstration is already running. Please try again shortly.");
        }

        Guid? runId = null;
        Process? process = null;

        try
        {
            if (!File.Exists(_workerPath))
            {
                throw new FileNotFoundException(
                    "The compiled automation worker was not found.",
                    _workerPath);
            }

            runId = _runStore.CreateRun();

            process = new Process
            {
                StartInfo = CreateStartInfo(runId.Value)
            };

            if (!process.Start())
            {
                throw new InvalidOperationException(
                    "Unable to start the automation worker.");
            }

            // Transfer process ownership to the background monitor.
            // The HTTP request does not wait for automation completion.
            _ = MonitorExecutionAsync(process, runId.Value);

            return new DemoLaunchResult(
                true,
                runId,
                "Demonstration started successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Unable to launch demonstration {RunId}.",
                runId);

            process?.Dispose();

            if (runId.HasValue)
            {
                _runStore.RemoveRun(runId.Value);
            }

            _executionGate.Release();

            return new DemoLaunchResult(
                false,
                null,
                "Unable to start the demonstration.");
        }
    }

    // ========================================================
    // Worker process configuration
    // ========================================================

    /// <summary>
    /// Configures unattended execution without invoking a shell
    /// or rebuilding the automation project.
    /// </summary>
    private ProcessStartInfo CreateStartInfo(Guid runId)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            WorkingDirectory = _workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        // Pass arguments independently to avoid shell quoting
        // problems and command injection vulnerabilities.
        startInfo.ArgumentList.Add(_workerPath);
        startInfo.ArgumentList.Add("--demo");
        startInfo.ArgumentList.Add("--run-id");
        startInfo.ArgumentList.Add(runId.ToString());
        startInfo.ArgumentList.Add("--unattended");

        return startInfo;
    }

    // ========================================================
    // Process lifecycle management
    // ========================================================

    /// <summary>
    /// Monitors the worker independently of the HTTP request.
    /// Enforces execution timeout and application shutdown.
    /// </summary>
    private async Task MonitorExecutionAsync(
        Process process,
        Guid runId)
    {
        using var cancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                _applicationLifetime.ApplicationStopping);

        cancellation.CancelAfter(ExecutionTimeout);

        try
        {
            _logger.LogInformation(
                "Demonstration {RunId} started. Process ID: {ProcessId}.",
                runId,
                process.Id);

            // Drain both redirected streams concurrently to prevent
            // the child process from blocking on a full output buffer.
            var outputTask = DrainOutputAsync(
                process.StandardOutput,
                runId,
                LogLevel.Information);

            var errorTask = DrainOutputAsync(
                process.StandardError,
                runId,
                LogLevel.Warning);

            await process.WaitForExitAsync(cancellation.Token);

            await Task.WhenAll(outputTask, errorTask)
                .WaitAsync(cancellation.Token);

            if (process.ExitCode == 0)
            {
                _logger.LogInformation(
                    "Demonstration {RunId} completed successfully.",
                    runId);
            }
            else
            {
                _logger.LogWarning(
                    "Demonstration {RunId} exited with code {ExitCode}.",
                    runId,
                    process.ExitCode);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning(
                "Demonstration {RunId} exceeded its execution limit " +
                "or was interrupted by application shutdown.",
                runId);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Process monitoring failed for demonstration {RunId}.",
                runId);
        }
        finally
        {
            // Do not permit another execution until the current
            // worker has terminated.
            var terminated = false;

            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }

                using var cleanupTimeout =
                    new CancellationTokenSource(
                        TimeSpan.FromSeconds(10));

                await process.WaitForExitAsync(
                    cleanupTimeout.Token);

                terminated = process.HasExited;
            }
            catch (Exception ex)
            {
                _logger.LogCritical(
                    ex,
                    "Unable to confirm termination of demonstration " +
                    "{RunId}. Further executions will be blocked.",
                    runId);
            }
            finally
            {
                process.Dispose();

                // Fail closed if worker termination cannot be confirmed.
                if (terminated)
                {
                    _executionGate.Release();
                }
            }
        }
    }

    /// <summary>
    /// Forwards worker output to the portal's application logger.
    /// </summary>
    private async Task DrainOutputAsync(
        StreamReader reader,
        Guid runId,
        LogLevel level)
    {
        while (await reader.ReadLineAsync() is { } line)
        {
            _logger.Log(
                level,
                "Demo {RunId}: {WorkerOutput}",
                runId,
                line);
        }
    }
}
