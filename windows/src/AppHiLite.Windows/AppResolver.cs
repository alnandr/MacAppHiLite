using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace AppHiLite.Windows;

/// <summary>
/// Asks the shell which app ID the taskbar assigns to a window. Most desktop apps declare no
/// ID, and no documented API reports the one Windows assigns. This interface is undocumented
/// but unchanged since Windows 8. When it is unavailable, callers use the documented sources.
/// Confined to one STA thread.
/// </summary>
internal sealed unsafe class AppResolver : IDisposable
{
    private static readonly Guid Clsid = new("660B90C8-73A9-4B58-8CAE-355B7F55341B");
    private static readonly Guid Iid = new("DE25675A-72DE-44B4-9373-05170450C140");
    private const int GetAppIdForWindowSlot = 5;
    private const int GetAppIdForProcessSlot = 6;

    private IntPtr instance;
    public int CreateResult { get; }
    public bool Available => instance != IntPtr.Zero;

    public AppResolver()
    {
        const uint inprocServerAndHandler = 0x1 | 0x2;
        CreateResult = NativeMethods.CoCreateInstance(Clsid, IntPtr.Zero, inprocServerAndHandler, Iid, out instance);
        if (CreateResult < 0) instance = IntPtr.Zero;
    }

    public string? AppIdFor(IntPtr hwnd) => AppIdFor(hwnd, out _);

    public string? AppIdFor(IntPtr hwnd, out string detail)
    {
        detail = "unavailable";
        if (instance == IntPtr.Zero) return null;
        var vtable = *(IntPtr**)instance;
        var get = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int*, int*, int*, int>)vtable[GetAppIdForWindowSlot];
        IntPtr id = IntPtr.Zero;
        int prevented = 0, isExplicit = 0, embedded = 0;
        var hr = get(instance, hwnd, &id, &prevented, &isExplicit, &embedded);
        detail = $"hr=0x{hr:X8} explicit={isExplicit} preventPin={prevented} embedded={embedded}";
        if (hr < 0) return null;
        return NativeMethods.TakeCoTaskString(id);
    }

    /// <summary>ID the shell associates with a process, independent of any window.</summary>
    public string? AppIdForProcess(uint pid)
    {
        if (instance == IntPtr.Zero) return null;
        var vtable = *(IntPtr**)instance;
        var get = (delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int*, int*, int*, int>)vtable[GetAppIdForProcessSlot];
        IntPtr id = IntPtr.Zero;
        int prevented = 0, isExplicit = 0, embedded = 0;
        return get(instance, pid, &id, &prevented, &isExplicit, &embedded) < 0 ? null : NativeMethods.TakeCoTaskString(id);
    }

    public void Dispose()
    {
        if (instance == IntPtr.Zero) return;
        Marshal.Release(instance);
        instance = IntPtr.Zero;
    }

    public static string? WindowAppId(IntPtr hwnd)
    {
        try
        {
            if (NativeMethods.SHGetPropertyStoreForWindow(hwnd, typeof(IPropertyStore).GUID, out var store) != 0 || store == null)
                return null;
            try
            {
                if (store.GetValue(NativeMethods.PKEY_AppUserModel_ID, out var value) != 0) return null;
                try
                {
                    const ushort vtLpwstr = 31, vtBstr = 8;
                    if (value.vt is not (vtLpwstr or vtBstr) || value.pointerValue == IntPtr.Zero) return null;
                    var id = Marshal.PtrToStringUni(value.pointerValue);
                    return string.IsNullOrWhiteSpace(id) ? null : id;
                }
                finally { NativeMethods.PropVariantClear(ref value); }
            }
            finally { Marshal.ReleaseComObject(store); }
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { return null; }
    }

    public static void SetWindowAppId(IntPtr hwnd, string id)
    {
        if (NativeMethods.SHGetPropertyStoreForWindow(hwnd, typeof(IPropertyStore).GUID, out var store) != 0 || store == null)
            throw new InvalidOperationException("No property store.");
        var value = new NativeMethods.PROPVARIANT { vt = 31, pointerValue = Marshal.StringToCoTaskMemUni(id) };
        try { Marshal.ThrowExceptionForHR(store.SetValue(NativeMethods.PKEY_AppUserModel_ID, value)); }
        finally
        {
            NativeMethods.PropVariantClear(ref value);
            Marshal.ReleaseComObject(store);
        }
    }

    public static (string? Path, string? PackageAppId) ProcessIdentity(uint pid)
    {
        var process = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == IntPtr.Zero) return (null, null);
        try
        {
            var size = 1024;
            var path = new StringBuilder(size);
            var exe = NativeMethods.QueryFullProcessImageNameW(process, 0, path, ref size) ? path.ToString() : null;

            string? appId = null;
            uint length = 0;
            const int insufficientBuffer = 122;
            if (NativeMethods.GetApplicationUserModelId(process, ref length, null) == insufficientBuffer && length > 0)
            {
                var buffer = new StringBuilder((int)length);
                if (NativeMethods.GetApplicationUserModelId(process, ref length, buffer) == 0) appId = buffer.ToString();
            }
            return (exe, appId);
        }
        finally { NativeMethods.CloseHandle(process); }
    }

    /// <summary>The executable behind a taskbar app ID, from a path-style ID, the Start menu, or a taskbar pin.</summary>
    public static string? ExecutableFor(string appId)
    {
        var direct = TaskbarIdentity.PathFromAppId(appId, KnownFolder);
        if (direct != null) return AsExecutable(direct);
        return WithItem(@"shell:AppsFolder\" + appId, item => AsExecutable(Read(item, NativeMethods.PKEY_Link_TargetParsingPath)))
               ?? PinnedExecutableFor(appId);
    }

    /// <summary>Pins whose ID differs from the Start menu entry exist only in the pin folders.</summary>
    private static string? PinnedExecutableFor(string appId)
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Microsoft\Internet Explorer\Quick Launch\User Pinned");
        try
        {
            if (!Directory.Exists(root)) return null;
            foreach (var link in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
            {
                var target = WithItem(link, item =>
                    string.Equals(Read(item, NativeMethods.PKEY_AppUserModel_ID), appId, StringComparison.OrdinalIgnoreCase)
                        ? AsExecutable(Read(item, NativeMethods.PKEY_Link_TargetParsingPath)) : null);
                if (target != null) return target;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return null;
    }

    private static string? AsExecutable(string? path) =>
        path != null && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? path : null;

    private static string? WithItem(string parsingName, Func<IShellItem2, string?> read)
    {
        try
        {
            if (NativeMethods.SHCreateItemFromParsingName(parsingName, IntPtr.Zero, typeof(IShellItem2).GUID, out var item) != 0 || item == null)
                return null;
            try { return read(item); }
            finally { Marshal.ReleaseComObject(item); }
        }
        catch (Exception e) when (e is COMException or InvalidCastException or ArgumentException) { return null; }
    }

    private static string? Read(IShellItem2 item, NativeMethods.PROPERTYKEY key) =>
        item.GetString(key, out var text) == 0 ? NativeMethods.TakeCoTaskString(text) : null;

    private static string? KnownFolder(Guid id)
    {
        const uint dontVerify = 0x4000;
        return NativeMethods.SHGetKnownFolderPath(id, dontVerify, IntPtr.Zero, out var path) == 0
            ? NativeMethods.TakeCoTaskString(path) : null;
    }
}
