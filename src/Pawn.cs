using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.IO;
using System.Threading;
using Data=System.Collections.Generic.Dictionary<string,object>;

sealed class Pawn:IDisposable {
    public const string Lib=@"C:\Program Files\PawnIO\PawnIOLib.dll";
    [DllImport(Lib)]static extern int pawnio_open(out IntPtr h);
    [DllImport(Lib)]static extern int pawnio_load(IntPtr h,byte[] b,ulong size);
    [DllImport(Lib)]static extern int pawnio_execute(IntPtr h,string name,ulong[] input,ulong count,[Out]ulong[] output,ulong size,out ulong written);
    [DllImport(Lib)]static extern int pawnio_close(IntPtr h);
    IntPtr handle;
    public Pawn(bool ec){
        var b=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,ec?"LpcACPIEC.bin":"IntelMSR.bin"));
        using(var sha=SHA256.Create())Machine.Require(BitConverter.ToString(sha.ComputeHash(b)).Replace("-","")==
            (ec?"C38FD116E7AFF4D1FDB0A494E296BE0A6708E5A22FC72F14587442FB7F8F7906":"30A5A302283DE1E080DFEE99E686ECA91D7E53E911095CB91A320FB961F1CE12"),Locale.T("模块校验失败","Module verification failed"));
        Marshal.ThrowExceptionForHR(pawnio_open(out handle));
        try{Marshal.ThrowExceptionForHR(pawnio_load(handle,b,(ulong)b.Length));}catch{Dispose();throw;}
    }
    public ulong Call(string name,bool read,params ulong[] a){
        ulong n;ulong[] o=new ulong[1];
        Marshal.ThrowExceptionForHR(pawnio_execute(handle,name,a,(ulong)a.Length,o,read?1UL:0UL,out n));
        Machine.Require(!read||n==1,Locale.T("传感器没有响应","Sensor not responding"));return o[0];
    }
    public void Dispose(){if(handle!=IntPtr.Zero)pawnio_close(handle);handle=IntPtr.Zero;}
}

