using System;
using System.IO;
using System.Diagnostics;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace DriftLab
{
    // One instance, one reader. Never open a write handle. Never persist the HID path.
    public sealed class DeviceInfo
    {
        public string Transport, Revision, Hardware, Firmware, Update, Build, VersionStatus;
        public int InputLength, OutputLength, FeatureLength;
        public string Vid = "054C", Pid = "0CE6", Usage = "0001:0005";
        public override string ToString()
        {
            return string.Format("DualSense {0}:{1} {2} REV {3}, HID {4}/{5}/{6}, HW {7}, FW {8}, update {9}, build {10} ({11})",
                Vid,Pid,Transport,Revision,InputLength,OutputLength,FeatureLength,Hardware,Firmware,Update,Build,VersionStatus);
        }
    }

    public struct Sample
    {
        public long Us;
        public byte LX, LY, RX, RY, Id;
        public int Seq, Battery;
        // Only used live. Triggers and buttons are not written to diagnostic CSV files.
        public byte L2, R2, Buttons0, Buttons1, Buttons2;
        public int Axis(int a)
        {
            switch(a) { case 0:return LX; case 1:return LY; case 2:return RX; case 3:return RY; default:throw new ArgumentOutOfRangeException("a"); }
        }
        public static uint BluetoothCrc(byte[] p, int n)
        {
            uint crc = 0xffffffff;
            for (int i = -1; i < n; i++) {
                crc ^= i < 0 ? 0xA1u : p[i];
                for (int j = 0; j < 8; j++) crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0u);
            }
            return ~crc;
        }
        public static Sample Decode(byte[] p,int n,bool usb)
        {
            if(p == null || n < 10 || n > p.Length) throw new InvalidDataException("Rapport HID tronqué");
            bool simple = !usb && p[0] == 1 && (n == 10 || n == 78);
            if(usb ? (n != 64 || p[0] != 1) : !simple && (n != 78 || p[0] != 0x31))
                throw new InvalidDataException("Format HID non pris en charge.");
            if(!usb && !simple && BluetoothCrc(p,74) != BitConverter.ToUInt32(p,74))
                throw new InvalidDataException("CRC Bluetooth incorrect");
            int s = usb || simple ? 1 : 2;
            int b = simple ? 5 : s+7;
            return new Sample { Id=p[0], LX=p[s], LY=p[s+1], RX=p[s+2], RY=p[s+3], Seq=simple ? -1 : (int)p[s+6],
                Battery=simple ? -1 : (int)p[s+52], L2=p[simple ? 8 : s+4], R2=p[simple ? 9 : s+5],
                Buttons0=p[b], Buttons1=p[b+1], Buttons2=p[b+2] };
        }
    }

    public sealed partial class HidReader : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Attributes { public int Size; public ushort Vid,Pid,Rev; }
        [StructLayout(LayoutKind.Sequential,Size=64)] struct Caps { public ushort Usage,Page,Input,Output,Feature; }
        [StructLayout(LayoutKind.Sequential)] struct Overlap { public IntPtr Internal,InternalHigh; public uint Offset,OffsetHigh; public IntPtr Event; }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern uint CM_Get_Device_Interface_List_SizeW(out int size,ref Guid g,string id,uint flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern uint CM_Get_Device_Interface_ListW(ref Guid g,string id,[Out]char[] list,int length,uint flags);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFileW(string path,uint access,uint sharing,IntPtr security,uint creation,uint flags,IntPtr template);
        [DllImport("hid.dll",SetLastError=true)] static extern bool HidD_GetAttributes(SafeFileHandle h,ref Attributes info);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h,out IntPtr data);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data,out Caps caps);
        [DllImport("hid.dll",SetLastError=true)] static extern bool HidD_GetFeature(SafeFileHandle h,[In,Out]byte[] bytes,int size);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool ReadFile(SafeFileHandle h,IntPtr buffer,int size,out int read,IntPtr overlap);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetOverlappedResult(SafeFileHandle h,IntPtr overlap,out int read,bool wait);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool CancelIoEx(SafeFileHandle h,IntPtr overlap);

        SafeFileHandle handle;
        EventWaitHandle ready;
        IntPtr ov, buffer;
        byte[] report;
        bool usb;
        public DeviceInfo Info { get; private set; }

        static string[] Paths()
        {
            Guid g; HidD_GetHidGuid(out g);
            for(int i=0;i<3;i++) {
                int count;
                if(CM_Get_Device_Interface_List_SizeW(out count,ref g,null,0)!=0 || count<1 || count>16000000) break;
                var chars = new char[count];
                uint r = CM_Get_Device_Interface_ListW(ref g,null,chars,count,0);
                if (r==0) return new string(chars).Split(new[]{'\0'},StringSplitOptions.RemoveEmptyEntries);
                if (r!=0x1a) break;
            }
            throw new IOException("Énumération HID indisponible.");
        }
        static bool Match(string path, bool wired)
        {
            string p=path.ToUpperInvariant();
            return wired ? p.StartsWith(@"\\?\HID#VID_054C&PID_0CE6&MI_03#") :
                (p.StartsWith(@"\\?\HID#{00001124-0000-1000-8000-00805F9B34FB}") && p.Contains("VID&0002054C_PID&0CE6"));
        }
        public static bool Present(bool bluetooth=false)
        {
            foreach(var p in Paths()) if(Match(p,!bluetooth)) return true;
            return false;
        }
        public static HidReader Open(bool bluetooth=false,bool denyWriters=false)
        {
            string path=null;
            foreach(string p in Paths()) if(Match(p,!bluetooth)) {
                if(path!=null) throw new IOException("Plusieurs DualSense. Laissez une seule manette connectée.");
                path=p;
            }
            if(path==null) throw new IOException(bluetooth ? "Aucune DualSense Bluetooth standard." : "Aucune DualSense USB standard (054C:0CE6, MI_03).");
            var device=new HidReader();
            try { device.Connect(path,!bluetooth,denyWriters); return device; }
            catch { device.Dispose(); throw; }
        }
        void Connect(string path,bool wired,bool denyWriters)
        {
            handle=CreateFileW(path,0x80000000u,denyWriters ? 1u : 3u,IntPtr.Zero,3,0x40000000u,IntPtr.Zero);
            if(handle.IsInvalid) {
                int error=Marshal.GetLastWin32Error();
                throw new Win32Exception(error,"Ouverture HID refusée (Windows "+error+"). Vérifier la connexion et les logiciels de remappage.");
            }
            Attributes a=new Attributes { Size=Marshal.SizeOf(typeof(Attributes)) };
            if(!HidD_GetAttributes(handle,ref a) || a.Vid!=0x054c || a.Pid!=0x0ce6) throw new IOException("Identité manette incompatible.");
            IntPtr pre;
            if(!HidD_GetPreparsedData(handle,out pre)) throw new IOException("Descripteur HID indisponible.");
            Caps c;
            try {
                if(HidP_GetCaps(pre,out c)!=0x110000 || c.Page!=1 || c.Usage!=5 || (wired ? c.Input!=64 : c.Input!=78 && c.Input!=10))
                    throw new IOException("Descripteur HID incompatible.");
            } finally { HidD_FreePreparsedData(pre); }
            usb=wired;
            Info=new DeviceInfo{ Transport=wired ? "USB" : "Bluetooth",Revision=a.Rev.ToString("X4"),InputLength=c.Input,OutputLength=c.Output,FeatureLength=c.Feature,VersionStatus="non interrogée" };
            if(wired && c.Feature>=64 && c.Feature<=1024) {
                byte[] f=new byte[c.Feature]; f[0]=0x20;
                if(HidD_GetFeature(handle,f,f.Length) && f[0]==0x20 && BitConverter.ToUInt32(f,28)!=0) {
                    Info.Hardware=BitConverter.ToUInt32(f,24).ToString("X8");
                    Info.Firmware=BitConverter.ToUInt32(f,28).ToString("X8");
                    Info.Update=BitConverter.ToUInt16(f,44).ToString("X4");
                    string build=Encoding.ASCII.GetString(f,1,11)+" "+Encoding.ASCII.GetString(f,12,8);
                    if(System.Text.RegularExpressions.Regex.IsMatch(build,@"^[A-Za-z0-9 :]+$")) Info.Build=build;
                    Info.VersionStatus="GET 0x20";
                } else Info.VersionStatus="indisponible";
            }
            report=new byte[c.Input];
            buffer=Marshal.AllocHGlobal(c.Input);
            ready=new EventWaitHandle(false,EventResetMode.ManualReset);
            ov=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Overlap)));
            Marshal.StructureToPtr(new Overlap{Event=ready.SafeWaitHandle.DangerousGetHandle()},ov,false);
        }
        public Sample Next(int timeoutMs=1500)
        {
            if(ov==IntPtr.Zero) throw new ObjectDisposedException("HidReader");
            ready.Reset();
            int n;
            if(!ReadFile(handle,buffer,report.Length,out n,ov)) {
                int e=Marshal.GetLastWin32Error();
                if(e!=997) throw new Win32Exception(e);
                if(!ready.WaitOne(timeoutMs)) {
                    CancelIoEx(handle,ov);
                    GetOverlappedResult(handle,ov,out n,true);
                    throw new TimeoutException("Flux HID interrompu.");
                }
                if(!GetOverlappedResult(handle,ov,out n,false)) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            long ticks=Stopwatch.GetTimestamp();
            if(n!=report.Length) throw new InvalidDataException("Taille de rapport inattendue.");
            Marshal.Copy(buffer,report,0,n);
            var p=Sample.Decode(report,n,usb);
            p.Us=(long)(ticks*(1000000.0/Stopwatch.Frequency));
            return p;
        }
        public void Dispose()
        {
            if(handle!=null) handle.Dispose();
            if(ready!=null) ready.Dispose();
            if(buffer!=IntPtr.Zero) { Marshal.FreeHGlobal(buffer); buffer=IntPtr.Zero; }
            if(ov!=IntPtr.Zero) { Marshal.FreeHGlobal(ov); ov=IntPtr.Zero; }
        }
    }
}
