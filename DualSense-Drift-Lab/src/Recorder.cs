using System;
using System.Text;
using System.IO;
using System.Globalization;
using System.Linq;

namespace DriftLab
{
    static class Recorder
    {
        static int Main(string[] args)
        {
            Console.OutputEncoding=Encoding.UTF8;
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            try {
                bool bt=args.Contains("--bt");
                args=args.Where(a=>a!="--bt").ToArray();
                if(args.Length<1 || !(args[0]=="probe" || args[0]=="rest" || args[0]=="record" && args.Length==3 || args[0]=="reconnect" && args.Length==2)) {
                    Console.Error.WriteLine("Recorder [--bt] probe | rest | record <test> <secondes> | reconnect <nom>");
                    return 2;
                }
                if(args[0]=="reconnect") {
                    bool present=HidReader.Present(bt);
                    if(!present) throw new IOException("Manette déjà hors ligne. Rebrancher avant de commencer.");
                    Console.WriteLine("{0:o} présente, attente du retrait",DateTime.UtcNow);
                    var watch=System.Diagnostics.Stopwatch.StartNew();
                    foreach(bool state in new[] {false,true}) {
                        while(HidReader.Present(bt)!=state) {
                            if(watch.Elapsed.TotalSeconds>300) throw new TimeoutException("Reconnexion non observée en 5 minutes.");
                            System.Threading.Thread.Sleep(200);
                        }
                        Console.WriteLine("{0:o} {1}",DateTime.UtcNow,state?"détectée":"retirée");
                    }
                    System.Threading.Thread.Sleep(4000);
                    args=new[] {"record","rest_"+args[1],"30"};
                }
                using(var device=HidReader.Open(bt)) {
                    Console.WriteLine(device.Info);
                    Sample p=new Sample();
                    for(int i=0;i<32;i++) p=device.Next();
                    Console.WriteLine("LX {0} LY {1} RX {2} RY {3} | ID {4:X2} Seq {5} Status {6:X2}",p.LX,p.LY,p.RX,p.RY,p.Id,p.Seq,p.Battery);
                    if(args[0]=="probe") return 0;
                    var periods=args[0]=="rest" ? new[]{30,60,300} : new[]{int.Parse(args[2])};
                    foreach(int seconds in periods) {
                        if(seconds<1 || seconds>1800) throw new ArgumentOutOfRangeException("secondes");
                        string kind=args[0]=="rest" ? "rest_"+seconds+"s" : args[1];
                        for(int i=0;i<36;i++) device.Next(); // Drain reports queued by the previous file's finalization.
                        using(var cap=new Capture("captures",device.Info,kind,seconds)) {
                            Console.WriteLine("Début {0} | {1}",DateTime.UtcNow.ToString("o"),kind);
                            int[] lo={255,255,255,255}, hi={0,0,0,0};
                            double[] sum=new double[4];
                            do {
                                p=device.Next();
                                cap.Add(p);
                                for(int j=0;j<4;j++) {
                                    int x=p.Axis(j);
                                    sum[j]+=x; lo[j]=Math.Min(lo[j],x); hi[j]=Math.Max(hi[j],x);
                                }
                            } while(cap.Meta.DurationUs<seconds*1000000L);
                            cap.Finish();
                            int n=cap.Meta.Reports;
                            Console.WriteLine("{0} | {1} rapports | {2:F3} Hz",cap.PathCsv,n,(n-1)*1e6/cap.Meta.DurationUs);
                            for(int j=0;j<4;j++) Console.WriteLine("{0} {1}..{2} moyenne {3:F3}",new[]{"LX","LY","RX","RY"}[j],lo[j],hi[j],sum[j]/n);
                        }
                    }
                }
                return 0;
            } catch(Exception e) { Console.Error.WriteLine(e.Message); return 1; }
        }
    }
}
