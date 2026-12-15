using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

namespace DriftLab
{
    // Shared only by the standalone inspector and guarded on-device tools. Two documented queries, no
    // passthrough for arbitrary commands, no unlock, calibration, reboot or write.
    public sealed partial class HidReader
    {
        [DllImport("hid.dll",SetLastError=true)]
        static extern bool HidD_SetFeature(SafeFileHandle h, [In]byte[] bytes, int size);

        static byte[] QueryFrame(bool calibrationValues)
        {
            var q=new byte[64]; q[0]=0x80;
            if(calibrationValues) { q[1]=12; q[2]=2; }
            else { q[1]=3; q[2]=3; }
            return q;
        }
        byte[] Ask(bool calibrationValues)
        {
            if(!usb || Info.FeatureLength!=64 || Info.InputLength!=64 || Info.Hardware!="00000513" ||
               Info.Firmware!="0110002A" || Info.Update!="0630" || Info.Revision!="0100" || Info.Build!="Jul  4 2025 10:10:32")
                throw new InvalidOperationException("Identification USB ou version différente. Inspection spécifique désactivée.");
            byte[] q=QueryFrame(calibrationValues);
            if(!HidD_SetFeature(handle,q,q.Length)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            Thread.Sleep(125);
            byte[] r=new byte[64]; r[0]=0x81;
            if(!HidD_GetFeature(handle,r,r.Length)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            if(r[0]!=0x81) throw new InvalidDataException("Mauvais identifiant de réponse.");
            return r;
        }
        internal void CheckLocked()
        {
            byte[] r=Ask(false);
            if(r[1]!=3 || r[2]!=3 || r[3]!=2 || r[4]!=1)
                throw new InvalidDataException("État NVS non verrouillé ou inconnu. Arrêt sans autre commande.");
        }
        internal ushort[] ReadValues()
        {
            byte[] r=Ask(true);
            if(r[1]!=12 || (r[2]!=2 && r[2]!=4) || r[3]!=2) throw new InvalidDataException("Réponse de calibration invalide.");
            var values=new ushort[12];
            for(int i=0;i<12;i++) values[i]=BitConverter.ToUInt16(r,4+2*i);
            if(values.All(x=>x==0) || values.All(x=>x==65535)) throw new InvalidDataException("Valeurs invalides.");
            return values;
        }
        internal ushort[] VerifiedRead()
        {
            CheckLocked();
            var a=ReadValues();
            for(int i=1;i<3;i++) {
                CheckLocked(); // Alternate response headers to detect stale replies.
                if(!a.SequenceEqual(ReadValues())) throw new InvalidDataException("Lectures des paramètres non identiques.");
            }
            CheckLocked();
            return a;
        }
        internal string SaveSnapshot(string directory,ushort[] values)
        {
            Directory.CreateDirectory(directory);
            var utc=DateTime.UtcNow;
            var dest=Path.Combine(directory,utc.ToString("yyyyMMdd'T'HHmmssfff'Z'")+"_calibration.json");
            var snapshot=new { Schema=1, TimeUtc=utc.ToString("o"), Device=Info, Nvs="locked",
                Values=values, Order="LL LT RL RT LR LB RR RB LX LY RX RY", IdenticalReads=3,
                Scope="12 valeurs courantes en mémoire. Ni image de la NVS ni garantie de retour usine." };
            using(var f=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var sw=new StreamWriter(f,new UTF8Encoding(false))) sw.WriteLine(new JavaScriptSerializer().Serialize(snapshot));
            return dest;
        }
    }

    static class Inspector
    {
        static int Main(string[] args)
        {
            Console.OutputEncoding=Encoding.UTF8;
            if(args.Length!=1 || args[0]!="inspect") { Console.WriteLine("Snapshot inspect"); return 2; }
            try {
                using(var device=HidReader.Open()) {
                    Console.WriteLine(device.Info);
                    var v=device.VerifiedRead();
                    Console.WriteLine("NVS verrouillée, trois lectures identiques : "+string.Join(" ",v));
                    Console.WriteLine(device.SaveSnapshot("backups",v));
                }
                return 0;
            } catch(Exception e) { Console.Error.WriteLine(e.Message); return 1; }
        }
    }
}
