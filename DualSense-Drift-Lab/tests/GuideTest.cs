using System;
using System.IO;
using System.Linq;
using DriftLab;

class GuideTest
{
    static void Check(bool ok,string message)
    {
        if(!ok) throw new Exception(message);
    }
    static void Simulate(bool missed)
    {
        string directory=Path.Combine("bin","selftest",Guid.NewGuid().ToString("N"));
        using(var run=new GuidedRun(directory,new DeviceInfo{Transport="simulated"},"simulation")){
            long us=0;
            while(!run.Complete && us<600000000) {
                double x,y;
                run.Current.Target(run.Elapsed,out x,out y);
                if(missed) x=y=0;
                byte a=(byte)Math.Round(127.5+127.5*x),b=(byte)Math.Round(127.5+127.5*y);
                run.Add(new Sample{ LX=a,LY=b,RX=a,RY=b,Us=us,Id=1,Seq=(int)(us/4000)%256,Battery=40 });
                us+=4000;
            }
            Check(run.Complete,"limit"); Check(run.Missed==(missed?16:0),"direction count");
            string events=Directory.GetFiles(directory,"*.events.csv").Single();
            var markers=File.ReadAllLines(events);
            Check(markers.Length==run.Steps.Count+1,"step count");
            Check(File.ReadLines(events.Replace(".events.csv",".csv")).Count()==us/4000+1,"sample count");
            long prev=0;
            for(int i=1;i<markers.Length;i++) {
                var parts=markers[i].Split(',');
                Check(long.Parse(parts[3])==prev,"continuity");
                prev=long.Parse(parts[4]);
            }
            Check(prev==us-4000,"end");
            Console.WriteLine("Simulated guide OK: {0}s, {1} steps, {2} missed",us/1e6,run.Steps.Count,run.Missed);
        }
        foreach(string f in Directory.GetFiles(directory)) File.Delete(f);
        Directory.Delete(directory);
    }
    public static void Main() { Simulate(false); Simulate(true); }
}
