using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Glasshouse.Rendering {

// Only the glass uses Direct2D. The existing layered window still consumes a
// premultiplied BGRA bitmap, so a completed frame needs no live swap chain.
sealed class DirectGlass : IDisposable {
    const int BGRA8 = 87, Premultiplied = 1;
    const int Target = 1, CannotDraw = 2, CpuRead = 4;
    static readonly Guid DxgiDevice = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
    static readonly Guid Gaussian = new Guid("1feb6d69-2fe6-4ac9-8c58-1d7f93e7a6a5");
    static readonly Guid Saturation = new Guid("5cb2d9cf-327d-459f-a0ce-40c0b2086bf7");

    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo {
        public int format, alpha;
        public float dpiX, dpiY;
        public int options;
        public IntPtr colorContext;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Mapped { public int stride; public IntPtr pixels; }

    [DllImport("d3d11.dll", ExactSpelling=true)]
    static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr software, int flags,
        IntPtr levels, int count, int sdk, out IntPtr d3d, out int level, out IntPtr immediate);
    [DllImport("d2d1.dll", ExactSpelling=true)]
    static extern int D2D1CreateDevice(IntPtr dxgi, IntPtr options, out IntPtr device);

    // Native COM slots, including inherited IUnknown, from d2d1.h and d2d1_1.h.
    // The project targets Windows x64. Every output interface is owned exactly once.
    delegate int NewContext(IntPtr self, int options, out IntPtr dc);
    delegate int NewBitmap(IntPtr self, Size size, IntPtr data, int pitch, ref BitmapInfo info, out IntPtr bitmap);
    delegate int NewEffect(IntPtr self, ref Guid id, out IntPtr effect);
    delegate void SetInput(IntPtr self, int index, IntPtr image, int invalidate);
    delegate int SetFloat(IntPtr self, int index, int type, ref float value, int bytes);
    delegate int SetEnum(IntPtr self, int index, int type, ref int value, int bytes);
    delegate void GetOutput(IntPtr self, out IntPtr image);
    delegate void SetTarget(IntPtr self, IntPtr bitmap);
    delegate void Begin(IntPtr self);
    delegate void DrawImage(IntPtr self, IntPtr image, ref PointF offset, IntPtr rect, int interpolation, int composite);
    delegate int End(IntPtr self, IntPtr tag1, IntPtr tag2);
    delegate int CopyBitmap(IntPtr self, IntPtr dest, IntPtr source, IntPtr bounds);
    delegate int Map(IntPtr self, int flags, out Mapped data);
    delegate int Unmap(IntPtr self);

    static T Method<T>(IntPtr obj, int slot) where T : class {
        IntPtr table = Marshal.ReadIntPtr(obj);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(
            Marshal.ReadIntPtr(table, slot * IntPtr.Size), typeof(T));
    }
    static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
    static void Release(ref IntPtr p) {
        if (p != IntPtr.Zero) { Marshal.Release(p); p = IntPtr.Zero; }
    }

    IntPtr context;
    readonly List<IntPtr> resources = new List<IntPtr>();
    IntPtr blur, output, target, staging;
    Bitmap source;
    public bool Software { get; private set; }
    public DirectGlass(bool software) {
        Software = software;
        IntPtr d3d = IntPtr.Zero, immediate = IntPtr.Zero, dxgi = IntPtr.Zero, device = IntPtr.Zero;
        try {
            int level;
            Check(D3D11CreateDevice(IntPtr.Zero, software ? 5 : 1, IntPtr.Zero, 0x20,
                IntPtr.Zero, 0, 7, out d3d, out level, out immediate));
            Guid iid = DxgiDevice;
            Check(Marshal.QueryInterface(d3d, ref iid, out dxgi));
            Check(D2D1CreateDevice(dxgi, IntPtr.Zero, out device));
            Check(Method<NewContext>(device, 4)(device, 0, out context));
        } finally {
            Release(ref device); Release(ref dxgi); Release(ref immediate); Release(ref d3d);
        }
    }

    IntPtr Own(IntPtr ptr) {
        if (ptr == IntPtr.Zero) throw new InvalidOperationException("Missing Direct2D resource.");
        resources.Add(ptr);
        return ptr;
    }
    IntPtr BitmapOf(Size size, int flags, IntPtr data, int pitch) {
        BitmapInfo info = new BitmapInfo { format=BGRA8, alpha=Premultiplied, dpiX=96, dpiY=96, options=flags };
        IntPtr bitmap;
        Check(Method<NewBitmap>(context, 57)(context, size, data, pitch, ref info, out bitmap));
        return Own(bitmap);
    }
    IntPtr Upload(Bitmap image) {
        var pixels = image.LockBits(new Rectangle(Point.Empty, image.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try { return BitmapOf(image.Size, 0, pixels.Scan0, pixels.Stride); }
        finally { image.UnlockBits(pixels); }
    }
    IntPtr Effect(Guid id, IntPtr input) {
        IntPtr effect;
        Check(Method<NewEffect>(context, 63)(context, ref id, out effect));
        Own(effect);
        Method<SetInput>(effect, 14)(effect, 0, input, 1);
        return effect;
    }
    static void Amount(IntPtr effect, float value) {
        Check(Method<SetFloat>(effect, 9)(effect, 0, 5, ref value, 4)); // D2D1_PROPERTY_TYPE_FLOAT
    }
    static void EnumValue(IntPtr effect, int index, int value) {
        Check(Method<SetEnum>(effect, 9)(effect, index, 11, ref value, 4));
    }
    IntPtr Result(IntPtr effect) {
        IntPtr img;
        Method<GetOutput>(effect, 18)(effect, out img);
        return Own(img);
    }

    // Keep input and target textures while the slider is being adjusted.
    void Prepare(Bitmap crop, Size size) {
        Reset();
        blur = Effect(Gaussian, Upload(crop));
        EnumValue(blur, 2, 1); // HARD border. Clamp to the monitor.
        IntPtr color = Effect(Saturation, Result(blur));
        Amount(color, 1.3f);
        output=Result(color);
        target = BitmapOf(size, Target, IntPtr.Zero, 0);
        staging = BitmapOf(size, CannotDraw | CpuRead, IntPtr.Zero, 0);
        source = crop;
    }

    public void Render(Bitmap crop,float sigma,byte[] dest) {
        Size size=crop.Size;
        if (crop != source) Prepare(crop,size);
        Amount(blur, sigma);
        var set = Method<SetTarget>(context, 74);
        set(context, target);
        try {
            PointF offset = PointF.Empty;
            Method<Begin>(context, 48)(context);
            // SOURCE_COPY covers the entire target, even after a device recreation.
            Method<DrawImage>(context, 83)(context, output, ref offset, IntPtr.Zero, 1, 10);
            Check(Method<End>(context, 49)(context, IntPtr.Zero, IntPtr.Zero));
        } finally { set(context, IntPtr.Zero); }
        Check(Method<CopyBitmap>(staging, 8)(staging, IntPtr.Zero, target, IntPtr.Zero));
        Mapped map;
        Check(Method<Map>(staging, 14)(staging, 1, out map));
        try {
            int row = size.Width * 4;
            if (map.stride < row || dest.Length != row * size.Height) throw new InvalidOperationException("Invalid glass surface.");
            for (int y=0; y<size.Height; y++)
                Marshal.Copy(IntPtr.Add(map.pixels, y * map.stride), dest, y * row, row);
        } finally { Check(Method<Unmap>(staging, 15)(staging)); }
    }
    public void Reset() {
        source = null;
        for (int i=resources.Count-1; i>=0; i--) Marshal.Release(resources[i]);
        resources.Clear();
    }
    public void Dispose() { Reset(); Release(ref context); }
}

}