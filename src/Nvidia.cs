using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.IO;
using System.Threading;
using Data=System.Collections.Generic.Dictionary<string,object>;

static class Gpu {
    const string dll="nvml.dll";
    [DllImport(dll)]static extern int nvmlInit_v2();
    [DllImport(dll)]static extern int nvmlShutdown();
    [DllImport(dll)]static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr h);
    [DllImport(dll)]static extern int nvmlDeviceGetPowerUsage(IntPtr h,out uint v);
    [DllImport(dll)]static extern int nvmlDeviceGetPowerManagementLimit(IntPtr h,out uint v);
    [DllImport(dll)]static extern int nvmlDeviceGetPowerManagementDefaultLimit(IntPtr h,out uint v);
    [DllImport(dll)]static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr h,out uint v);
    [DllImport(dll)]static extern int nvmlDeviceGetPowerManagementLimitConstraints(IntPtr h,out uint min,out uint max);
    [DllImport(dll)]static extern int nvmlDeviceGetUtilizationRates(IntPtr h,out Util u);
    [DllImport(dll)]static extern int nvmlDeviceGetMemoryInfo(IntPtr h,out Mem m);
    [DllImport(dll)]static extern int nvmlDeviceGetClockInfo(IntPtr h,int type,out uint v);
    [DllImport(dll)]static extern int nvmlDeviceGetTemperature(IntPtr h,int type,out uint v);
    [DllImport(dll)]static extern int nvmlDeviceGetPerformanceState(IntPtr h,out uint v);
    [DllImport(dll)]static extern int nvmlDeviceGetName(IntPtr h,System.Text.StringBuilder name,uint size);
    struct Util{public uint core,mem;}
    struct Mem{public ulong total,free,used;}
    static IntPtr dev;
    public static void Close(){if(dev!=IntPtr.Zero)nvmlShutdown();dev=IntPtr.Zero;}
    public static void Sample(Data d) {
        if(dev==IntPtr.Zero){
            if(nvmlInit_v2()!=0)return;
            if(nvmlDeviceGetHandleByIndex_v2(0,out dev)!=0){nvmlShutdown();return;}
        }
        uint v,max;Util u; Mem m;
        var name=new System.Text.StringBuilder(128);
        if(nvmlDeviceGetName(dev,name,128)==0)d["gpu"]=name.ToString();
        if(nvmlDeviceGetTemperature(dev,0,out v)==0&&v>0)d["nvTemp"]=v;
        if(nvmlDeviceGetPowerUsage(dev,out v)==0)d["gw"]=Math.Round(v/1000.0,2);
        if(nvmlDeviceGetEnforcedPowerLimit(dev,out v)==0)d["limit"]=v/1000.0;
        int rc=nvmlDeviceGetPowerManagementLimit(dev,out v);
        d["requestStatus"]=rc;
        if(rc==0)d["request"]=v/1000.0;
        if(nvmlDeviceGetPowerManagementDefaultLimit(dev,out v)==0)d["def"]=v/1000.0;
        if(nvmlDeviceGetPowerManagementLimitConstraints(dev,out v,out max)==0){d["min"]=v/1000.0;d["max"]=max/1000.0;}
        if(nvmlDeviceGetUtilizationRates(dev,out u)==0){d["gpuLoad"]=u.core;d["memLoad"]=u.mem;}
        if(nvmlDeviceGetMemoryInfo(dev,out m)==0){d["vram"]=m.used>>20;d["vramTotal"]=m.total>>20;}
        if(nvmlDeviceGetClockInfo(dev,0,out v)==0)d["clock"]=v;
        if(nvmlDeviceGetClockInfo(dev,2,out v)==0)d["memClock"]=v;
        if(nvmlDeviceGetPerformanceState(dev,out v)==0)d["state"]="P"+v;
    }
}
