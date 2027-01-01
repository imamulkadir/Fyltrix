using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Fyltrix.Core.Pdf;

/// <summary>Windows' own PDF engine (Windows.Data.Pdf), called directly. The ready-made .NET library for it covers all of Windows and is
/// 25 MB large, for the few calls needed here. Not for the UI thread; one call at a time for each document.</summary>
internal sealed unsafe class WindowsPdf : IDisposable
{
    private nint _document;
    private WindowsPdf(nint document) => _document = document;

    /// <summary>From a copy in memory: the file itself stays free.</summary>
    public static WindowsPdf Load(byte[] pdf)
    {
        nint stream = NewStream();
        try
        {
            var io = AsIStream(stream);
            try { io.Write(pdf, pdf.Length, 0); io.Seek(0, 0, 0); io.Commit(0); }
            finally { Marshal.ReleaseComObject(io); }
            return FromStream(stream, null);
        }
        finally { Marshal.Release(stream); }
    }

    public static WindowsPdf Load(string path, string? password)
    {
        Start();
        Check(CreateRandomAccessStreamOnFile(path, 0, IRandomAccessStream, out nint stream));
        try { return FromStream(stream, password); }
        finally { Marshal.Release(stream); } // the document has it
    }

    private static WindowsPdf FromStream(nint stream, string? password)
    {
        nint name = Text("Windows.Data.Pdf.PdfDocument"), word = password == null ? 0 : Text(password), statics = 0, loading = 0;
        try
        {
            Check(RoGetActivationFactory(name, IPdfDocumentStatics, out statics));
            Check(password == null
                ? ((delegate* unmanaged[Stdcall]<nint, nint, out nint, int>)Method(statics, 8))(statics, stream, out loading)
                : ((delegate* unmanaged[Stdcall]<nint, nint, nint, out nint, int>)Method(statics, 9))(statics, stream, word, out loading));
            Wait(loading);
            Check(((delegate* unmanaged[Stdcall]<nint, out nint, int>)Method(loading, 8))(loading, out nint document));
            return new WindowsPdf(document);
        }
        finally { Release(loading); Release(statics); WindowsDeleteString(word); WindowsDeleteString(name); }
    }

    public int PageCount
    {
        get
        {
            Check(((delegate* unmanaged[Stdcall]<nint, out uint, int>)Method(_document, 7))(_document, out uint count));
            GC.KeepAlive(this);
            return (int)count;
        }
    }

    /// <summary>In DIPs (1/96 inch).</summary>
    public (double Width, double Height) PageSize(int page)
    {
        nint p = Page(page);
        try
        {
            Check(((delegate* unmanaged[Stdcall]<nint, out SizeF, int>)Method(p, 10))(p, out var size));
            return (size.Width, size.Height);
        }
        finally { Close(p); }
    }

    /// <summary>The page as a picture file. The engine applies the display's scale to the width.</summary>
    public MemoryStream Render(int page, int width)
    {
        nint p = Page(page), name = Text("Windows.Data.Pdf.PdfPageRenderOptions"), made = 0, options = 0, stream = 0, drawing = 0;
        try
        {
            Check(RoActivateInstance(name, out made));
            Check(Marshal.QueryInterface(made, in IPdfPageRenderOptions, out options));
            Check(((delegate* unmanaged[Stdcall]<nint, uint, int>)Method(options, 9))(options, (uint)width));
            stream = NewStream();
            Check(((delegate* unmanaged[Stdcall]<nint, nint, nint, out nint, int>)Method(p, 7))(p, stream, options, out drawing));
            SignalWhenDone(drawing);
            Wait(drawing);
            Check(((delegate* unmanaged[Stdcall]<nint, int>)Method(drawing, 8))(drawing));
            return Read(stream);
        }
        finally { Release(drawing); Release(stream); Release(options); Release(made); WindowsDeleteString(name); Close(p); }
    }

    private nint Page(int page)
    {
        ObjectDisposedException.ThrowIf(_document == 0, this);
        Check(((delegate* unmanaged[Stdcall]<nint, uint, out nint, int>)Method(_document, 6))(_document, (uint)page, out nint p));
        GC.KeepAlive(this);
        return p;
    }

    public void Dispose() { Release(Interlocked.Exchange(ref _document, 0)); GC.SuppressFinalize(this); }
    ~WindowsPdf() => Release(_document);

    // ------------------------------------------------------------------ streams

    private static nint NewStream()
    {
        Start();
        nint name = Text("Windows.Storage.Streams.InMemoryRandomAccessStream"), made = 0;
        try
        {
            Check(RoActivateInstance(name, out made));
            Check(Marshal.QueryInterface(made, in IRandomAccessStream, out nint stream));
            return stream;
        }
        finally { Release(made); WindowsDeleteString(name); }
    }

    private static IStream AsIStream(nint stream)
    {
        Check(CreateStreamOverRandomAccessStream(stream, typeof(IStream).GUID, out var io));
        return io;
    }

    private static MemoryStream Read(nint stream)
    {
        var io = AsIStream(stream);
        try
        {
            io.Seek(0, 0, 0);
            var all = new MemoryStream();
            var part = new byte[256 * 1024];
            int read;
            do
            {
                io.Read(part, part.Length, (nint)(&read));
                all.Write(part, 0, read);
            } while (read > 0);
            all.Position = 0;
            return all;
        }
        finally { Marshal.ReleaseComObject(io); }
    }

    // ------------------------------------------------------------------ calling Windows Runtime

    /// <summary>The place in an interface's table; the first six are the same everywhere.</summary>
    private static nint Method(nint on, int index) => (*(nint**)on)[index];
    private static void Release(nint p) { if (p != 0) Marshal.Release(p); }
    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    private static void Close(nint p)
    {
        if (Marshal.QueryInterface(p, in IClosable, out nint closable) >= 0)
        {
            ((delegate* unmanaged[Stdcall]<nint, int>)Method(closable, 6))(closable);
            Marshal.Release(closable);
        }
        Marshal.Release(p);
    }

    /// <summary>Drawing takes a while: Windows says when it is done, which is sooner than looking again and again.</summary>
    private static void SignalWhenDone(nint action)
    {
        var done = new ManualResetEventSlim(); // not disposed: Windows may still be in Set when this goes on
        var handler = new DoneHandler(done);
        nint native = Marshal.GetComInterfaceForObject<DoneHandler, IAsyncActionCompletedHandler>(handler);
        try { if (((delegate* unmanaged[Stdcall]<nint, nint, int>)Method(action, 6))(action, native) >= 0) done.Wait(); }
        finally { Marshal.Release(native); }
    }

    [ComImport, Guid("A4ED5C81-76C9-40BD-8BE6-B1D90FB20AE7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAsyncActionCompletedHandler { [PreserveSig] int Invoke(nint action, int status); }
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    private sealed class DoneHandler(ManualResetEventSlim done) : IAsyncActionCompletedHandler { public int Invoke(nint action, int status) { done.Set(); return 0; } }

    /// <summary>Until the operation has ended; throws what went wrong in it.</summary>
    private static void Wait(nint operation)
    {
        Check(Marshal.QueryInterface(operation, in IAsyncInfo, out nint info));
        try
        {
            var clock = Stopwatch.StartNew();
            while (true)
            {
                Check(((delegate* unmanaged[Stdcall]<nint, out int, int>)Method(info, 7))(info, out int status));
                if (status == 1) return;
                if (status == 2) throw new OperationCanceledException();
                if (status == 3)
                {
                    Check(((delegate* unmanaged[Stdcall]<nint, out int, int>)Method(info, 8))(info, out int error));
                    Check(error);
                    throw new COMException("The PDF could not be read.");
                }
                if (clock.ElapsedMilliseconds < 4) Thread.Yield(); else Thread.Sleep(1);
            }
        }
        finally { Marshal.Release(info); }
    }

    private static nint Text(string s) { Check(WindowsCreateString(s, s.Length, out nint text)); return text; }

    private static readonly Lazy<bool> Started = new(() => { CoIncrementMTAUsage(out _); return true; }); // for threads that haven't set up COM themselves
    private static void Start() => _ = Started.Value;

    private static readonly Guid IPdfDocumentStatics = new("433A0B5F-C007-4788-90F2-08143D922599"), IPdfPageRenderOptions = new("3C98056F-B7CF-4C29-9A04-52D90267F425"),
        IRandomAccessStream = new("905A0FE1-BC53-11DF-8C49-001E4FC686DA"), IAsyncInfo = new("00000036-0000-0000-C000-000000000046"), IClosable = new("30D5A829-7FA4-4026-83BB-D75BAE4EA99E");

    [StructLayout(LayoutKind.Sequential)] private struct SizeF { public float Width, Height; }

    [DllImport("combase.dll")] private static extern int RoGetActivationFactory(nint name, in Guid iid, out nint factory);
    [DllImport("combase.dll")] private static extern int RoActivateInstance(nint name, out nint made);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)] private static extern int WindowsCreateString(string text, int length, out nint made);
    [DllImport("combase.dll")] private static extern int WindowsDeleteString(nint text);
    [DllImport("ole32.dll")] private static extern int CoIncrementMTAUsage(out nint cookie);
    [DllImport("shcore.dll")] private static extern int CreateStreamOverRandomAccessStream(nint stream, in Guid iid, out IStream made);
    [DllImport("shcore.dll", CharSet = CharSet.Unicode)] private static extern int CreateRandomAccessStreamOnFile(string path, uint access, in Guid iid, out nint stream);
}
