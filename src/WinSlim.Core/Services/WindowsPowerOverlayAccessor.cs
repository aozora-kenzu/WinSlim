using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Services;

// Implementasi native Windows Power Mode Overlay via powrprof.dll agar perubahan Default <-> Best Performance langsung aktif tanpa menulis key HKLM milik SYSTEM
[SupportedOSPlatform("windows")]
public sealed class WindowsPowerOverlayAccessor : IPowerOverlayAccessor
{
    public Guid GetActiveOverlayScheme()
    {
        try
        {
            var hr = PowerGetActualOverlayScheme(out var actual);
            return hr == 0 ? actual : Guid.Empty;
        }
        catch
        {
            return Guid.Empty;
        }
    }

    public void SetActiveOverlayScheme(Guid schemeGuid)
    {
        var hr = PowerSetActiveOverlayScheme(schemeGuid);
        if (hr != 0)
        {
            throw new Win32Exception(unchecked((int)hr), $"PowerSetActiveOverlayScheme failed with error code 0x{hr:X8}.");
        }
    }

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActualOverlayScheme(out Guid actualOverlayGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveOverlayScheme(Guid overlaySchemeGuid);
}
