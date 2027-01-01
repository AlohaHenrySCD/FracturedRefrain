using System;
using System.Runtime.InteropServices;
using System.Text;

namespace FracturedRefrain.Common.SeaStation;

// A private Windows OpenGL context runs the original colour study. No FNA context,
// window or device state is shared with the game.
internal sealed class SeaContext : IDisposable
{
    private nint window, dc, context;
    private uint program;
    private const int Texture = 0x0DE1;
    private const int Framebuffer = 0x8D40;
    private const int Rgba = 0x1908;
    private const int UnsignedByte = 0x1401;

    [StructLayout(LayoutKind.Sequential)]
    private struct Format
    {
        public ushort Size, Version;
        public uint Flags;
        public byte Type, Bits;
        public byte Red, R, Green, G, Blue, B, Alpha, A, Accum, Ar, Ag, Ab, Aa;
        public byte Depth, Stencil, Aux, Layer, Unused;
        public uint Mask, Visible, Damage;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowExW(int ex, string type, string title, int style, int x, int y,
        int width, int height, nint parent, nint menu, nint module, nint data);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint window);
    [DllImport("gdi32.dll")] private static extern int ChoosePixelFormat(nint dc, ref Format format);
    [DllImport("gdi32.dll")] private static extern bool SetPixelFormat(nint dc, int index, ref Format format);
    private const string GL = "opengl32.dll";
    [DllImport(GL)] private static extern nint wglCreateContext(nint dc);
    [DllImport(GL)] private static extern bool wglMakeCurrent(nint dc, nint context);
    [DllImport(GL)] private static extern bool wglDeleteContext(nint context);
    [DllImport(GL)] private static extern nint wglGetProcAddress(string name);
    [DllImport(GL)] private static extern void glGenTextures(int count, out uint id);
    [DllImport(GL)] private static extern void glBindTexture(int target, uint id);
    [DllImport(GL)] private static extern void glTexParameteri(int target, int p, int value);
    [DllImport(GL)] private static extern void glTexImage2D(int target, int level, int format,
        int width, int height, int border, int layout, int type, byte[] data);
    [DllImport(GL)] private static extern void glViewport(int x, int y, int width, int height);
    [DllImport(GL)] private static extern void glDrawArrays(int mode, int start, int count);
    [DllImport(GL)] private static extern void glReadPixels(int x, int y, int w, int h, int layout, int type, [Out] byte[] dest);
    [DllImport(GL)] private static extern int glGetError();

    private delegate uint Create(int kind);
    private delegate void Source(uint shader, int count, string[] lines, nint lengths);
    private delegate void ObjectAction(uint id);
    private delegate uint NewProgram();
    private delegate void Attach(uint program, uint id);
    private delegate void Status(uint id, int key, out int value);
    private delegate void Log(uint id, int size, out int length, StringBuilder text);
    private delegate void Generate(int count, out uint id);
    private delegate void Bind(int target, uint id);
    private delegate void Connect(int target, int point, int kind, uint id, int level);
    private delegate uint Check(int target);
    private delegate int Location(uint program, string name);
    private delegate void Integer(int location, int value);
    private delegate void Scalar(int location, float value);
    private delegate void Pair(int location, float a, float b);
    private delegate void Quad(int location, float a, float b, float c, float d);
    private Location locate;
    private Scalar scalar;
    private Quad quad;

    private static T Load<T>(string name) where T : Delegate
    {
        nint address = wglGetProcAddress("gl" + name);
        if (address == -1 || (nuint)address < 4) throw new NotSupportedException(name);
        return Marshal.GetDelegateForFunctionPointer<T>(address);
    }

    private static void CheckStatus(uint id, bool link)
    {
        string kind = link ? "Program" : "Shader";
        Load<Status>("Get" + kind + "iv")(id, link ? 0x8B82 : 0x8B81, out int ok);
        if (ok != 0) return;
        var message = new StringBuilder(4096);
        Load<Log>("Get" + kind + "InfoLog")(id, message.Capacity, out _, message);
        throw new InvalidOperationException(message.ToString());
    }

    private void Compile(int kind, string code)
    {
        uint shader = Load<Create>("CreateShader")(kind);
        Load<Source>("ShaderSource")(shader, 1, [code], 0);
        Load<ObjectAction>("CompileShader")(shader);
        CheckStatus(shader, false);
        Load<Attach>("AttachShader")(program, shader);
    }

    private static uint Upload(int width, int height, byte[] data)
    {
        glGenTextures(1, out uint id);
        glBindTexture(Texture, id);
        glTexImage2D(Texture, 0, 0x8058, width, height, 0, Rgba, UnsignedByte, data);
        glTexParameteri(Texture, 0x2802, 0x812F);
        glTexParameteri(Texture, 0x2803, 0x812F);
        glTexParameteri(Texture, 0x2800, 0x2601);
        glTexParameteri(Texture, 0x2801, data == null ? 0x2601 : 0x2703);
        if (data != null) Load<ObjectAction>("GenerateMipmap")(Texture);
        return id;
    }

    internal readonly record struct Image(int Width, int Height, byte[] Pixels);
    // Each side of the join gets a guard row for bilinear sampling at close zoom.
    internal const int Width = 1792, Height = 1008, AtlasStart = Height + 2;
    internal const int StripHeight = 14 * 16 + 2, DetailStart = AtlasStart + StripHeight * 2;
    // Two close-up ranges in a single row, with a tile of filtering margin.
    internal const int Canopy = 112 - 81, Cabin = 112 + 55, Split = 35 + 2;
    // At close zoom reserve columns 0..25 of each ordinary strip for
    // the two halves of the lights. The deck and station sign stay put.
    internal const int West = 112 - 101, Middle = 112 - 34, East = 112 + 87, Signal = 112 - 24;
    internal const int Full = DetailStart + 12 * 32 + 2;

    internal void Start(string fragment, Image[] sources)
    {
        window = CreateWindowExW(0, "STATIC", "", unchecked((int)0x80000000), 0, 0, 1, 1, 0, 0, 0, 0);
        if (window == 0) throw new InvalidOperationException("No offscreen window");
        dc = GetDC(window);
        var format = new Format { Size = (ushort)Marshal.SizeOf<Format>(), Version = 1, Flags = 0x24, Bits = 32 };
        int index = ChoosePixelFormat(dc, ref format);
        if (index == 0 || !SetPixelFormat(dc, index, ref format) ||
            (context = wglCreateContext(dc)) == 0 || !wglMakeCurrent(dc, context))
            throw new NotSupportedException("No OpenGL context");

        program = Load<NewProgram>("CreateProgram")();
        Compile(0x8B31, "#version 330\nvoid main(){vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);gl_Position=vec4(p*2.-1.,0.,1.);}");
        Compile(0x8B30, fragment);
        Load<ObjectAction>("LinkProgram")(program);
        CheckStatus(program, true);
        Load<ObjectAction>("UseProgram")(program);
        locate = Load<Location>("GetUniformLocation");
        scalar = Load<Scalar>("Uniform1f");
        quad = Load<Quad>("Uniform4f");
        var pair = Load<Pair>("Uniform2f");
        pair(locate(program, "resolution"), 1672, 941);
        pair(locate(program, "viewport"), Width, Height);
        Set("atlasStart", AtlasStart);
        Set("stripHeight", StripHeight);
        quad(locate(program, "closeStrip"), DetailStart, Split, Canopy - 1, Cabin - 1 - Split);
        quad(locate(program, "lightOffsets"), West - 1, Middle - 7, East - 13, Signal - 19);
        Set("span", 34);
        Set("strength", 1);
        Set("tide", 2);

        Load<Generate>("GenFramebuffers")(1, out uint fbo);
        Load<Bind>("BindFramebuffer")(Framebuffer, fbo);
        Load<Connect>("FramebufferTexture2D")(Framebuffer, 0x8CE0, Texture, Upload(Width, Full, null), 0);
        if (Load<Check>("CheckFramebufferStatus")(Framebuffer) != 0x8CD5)
            throw new NotSupportedException("Incomplete sea framebuffer");
        string[] names = ["photo", "dayTex", "duskTex", "firstTex", "blueTex", "trainTex", "roomTex", "canopyTex", "cabinTex", "lampTex", "signalTex"];
        Set("painted", sources[7].Pixels != null ? 1 : 0);
        Set("paintedLights", sources[9].Pixels != null ? 1 : 0);
        for (int i = 0; i < sources.Length; i++)
        {
            if (sources[i].Pixels == null) continue;
            Load<ObjectAction>("ActiveTexture")((uint)(0x84C0 + i));
            Image src = sources[i];
            Upload(src.Width, src.Height, src.Pixels);
            Load<Integer>("Uniform1i")(locate(program, names[i]), i);
        }
        if (glGetError() != 0) throw new InvalidOperationException("Sea texture setup failed");
    }

    private void Set(string name, float value) => scalar(locate(program, name), value);

    internal void Render(float t, float waves, float opening, float detail, int rows, byte[] dest)
    {
        var light = SeaLight.Weights(t);
        quad(locate(program, "w"), light.X, light.Y, light.Z, light.W);
        float mt = t >= 103 ? t - 120 : t;
        float train = 103 + (t - 103) * 20;
        Set("opening", opening);
        Set("detailMix", detail);
        Set("hour", t);
        Set("time", waves);
        Set("dark", SeaLight.Night(light));
        Set("dawn", SeaLight.Smooth(-11, 0, mt) * (1 - SeaLight.Smooth(1.5f, 13, mt)));
        Set("starsOn", mt <= 12 ? 1 - SeaLight.Smooth(-7, 7, mt) : SeaLight.Smooth(45, 88, t));
        Set("seaOn", mt <= 12 ? 1 - SeaLight.Smooth(-3.4f, 10.7f, mt) : SeaLight.Smooth(60, 95, t));
        Set("afterglow", SeaLight.Smooth(31, 45, t) * (1 - SeaLight.Smooth(45, 74, t)));
        Set("trainTime", train);
        Set("pass", SeaLight.Smooth(94, 99, train) * (1 - SeaLight.Smooth(111, 116, train)));
        glViewport(0, 0, Width, rows);
        glDrawArrays(4, 0, 3);
        glReadPixels(0, 0, Width, rows, Rgba, UnsignedByte, dest);
        if (glGetError() != 0) throw new InvalidOperationException("Sea frame failed");
    }

    public void Dispose()
    {
        if (context != 0)
        {
            wglMakeCurrent(0, 0);
            wglDeleteContext(context);
        }
        if (dc != 0) ReleaseDC(window, dc);
        if (window != 0) DestroyWindow(window);
    }
}
