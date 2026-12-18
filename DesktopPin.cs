using System;
using System.Runtime.InteropServices;

// Windows Shell's per-window pinning service is undocumented. Keep it optional
// and never pin the whole application or change the active desktop.
internal static class DesktopPin
{
    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IServices
    {
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object QueryService(ref Guid service, ref Guid iid);
    }

    [ComImport, Guid("1841C6D7-4F9D-42C0-AF41-8747538F10E5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IViews
    {
        void GetViews();
        void GetViewsByZOrder();
        void GetViewsByAppId();
        void GetViewForHwnd(IntPtr handle, out IntPtr view);
    }

    [ComImport, Guid("4CE81583-1E4C-4632-A621-07A53543148F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPins
    {
        void IsAppPinned();
        void PinApp();
        void UnpinApp();
        [return: MarshalAs(UnmanagedType.Bool)]
        bool IsViewPinned(IntPtr view);
        void PinView(IntPtr view);
        void UnpinView(IntPtr view);
    }

    // A null request queries the actual shell state without changing it.
    internal static bool? Apply(IntPtr hwnd, bool? request)
    {
        if(hwnd == IntPtr.Zero) return null;
        IntPtr view = IntPtr.Zero;
        try
        {
            var clsid = new Guid("C2F03A33-21F5-47FA-B4BB-156362A2F239");
            var shell = (IServices)Activator.CreateInstance(Type.GetTypeFromCLSID(clsid, true)!)!;
            var collection = typeof(IViews).GUID;
            var views = (IViews)shell.QueryService(ref collection, ref collection);
            views.GetViewForHwnd(hwnd, out view);
            if(view == IntPtr.Zero) return null;
            var service = new Guid("B5A399E7-1C87-46B8-88E9-FC5747B171BD");
            var iid = typeof(IPins).GUID;
            var pins = (IPins)shell.QueryService(ref service, ref iid);
            var current = pins.IsViewPinned(view);
            if(request == null || request == current) return current;
            if(request.Value) pins.PinView(view);
            else pins.UnpinView(view);
            return pins.IsViewPinned(view);
        }
        catch(Exception e) when(e is COMException or InvalidCastException or UnauthorizedAccessException or
            System.Reflection.TargetInvocationException or TypeLoadException or ArgumentException or NotSupportedException)
        {
            return null;
        }
        finally { if(view != IntPtr.Zero) Marshal.Release(view); }
    }
}
