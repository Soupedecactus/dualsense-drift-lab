using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DriftLab
{
    // Separate tool, never linked to the lab, recorder, inspector or UI.
    public sealed partial class HidReader : IFlashLink
    {
        byte[] System80(params byte[] payload)
        {
            if(!usb || Info.FeatureLength!=64 || Info.Hardware!="00000513" || Info.Firmware!="0110002A" ||
               Info.Update!="0630" || Info.Revision!="0100" || Info.Build!="Jul  4 2025 10:10:32")
                throw new InvalidOperationException("Identification USB ou version différente.");
            var q=new byte[64]; q[0]=0x80;
            Array.Copy(payload,0,q,1,payload.Length);
            if(!HidD_SetFeature(handle,q,64)) throw new Win32Exception(Marshal.GetLastWin32Error());
            Thread.Sleep(125);
            var r=new byte[64]; r[0]=0x81;
            if(!HidD_GetFeature(handle,r,64)) throw new Win32Exception(Marshal.GetLastWin32Error());
            if(r[0]!=0x81) throw new InvalidDataException("Mauvais identifiant de réponse.");
            return r;
        }
        uint IFlashLink.NvsState()
        {
            var r=System80(3,3);
            return (uint)(r[1]<<24|r[2]<<16|r[3]<<8|r[4]);
        }
        void IFlashLink.Unlock() { var r=System80(3,2,101,50,64,12); FlashCenter.Log("  réponse "+BitConverter.ToString(r,0,5)); }
        void IFlashLink.Lock() { var r=System80(3,1); FlashCenter.Log("  réponse "+BitConverter.ToString(r,0,5)); Thread.Sleep(500); }
        ushort[] IFlashLink.Values() { return VerifiedRead(); }
    }

    internal static class FlashCenter
    {
        static StreamWriter log;
        internal static void Log(string message)
        {
            string s=DateTime.UtcNow.ToString("o")+"  "+message;
            Console.WriteLine(s);
            if(log!=null) log.WriteLine(s);
        }
        static void CheckEnvironment()
        {
            var conflicts=new[]{"steam","ds4windows","dsx","dualsensex","rewasd","inputmapper","parcours","controle","recorder","snapshot","centertrial","dualsensedriftlab"};
            foreach(string name in conflicts) {
                var ps=Process.GetProcessesByName(name);
                foreach(var p in ps) p.Dispose();
                if(ps.Length!=0) throw new IOException("Application potentiellement concurrente : "+name);
            }
        }
        // The temporary centre must actually be in effect: sticks at rest near 128, power OK, no input.
        static string CheckRest(HidReader d)
        {
            for(int i=0;i<60;i++) d.Next(300);
            int[] lo={255,255,255,255}, hi={0,0,0,0};
            for(int i=0;i<500;i++) {
                var p=d.Next(300);
                if(p.Id!=1 || !TrialLogic.PowerOk(p.Battery)) throw new InvalidDataException("Alimentation ou format HID non conforme.");
                if(p.Buttons0!=8 || p.Buttons1!=0 || (p.Buttons2&7)!=0 || p.L2>2 || p.R2>2) throw new InvalidDataException("Une commande physique est active.");
                for(int j=0;j<4;j++) { lo[j]=Math.Min(lo[j],p.Axis(j)); hi[j]=Math.Max(hi[j],p.Axis(j)); }
            }
            for(int j=0;j<4;j++) if(lo[j]<122 || hi[j]>134) throw new InvalidDataException("Repos hors de la zone attendue après recentrage. Aucune sauvegarde.");
            return string.Join(" ",Enumerable.Range(0,4).Select(j=>lo[j]+".."+hi[j]));
        }
        static int Main(string[] args)
        {
            Console.OutputEncoding=Encoding.UTF8;
            bool apply=args.Length==1 && args[0]=="--flash";
            if(!apply && !(args.Length==1 && args[0]=="--preflight")) { Console.WriteLine("Utiliser --preflight ou --flash."); return 2; }
            if(apply) {
                Console.WriteLine("Copie PERMANENTE de la calibration actuellement en RAM dans la NVS de la manette.");
                Console.WriteLine("Un seul cycle déverrouillage/verrouillage. Pour continuer, saisir SAUVEGARDE PERMANENTE.");
                if(Console.ReadLine()!="SAUVEGARDE PERMANENTE") return 2;
            }
            using(var mutex=new Mutex(false,@"Local\DualSenseDriftLab.NativeChannel"))
            try {
                if(!mutex.WaitOne(0)) throw new IOException("Canal HID déjà utilisé.");
                Directory.SetCurrentDirectory(Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..")));
                Directory.CreateDirectory("reports/private");
                if(apply && Directory.GetFiles("reports/private","*_flash.log").Length!=0)
                    throw new IOException("Une sauvegarde a déjà été tentée. Une seule par session.");
                string name="reports/private/"+DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'")+(apply?"_flash":"_flash_preflight")+".log";
                using(log=new StreamWriter(new FileStream(name,FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(false))) {
                    log.AutoFlush=true;
                    try {
                        CheckEnvironment();
                        using(var d=HidReader.Open()) {
                            Log(d.Info.ToString());
                            var before=d.VerifiedRead();
                            Log("Avant : "+d.SaveSnapshot("backups",before)+" | "+string.Join(" ",before));
                            if(!FlashLogic.Expected.SequenceEqual(before)) throw new InvalidDataException("Valeurs différentes de l'essai validé. Aucune sauvegarde.");
                            Log("Repos : "+CheckRest(d));
                            if(!apply) { Log("Vérification seule. Aucune commande d'écriture."); return 0; }
                            // No watchdog from here: killing the process between unlock and lock would leave the NVS open.
                            Console.CancelKeyPress+=(s,e)=>e.Cancel=true;
                            string result=FlashLogic.Run(d,Log);
                            Log("Sauvegarde terminée, NVS "+result+". Contrôle après extinction requis.");
                        }
                    } catch(Exception e) {
                        Log("ARRÊT : "+e.Message);
                        return 1;
                    }
                }
                return 0;
            } catch(Exception ex) {Console.Error.WriteLine(ex.Message);return 1;}
        }
    }
}
