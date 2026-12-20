using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GuoGuo
{
    // One no-activate, click-through surface. Reuse the DIB across frames.
    internal sealed class Overlay : Form
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Header
        {
            public uint size;
            public int width, height;
            public ushort planes, bits;
            public uint compression, imageBytes, xppm, yppm, used, important;
        }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct Blend { public byte op, flags, alpha, format; }

        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Header header, int usage, out IntPtr bits, IntPtr section, int offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll", SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr dest, ref Point to,
            ref Size size, IntPtr dc, ref Point from, int key, ref Blend blend, int flags);
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);

        Bitmap frame;
        IntPtr memory, dib, old;

        public Overlay()
        {
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x80000 | 0x20 | 0x08000000 | 0x80;
                return p;
            }
        }

        public void Present(Rectangle bounds, Action<Graphics> draw)
        {
            if (bounds.Width < 1 || bounds.Height < 1) return;
            if (frame == null || frame.Size != bounds.Size)
            {
                Release();
                memory = CreateCompatibleDC(IntPtr.Zero);
                Header info = new Header { size = 40, width = bounds.Width, height = -bounds.Height, planes = 1, bits = 32 };
                IntPtr bits;
                dib = CreateDIBSection(memory, ref info, 0, out bits, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero) throw new OutOfMemoryException("无法创建投影画布");
                old = SelectObject(memory, dib);
                frame = new Bitmap(bounds.Width, bounds.Height, 4 * bounds.Width, PixelFormat.Format32bppPArgb, bits);
            }
            using (var graphics = Graphics.FromImage(frame))
            {
                graphics.Clear(Color.Transparent);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                draw(graphics);
            }
            if (!Visible)
            {
                Bounds = bounds;
                Show();
                if (Environment.OSVersion.Version.Build >= 19041) SetWindowDisplayAffinity(Handle, 0x11);
            }
            Point target = bounds.Location, from = Point.Empty;
            Size size = bounds.Size;
            var blend = new Blend { alpha = 255, format = 1 };
            if (!UpdateLayeredWindow(Handle, IntPtr.Zero, ref target, ref size, memory, ref from, 0, ref blend, 2))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        public void Clear()
        {
            if (Visible) Hide();
            Release();
        }
        void Release()
        {
            if (frame != null) { frame.Dispose(); frame = null; }
            if (old != IntPtr.Zero) { SelectObject(memory, old); old = IntPtr.Zero; }
            if (dib != IntPtr.Zero) { DeleteObject(dib); dib = IntPtr.Zero; }
            if (memory != IntPtr.Zero) { DeleteDC(memory); memory = IntPtr.Zero; }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) Release();
            base.Dispose(disposing);
        }
    }
}
