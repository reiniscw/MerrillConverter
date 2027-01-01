using System.Runtime.InteropServices;

namespace MerrillConverter.DrawingTool;

/// <summary>
/// Loads an icon of one size from an ICO file with user32, the way Windows
/// loads the icons of windows and of the taskbar, and reports the size and
/// colour depth of the icon that Windows made from it.
/// </summary>
internal static class NativeIcon
{
    private const uint ImageIcon = 1;
    private const uint LoadFromFile = 0x0010;

    public static (int Width, int Height, int BitsPerPixel)? Load(string path, int size)
    {
        IntPtr icon = LoadImage(IntPtr.Zero, Path.GetFullPath(path), ImageIcon, size, size, LoadFromFile);
        if (icon == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            if (!GetIconInfo(icon, out IconInfo info))
            {
                return null;
            }

            try
            {
                if (info.Color == IntPtr.Zero || GetObject(info.Color, Marshal.SizeOf<BitmapInfo>(), out BitmapInfo bitmap) == 0)
                {
                    return null;
                }

                return (bitmap.Width, bitmap.Height, bitmap.BitsPixel);
            }
            finally
            {
                DeleteObject(info.Mask);
                DeleteObject(info.Color);
            }
        }
        finally
        {
            DestroyIcon(icon);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        public int IsIcon;
        public int HotspotX;
        public int HotspotY;
        public IntPtr Mask;
        public IntPtr Color;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public int Type;
        public int Width;
        public int Height;
        public int WidthBytes;
        public ushort Planes;
        public ushort BitsPixel;
        public IntPtr Bits;
    }

    [DllImport("user32.dll", EntryPoint = "LoadImageW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadImage(IntPtr instance, string name, uint type, int width, int height, uint load);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetIconInfo(IntPtr icon, out IconInfo info);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")]
    private static extern int GetObject(IntPtr handle, int size, out BitmapInfo bitmap);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr handle);
}
