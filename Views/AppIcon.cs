using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GpuManager.Views;

/// <summary>
/// 从 exe 自身的 Win32 图标资源取窗口图标。
/// 直接按 256px 取，避免高 DPI 下用 32px 放大导致模糊；不额外打包 ico，省体积。
/// </summary>
internal static class AppIcon
{
    private const int BestSize = 256;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int PrivateExtractIcons(
        string szFileName, int nIconIndex, int cxIcon, int cyIcon,
        IntPtr[] phicon, int[] piconid, int nIcons, int flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static ImageSource? _cached;

    public static ImageSource? Load()
    {
        if (_cached != null)
        {
            return _cached;
        }

        var path = Assembly.GetExecutingAssembly().Location;

        // 先按 256 取（多尺寸 ico 会自动选中最佳匹配）
        _cached = FromShell(path, BestSize) ?? FromShell(path, 32);
        if (_cached != null)
        {
            _cached.Freeze();
            return _cached;
        }

        // 兜底：关联图标（32px）
        try
        {
            using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(path))
            {
                if (icon == null)
                {
                    return null;
                }

                _cached = Imaging.CreateBitmapSourceFromHIcon(
                    icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                _cached.Freeze();
                return _cached;
            }
        }
        catch
        {
            return null;
        }
    }

    private static ImageSource? FromShell(string path, int size)
    {
        var handles = new IntPtr[1];
        var ids = new int[1];
        try
        {
            var count = PrivateExtractIcons(path, 0, size, size, handles, ids, 1, 0);
            if (count <= 0 || handles[0] == IntPtr.Zero)
            {
                return null;
            }

            return Imaging.CreateBitmapSourceFromHIcon(
                handles[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        }
        catch
        {
            return null;
        }
        finally
        {
            if (handles[0] != IntPtr.Zero)
            {
                DestroyIcon(handles[0]);
            }
        }
    }
}
