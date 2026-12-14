using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Services;

// Implementasi runner proses OS tanpa jendela terminal dengan dukungan timeout dan pembatalan
public sealed class ProcessRunner : IProcessRunner
{
    public async Task<ProcessExecutionResult> RunAsync(
        string fileName,
        string arguments,
        TimeSpan? timeout = null,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var effectiveTimeout = timeout ?? TimeSpan.FromSeconds(45);
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        using var process = new Process { StartInfo = psi };

        try
        {
            if (!process.Start())
            {
                return new ProcessExecutionResult(-1, string.Empty, $"Failed to start '{fileName}'.", false);
            }
        }
        catch (Win32Exception ex)
        {
            return new ProcessExecutionResult(-1, string.Empty, $"Failed to start '{fileName}': {ex.Message}", false);
        }
        catch (FileNotFoundException ex)
        {
            return new ProcessExecutionResult(-1, string.Empty, $"Failed to start '{fileName}': {ex.Message}", false);
        }

        // Baca stdout & stderr secara penuh menggunakan ReadToEndAsync untuk menghindari race condition & output terpotong
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(effectiveTimeout);

        try
        {
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            var stdout = await stdoutTask.ConfigureAwait(false);
            var stderr = await stderrTask.ConfigureAwait(false);

            return new ProcessExecutionResult(
                process.ExitCode,
                stdout.Trim(),
                stderr.Trim(),
                false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Abaikan error saat mematikan proses yang sudah keluar
            }

            if (ct.IsCancellationRequested)
            {
                throw;
            }

            string partialStdout = string.Empty;
            try
            {
                await Task.WhenAny(stdoutTask, Task.Delay(2000)).ConfigureAwait(false);
                if (stdoutTask.IsCompletedSuccessfully)
                {
                    partialStdout = stdoutTask.Result.Trim();
                }
            }
            catch
            {
                // Abaikan error pembacaan parsial saat timeout
            }

            return new ProcessExecutionResult(
                -1,
                partialStdout,
                $"Process timed out after {effectiveTimeout.TotalSeconds:0}s.",
                true);
        }
    }
}
