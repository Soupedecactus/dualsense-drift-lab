using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

namespace DriftLab
{
    // Never linked to the UI, recorder, inspector, simulation or game output.
    public sealed partial class HidReader : ITrialLink
    {
        void ITrialLink.RequireLocked() { CheckLocked(); }
        Sample ITrialLink.Read() { return Next(300); }
        void ITrialLink.Center(CenterOperation op)
        {
            byte[] q=TrialLogic.Frame(op);
            var timer=Stopwatch.StartNew();
            if(!HidD_SetFeature(handle,q,64)) throw new Win32Exception(Marshal.GetLastWin32Error());
            byte[] reply=new byte[64]; reply[0]=0x83;
            if(!HidD_GetFeature(handle,reply,64)) throw new Win32Exception(Marshal.GetLastWin32Error());
            if(timer.ElapsedMilliseconds>100) throw new TimeoutException("Réponse trop tardive.");
            TrialLogic.VerifyReply(op,reply);
        }
    }

    internal static class CenterTrial
    {
        // For this one measured baseline only, including its unusually low LX coefficient.
        static readonly ushort[] Original={377,476,252,482,3689,3625,3646,3650,1522,2014,1979,2115};
        static StreamWriter log;
        static void Log(string message)
        {
            string s=DateTime.UtcNow.ToString("o")+"  "+message;
            Console.WriteLine(s);
            if(log!=null) log.WriteLine(s);
        }
        static void CheckEnvironment()
        {
            var conflicts=new[]{"steam","ds4windows","dsx","dualsensex","rewasd","inputmapper","parcours","controle","recorder","snapshot","dualsensedriftlab"};
            foreach(string name in conflicts) {
                var ps=Process.GetProcessesByName(name);
                foreach(var p in ps) p.Dispose();
                if(ps.Length!=0) throw new IOException("Application potentiellement concurrente : "+name);
            }
        }
        static void CheckBaseline(ushort[] values)
        {
            if(!Original.SequenceEqual(values)) throw new InvalidDataException("La référence a changé. Aucun essai.");
        }
        static int Main(string[] args)
        {
            Console.OutputEncoding=Encoding.UTF8;
            bool apply=args.Length==1 && args[0]=="--temporary-center";
            if(!apply && !(args.Length==1 && args[0]=="--preflight")) { Console.WriteLine("Utiliser --preflight pour la vérification seule."); return 2; }
            if(apply) {
                Console.WriteLine("Essai centre des deux sticks, prévu en RAM uniquement. Retour par extinction non garanti.");
                Console.WriteLine("Laisser les deux sticks libres. Réservé à la manette évaluée, après accord explicite et audit.");
                Console.WriteLine("Pour lancer UNE passe, saisir CENTRE TEMPORAIRE. Toute autre réponse annule.");
                if(Console.ReadLine()!="CENTRE TEMPORAIRE") return 2;
            }
            using(var mutex=new Mutex(false,@"Local\DualSenseDriftLab.NativeChannel"))
            try {
                if(!mutex.WaitOne(0)) throw new IOException("Canal HID déjà utilisé.");
                Directory.SetCurrentDirectory(Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..")));
                Directory.CreateDirectory("reports/private");
                string name="reports/private/"+DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'")+(apply?"_center":"_preflight")+".log";
                using(log=new StreamWriter(new FileStream(name,FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(false))) {
                    log.AutoFlush=true;
                    try {
                        using(var watchdog=new Timer(_=>Environment.Exit(4),null,20000,Timeout.Infinite)) {
                            CheckEnvironment();
                            using(var d=HidReader.Open()) {
                                Log(d.Info.ToString());
                                var before=d.VerifiedRead();
                                CheckBaseline(before);
                                string path=d.SaveSnapshot("backups",before);
                                Log("Avant : "+path);
                                var saved=new JavaScriptSerializer().Deserialize<Backup>(File.ReadAllText(path,Encoding.UTF8));
                                CheckBaseline(saved.Values);
                                if(!apply) { Log("Vérification seule : "+TrialLogic.Preflight(d)); return 0; }
                                TrialLogic.Run(d,Log);
                                var after=d.VerifiedRead();
                                Log("Après : "+d.SaveSnapshot("backups",after));
                                if(!before.Take(8).SequenceEqual(after.Take(8))) throw new InvalidDataException("Bornes modifiées de façon inattendue.");
                                Log("NVS toujours verrouillée. Aucun enregistrement permanent demandé.");
                            }
                        }
                    } catch(Exception e) {
                        Log("ARRÊT : "+e.Message);
                        if(apply) Log("État éventuellement partiel. Ne pas enregistrer. Éteindre la manette et contrôler l’instantané.");
                        return 1;
                    }
                }
                return 0;
            } catch(Exception ex) {Console.Error.WriteLine(ex.Message);return 1;}
        }
        internal sealed class Backup { public ushort[] Values {get;set;} }
    }
}
