using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Lobi.Web;

/// <summary>
/// Windows iş nesnesi (job object): tutamacı kapanınca içindeki süreçler de kapatılır. Lobi çökerse ya da
/// Görev Yöneticisi'nden kapatılırsa tutamacı Windows kapatır.
/// </summary>
internal sealed class SurecGrubu : IDisposable
{
    private const uint KapanincaKapat = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
    private const int GenisSinirBilgisi = 9; // JobObjectExtendedLimitInformation

    private readonly SafeFileHandle _tutamac;

    public SurecGrubu()
    {
        _tutamac = CreateJobObject(IntPtr.Zero, null);
        var sinirlar = new GenisSinirlar { Temel = { LimitFlags = KapanincaKapat } };
        if (_tutamac.IsInvalid
            || !SetInformationJobObject(_tutamac, GenisSinirBilgisi, ref sinirlar, Marshal.SizeOf<GenisSinirlar>()))
        {
            int hata = Marshal.GetLastPInvokeError();
            _tutamac.Dispose();
            throw new Win32Exception(hata);
        }
    }

    /// <summary>Süreci gruba alır; alınamayan süreç sahipsiz kalacağı için hata fırlatılır.</summary>
    public void Ekle(Process surec)
    {
        if (AssignProcessToJobObject(_tutamac, surec.SafeHandle))
            return;

        int hata = Marshal.GetLastPInvokeError();
        if (!surec.HasExited)
            throw new Win32Exception(hata);
    }

    public void Dispose() => _tutamac.Dispose();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateJobObject(IntPtr guvenlik, string? ad);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(
        SafeFileHandle grup, int bilgiTuru, ref GenisSinirlar bilgi, int uzunluk);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(SafeFileHandle grup, SafeProcessHandle surec);

    // Alan sırası ve boyutları Windows'un yapılarıyla aynı olmalı.
    [StructLayout(LayoutKind.Sequential)]
    private struct TemelSinirlar
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public nuint MinimumWorkingSetSize;
        public nuint MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GirisCikisSayaclari
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GenisSinirlar
    {
        public TemelSinirlar Temel;
        public GirisCikisSayaclari GirisCikis;
        public nuint ProcessMemoryLimit;
        public nuint JobMemoryLimit;
        public nuint PeakProcessMemoryUsed;
        public nuint PeakJobMemoryUsed;
    }
}
