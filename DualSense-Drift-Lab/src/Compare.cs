using System;
using System.IO;
using System.Globalization;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;

namespace DriftLab
{
    internal sealed class Selection
    {
        public string File {get;set;}
        public string Group {get;set;}
        public string Phase {get;set;}
        public long From {get;set;}
        public long Until {get;set;}
    }
    internal sealed class Study
    {
        public string Name {get;set;}
        public Selection[] Windows {get;set;}
    }
    internal static class Compare
    {
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        public static StickProfile Candidate(Sample[] rest,int side,Model model,double[] centers)
        {
            var p=Measure.Fit(rest,side,centers);
            p.Method=model.ToString();
            if(model==Model.RadialOnly) {
                int j=side*2;
                p.Dead=rest.Max(s=>XY.Raw(s.Axis(j),s.Axis(j+1)).R);
                p.X=p.Y=127.5;
            }
            if(model==Model.Axis) {
                p.DeadX=rest.Max(s=>Math.Abs(Corrector.Normalize(p,s.Axis(side*2),s.Axis(side*2+1)).X));
                p.DeadY=rest.Max(s=>Math.Abs(Corrector.Normalize(p,s.Axis(side*2),s.Axis(side*2+1)).Y));
            }
            if(model==Model.Adaptive || model==Model.History) p.Dead=Math.Max(1.0/128, p.Dead-.01);
            p.Validate(); return p;
        }
        // Known inputs, separate from the user's sessions: a small step, a slow
        // circle and a return to the exact neutral code. Used for motion fidelity.
        static double[] Probes(StickProfile p, int cx, int cy)
        {
            var c=new Corrector(p);
            int i=0;
            double nonzero=0,totalGain=0,rmsError=0,reverse=0;
            int noStep=0;
            double[] gains=new double[4];
            for(int d=0;d<32;d++) {
                double a=d*Math.PI/16;
                foreach(int codes in new[] {2,4,6,13}) {
                    c.Reset();
                    int dx=(int)Math.Round(codes*Math.Cos(a)),dy=(int)Math.Round(codes*Math.Sin(a));
                    var intended=new XY(dx/127.5,dy/127.5);
                    XY neutral=new XY();
                    for(int t=0;t<20;t++) neutral=c.Apply(cx,cy,4000*t);
                    XY result=new XY();
                    for(int t=20;t<70;t++) result=c.Apply(cx+dx,cy+dy,4000*t);
                    result=result-neutral;
                    if(result.R>1e-8) nonzero++;
                    double gain=result.R/intended.R;
                    totalGain+=gain;
                    gains[codes==2?0:codes==4?1:codes==6?2:3]+=gain/32;
                    double error=(result-intended).R;
                    rmsError+=error*error; i++;
                    if(result.X*dx+result.Y*dy<0) reverse++;
                }
            }
            // Delay of a full step and a controlled ramp is algorithmic and
            // unrelated to the time taken by the processor to evaluate the filter.
            double lag=0;
            for(int j=0;j<2;j++) {
                c.Reset();
                XY neutral=new XY();
                for(int t=0;t<40;t++) neutral=c.Apply(cx,cy,t*4000);
                var response=new double[40];
                for(int k=0;k<response.Length;k++)
                    response[k]=(c.Apply(cx+(j==0?55:-55),cy,(40+k)*4000)-neutral).R;
                int n;
                for(n=0;n<40;n++) if(response[39]>1e-8 && response[n]>=response[39]/2) break;
                if(n==40) noStep++;
                else lag+=n*4;
            }
            return new[]{100*nonzero/i,totalGain/i,100*Math.Sqrt(rmsError/i),reverse,noStep==2?-1:lag/(2-noStep),noStep,gains[0],gains[1],gains[2],gains[3]};
        }
        static string Number(double n) {return n.ToString("0.#########",Inv);}
        static void StudyOne(string manifest,string output)
        {
            var study=Storage.Read<Study>(manifest,1048576);
            if(study.Windows==null || study.Windows.Length<2) throw new InvalidDataException("Aucune fenêtre.");
            var files=new Dictionary<string,TraceFile>();
            var training=new List<Sample>();
            var centersFrom=new List<Sample>();
            foreach(var w in study.Windows) {
                if(Path.GetFileName(w.File)!=w.File || w.File.Contains("..") || !System.Text.RegularExpressions.Regex.IsMatch(w.File,@"\A[a-zA-Z0-9_-]+\.csv\z"))
                    throw new InvalidDataException("Nom de capture non valide.");
                if(!files.ContainsKey(w.File)) files[w.File]=TraceFile.Load(Path.Combine(Storage.Folder("captures"),w.File));
                var f=files[w.File];
                if(w.From<0 || w.Until>f.Meta.DurationUs+1 || w.From>=w.Until) throw new InvalidDataException("Fenêtre hors capture.");
                if(w.Group=="fit" || w.Group=="center") {
                    training.AddRange(f.Slice(w.From,w.Until));
                    if(w.Group=="center") centersFrom.AddRange(f.Slice(w.From,w.Until));
                }
            }
            foreach(var ws in study.Windows.GroupBy(w=>w.File)) {
                long until=0;
                foreach(var w in ws.OrderBy(w=>w.From)) {
                    if(w.From<until) throw new InvalidDataException("Chevauchement des fenêtres d'étude.");
                    until=w.Until;
                }
            }
            double[] centers=Measure.Centers(centersFrom);
            Sample[] train=training.ToArray();
            Directory.CreateDirectory(output);
            Console.WriteLine("{0}: {1} rapports d'ajustement, centre {2}",study.Name,train.Length,string.Join(" / ",centers));
            using(var rows=new StreamWriter(Path.Combine(output,"replay.csv"),false,new UTF8Encoding(false)))
            using(var probes=new StreamWriter(Path.Combine(output,"probes.csv"),false,new UTF8Encoding(false))) {
                rows.WriteLine("model,stick,file,group,phase,n,rms_pct,max_pct,nonzero_pct,p99_pct,ge_1_pct,step_max_pct,min_x,max_x,min_y,max_y");
                probes.WriteLine("model,stick,nonzero_pct,mean_gain,rms_error_pct,reversed,half_step_ms,missed_half_step,gain_2,gain_4,gain_6,gain_13");
                foreach(Model model in Enum.GetValues(typeof(Model))) {
                    var profile=CorrectionProfile.ForDevice(files.Values.First().Meta.Device,study.Name+" / "+model);
                    profile.Fit=Path.GetFileName(manifest); profile.State=study.Name;
                    profile.Left=Candidate(train,0,model,centers);
                    profile.Right=Candidate(train,1,model,centers);
                    profile.Save(Path.Combine(output,model+".json"));
                    for(int side=0;side<2;side++) {
                        string stick=side==0?"L":"R";
                        var p=side==0?profile.Left:profile.Right;
                        probes.WriteLine(model+","+stick+","+string.Join(",",Probes(p,(int)Math.Round(centers[2*side]),(int)Math.Round(centers[2*side+1])).Select(Number)));
                        foreach(var kv in files) {
                            var correct=new Corrector(p);
                            var windows=study.Windows.Where(w=>w.File==kv.Key).OrderBy(w=>w.From).ToArray();
                            int next=0;
                            var radii=new List<double>();
                            var metric=new Metric();
                            int above=0;
                            double loX=1,loY=1,hiX=-1,hiY=-1;
                            // Process the entire trace, including approach and return. A filter
                            // cannot reset just because the evaluation window starts.
                            foreach(var s in kv.Value.Samples) {
                                XY v=correct.Apply(s.Axis(side*2),s.Axis(side*2+1),s.Us);
                                while(next<windows.Length && windows[next].Until<=s.Us) {
                                    Write(rows,model,stick,windows[next],metric,radii,above,loX,hiX,loY,hiY);
                                    metric=new Metric(); radii.Clear(); above=0;
                                    loX=loY=1; hiX=hiY=-1; next++;
                                }
                                if(next>=windows.Length) break;
                                if(s.Us<windows[next].From) continue;
                                metric.Add(v); radii.Add(v.R); if(v.R>=.01) above++;
                                loX=Math.Min(loX,v.X); hiX=Math.Max(hiX,v.X); loY=Math.Min(loY,v.Y); hiY=Math.Max(hiY,v.Y);
                            }
                            if(next<windows.Length) Write(rows,model,stick,windows[next],metric,radii,above,loX,hiX,loY,hiY);
                        }
                    }
                }
            }
        }
        static void Write(StreamWriter rows,Model m,string stick,Selection w,Metric r,List<double> radii,int above,double loX,double hiX,double loY,double hiY)
        {
            if(r.Count==0) throw new InvalidDataException("Fenêtre vide : "+w.Phase);
            radii.Sort();
            double q=radii[(int)Math.Ceiling(.99*r.Count)-1];
            rows.WriteLine(string.Join(",",m.ToString(),stick,w.File,w.Group,w.Phase,r.Count.ToString(Inv),
                Number(r.Rms*100),Number(r.Maximum*100),Number(r.Fraction*100),Number(q*100),Number(100.0*above/r.Count),Number(r.PeakStep*100),
                Number(loX),Number(hiX),Number(loY),Number(hiY)));
        }
        static int Main(string[] args)
        {
            try {
                CultureInfo.CurrentCulture=Inv;
                Console.OutputEncoding=Encoding.UTF8;
                if(args.Length!=2) {Console.WriteLine("Compare <étude.json> <dossier>");return 2;}
                StudyOne(args[0],args[1]); return 0;
            } catch(Exception e) {Console.Error.WriteLine(e.Message);return 1;}
        }
    }
}
