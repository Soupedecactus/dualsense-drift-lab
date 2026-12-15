using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using static DriftLab.Theme;

namespace DriftLab
{
    internal sealed class ReleaseCheck : IDisposable
    {
        public static readonly int[] MixedDirections={0,4,6,2,0,4,6,2,7,3,5,1,0,4,6,2};
        public static readonly int[] SlowDirections={0,4,6,2,7,3,5,1};
        readonly int[] directions;
        public int Index;
        public int Stage; // 0 aim, 1 lift both thumbs + R1, 2 timed hands-off, 3 complete
        public double Remaining;
        public int Dir {get{return Stage==3?-1:directions[Index];}}
        public bool Slow {get{return directions==SlowDirections || Index>=4 && Index<12;}}
        public bool Retry;
        public bool Aimed;
        public bool Near;
        public bool RightToo {get;private set;}
        long first=-1,phase,hold=-1,signal;
        int transitionSamples;
        bool pressed;
        int line;
        readonly Capture capture;
        readonly string labels;
        readonly StreamWriter log;
        public ReleaseCheck(string directory,DeviceInfo device,bool both,bool slowOnly=false)
        {
            RightToo=both;
            directions=slowOnly?SlowDirections:MixedDirections;
            capture=new Capture(directory,device,(slowOnly?"slow_":"confirm_")+(both?"both":"left"),0,
                "R1 marque le retrait déclaré des pouces. Les phases release_* suivent ce repère.");
            labels=Path.ChangeExtension(capture.PathCsv,".events.csv");
            try {
                log=new StreamWriter(new FileStream(labels+".part",FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(false));
                log.WriteLine("index,kind,direction,from_us,to_us,quality");
            } catch {capture.Dispose(); throw;}
        }
        void Mark(long end,string prefix,string quality)
        {
            log.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5}",
                line++,prefix+(Slow?"slow":"quick"),Step.Labels[Dir],phase-first,end-first,quality));
            log.Flush(); phase=end;
        }
        static bool Within(Sample p,int side,int dir)
        {
            int k=2*side;
            double x=(p.Axis(k)-127.5)/127.5, y=(p.Axis(k+1)-127.5)/127.5;
            double a=dir*Math.PI/4;
            return x*Math.Cos(a)+y*Math.Sin(a)>.70 && Math.Abs(x*Math.Sin(a)-y*Math.Cos(a))<.46;
        }
        static bool Returned(Sample p,int side)
        {
            int j=side*2;
            return Math.Abs(p.Axis(j)-127.5)<72 && Math.Abs(p.Axis(j+1)-127.5)<72;
        }
        public void Add(Sample p)
        {
            if(Stage==3) return;
            if(first<0) first=phase=p.Us;
            if(p.Us-phase>90000000) throw new TimeoutException("Étape inactive depuis 90 secondes.");
            capture.Add(p);
            bool r1=(p.Buttons1 & 2)!=0;
            if(Stage==0) {
                Aimed=Within(p,0,Dir) && (!RightToo || Within(p,1,Dir));
                if(Aimed && hold<0) hold=p.Us;
                if(!Aimed) hold=-1;
                if(hold>=0 && p.Us-hold>=350000) {
                    Stage=1; hold=-1; Near=false; Retry=false;
                    signal=p.Us; Remaining=Slow?2:0; transitionSamples=0;
                }
            } else if(Stage==1) {
                Remaining=Slow?Math.Max(0,2-(p.Us-signal)/1e6):0;
                double a=Dir*Math.PI/4;
                double progress=((p.LX-127.5)*Math.Cos(a)+(p.LY-127.5)*Math.Sin(a))/127.5;
                if(progress>.34 && progress<.8) transitionSamples++;
                Near=Remaining==0 && Returned(p,0) && (!RightToo || Returned(p,1));
                if(r1 && !pressed && Near) {
                    if(Slow && transitionSamples<38) {
                        Mark(p.Us,"retry_","too_fast");
                        Stage=0; Retry=true; Aimed=false; Near=false;
                    } else {
                        Mark(p.Us,"aim_","reached");
                        Stage=2; Remaining=2.5;
                    }
                }
            } else {
                Remaining=Math.Max(0,2.5-(p.Us-phase)/1e6);
                if(Remaining<=0) {
                    Mark(p.Us,"release_","r1");
                    Index++;
                    Stage=0; Aimed=false; Near=false;
                    if(Index==directions.Length) {
                        log.Dispose(); File.Move(labels+".part",labels);
                        capture.Finish(); Stage=3;
                    }
                }
            }
            pressed=r1;
        }
        public void Dispose() {log.Dispose(); capture.Dispose();}
    }

    internal sealed class Confirm : Form
    {
        const int W=824,H=502;
        readonly object gate=new object();
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=40};
        readonly bool both,slowOnly;
        readonly int count;
        volatile bool stop,start;
        int stage=-1,index,dir;
        bool slow,aimed,near,online,retry;
        double remaining;
        string error;
        Thread worker;

        public Confirm(bool includeRight,bool slowRun)
        {
            both=includeRight; slowOnly=slowRun;
            count=slowOnly?ReleaseCheck.SlowDirections.Length:ReleaseCheck.MixedDirections.Length;
            Text="DualSense Drift Lab   •   "+(slowOnly?"Retours lents":"Contrôle du retour");
            BackColor=Ink; DoubleBuffered=true;
            AutoScaleMode=AutoScaleMode.None;
            var bounds=Screen.PrimaryScreen.WorkingArea;
            float scale=Math.Min(1.25f,Math.Min((bounds.Width-56)/(float)W,(bounds.Height-94)/(float)H));
            ClientSize=new Size((int)(W*scale),(int)(H*scale));
            MinimumSize=new Size(658,430);
            StartPosition=FormStartPosition.CenterScreen;
            Dark(this);
            timer.Tick+=(s,e)=>Invalidate();
            Shown+=(s,e)=>{
                worker=new Thread(Read){IsBackground=true,Name="Confirmation HID"};
                worker.Start(); timer.Start();
            };
            FormClosing+=(s,e)=>{stop=true; timer.Stop(); if(worker!=null) worker.Join(2000);};
            FormClosed+=(s,e)=>timer.Dispose();
            KeyDown+=(s,e)=>{
                if(e.KeyCode==Keys.Escape) Close();
                if(e.KeyCode==Keys.Space || e.KeyCode==Keys.Enter) ClickAction();
            };
            MouseClick+=(s,e)=>{ if(e.Button==MouseButtons.Left && new RectangleF(247,392,330,52).Contains(Canvas.Logical(e.Location,ClientSize,W,H))) ClickAction(); };
        }
        void ClickAction()
        {
            if(stage==3 || error!=null) Close();
            else if(stage<0 && online) start=true;
        }
        void Read()
        {
            ReleaseCheck run=null;
            try {
                using(var device=HidReader.Open()) {
                    bool released=false;
                    while(!stop) {
                        var p=device.Next();
                        bool cross=(p.Buttons0&0x20)!=0;
                        if(!cross) released=true;
                        if(run==null && (start || cross && released))
                            run=new ReleaseCheck(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","captures"),device.Info,both,slowOnly);
                        if(run!=null) run.Add(p);
                        lock(gate) {
                            online=true;
                            if(run!=null) {
                                stage=run.Stage; index=run.Index; dir=run.Dir; slow=run.Slow; aimed=run.Aimed;
                                near=run.Near; remaining=run.Remaining; retry=run.Retry;
                                if(stage==3) return;
                            }
                        }
                    }
                }
            } catch(Exception ex) {
                lock(gate){error=ex.Message; online=false; stage=-1;}
            } finally { if(run!=null) run.Dispose(); }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            int s,i,d; bool isSlow,hit,can,ok,repeat; double left; string failure;
            lock(gate) {s=stage;i=index;d=dir;isSlow=slow;hit=aimed;can=near;ok=online;left=remaining;failure=error;repeat=retry;}
            using(var c=new Canvas(e.Graphics,ClientSize,W,H)){
                c.Logo(44,40);
                c.Text("DualSense Drift Lab",76,17,260,42,21,White,true);
                c.Text(both?"LES DEUX STICKS":"STICK GAUCHE",W-267,20,231,38,14,Sky,true,2);
                c.Line(32,77,W-32,77,Border);
                if(s==-1 || s==3) {
                    bool ready=s==-1 && failure==null;
                    c.Text(ready?(slowOnly?"Retour lent en 2 secondes":"Vérifier le centre au toucher"):s==3?"Contrôle terminé":"Contrôle interrompu",20,112,W-40,66,34,White,true,1);
                    if(ready) {
                        string[] tips={both?"Pousse les deux sticks jusqu’au bord indiqué.":"Pousse seulement le stick gauche jusqu’au bord indiqué.",
                            slowOnly?"Accompagne le retour avec le pouce pendant tout le décompte.":"Au signal, reviens au toucher, sans chercher à viser le centre.",
                            both?"Une fois les pouces levés, appuie une fois sur R1.":"Une fois le pouce gauche levé, appuie une fois sur R1.",
                            "Laisse les sticks libres pendant la mesure. Il y a "+count+" essais."};
                        for(int j=0;j<tips.Length;j++) c.Text(tips[j],25,191+42*j,W-50,36,19,j==2?Sky:Soft,j==2,1);
                    } else c.Text(failure??("Les "+count+" retours sont enregistrés. Laisse la manette branchée."),20,227,W-40,60,18,Soft,false,1);
                    c.Box(247,392,330,52,10,Sky);
                    c.Text(ready?(ok?"Commencer    •    Croix  /  Espace":"Connexion…"):"Fermer",247,392,330,52,17,Ink,true,1);
                } else {
                    string mode=isSlow?"RETOUR LENT":"RETOUR RAPIDE";
                    c.Text(mode,32,93,305,34,15,Soft,true);
                    c.Text((i+1)+"   /   "+count,W-240,93,205,34,16,Soft,true,2);
                    if(s==0) {
                        var color=hit?Green:Sky;
                        c.Text("Va "+(d==0 || d==4?"à ":"en ")+Step.Names[d],17,135,W-34,55,34,White,true,1);
                        double angle=d*Math.PI/4;
                        float dx=(float)Math.Cos(angle),dy=(float)Math.Sin(angle),cx=W/2,cy=280;
                        c.Ring(cx,cy,73,Border,2);
                        c.Line(cx-dx*40,cy-dy*40,cx+dx*40,cy+dy*40,color,6);
                        for(int m=-1;m<=1;m+=2) c.Line(cx+dx*40,cy+dy*40,cx+dx*10+dy*m*26,cy+dy*10-dx*m*26,color,6);
                        c.Text(repeat?"Retour trop rapide. Reprends cette direction.":"Tiens la direction jusqu’au signal.",15,378,W-30,44,21,repeat?Amber:Soft,false,1);
                    } else if(s==1 && isSlow && left>0) {
                        c.Text(both?"Ramène doucement les deux sticks":"Ramène doucement le stick",12,139,W-24,62,34,White,true,1);
                        c.Text(both?"Garde les pouces en contact jusqu’au centre.":"Garde le pouce en contact jusqu’au centre.",12,208,W-24,44,21,Soft,false,1);
                        c.Text(left.ToString("0.0")+" s",20,262,W-40,78,50,Sky,true,1);
                        c.Box(146,360,W-292,8,4,Raised);
                        c.Box(146,360,(W-292)*Fraction(1-left/2),8,4,Sky);
                    } else if(s==1) {
                        c.Text(isSlow?(both?"Retire les pouces maintenant":"Retire le pouce maintenant"):both?"Lâche les deux sticks":"Lâche le stick gauche",10,153,W-20,65,33,White,true,1);
                        c.Text(both?"Enlève les deux pouces.":"Enlève le pouce gauche.",10,227,W-20,47,24,Soft,false,1);
                        c.Box(142,304,540,81,15,can?Sky:Raised);
                        c.Text("Une fois relâché, appuie sur R1",142,304,540,81,24,can?Ink:Soft,true,1);
                    } else {
                        c.Text("Ne touche plus aux sticks",14,153,W-28,62,33,White,true,1);
                        c.Text(left.ToString("0.0")+" s",20,234,W-40,91,54,Green,true,1);
                        c.Box(146,360,W-292,8,4,Raised);
                        c.Box(146,360,(W-292)*Fraction(1-left/2.5),8,4,Green);
                    }
                }
                c.Text("Lecture seule    /    Échap pour quitter",6,453,W-12,32,14,Soft,false,1);
            }
        }
        [STAThread] static void Main(string[] args)
        {
            Init(); Application.Run(new Confirm(Array.IndexOf(args,"--both")>=0,Array.IndexOf(args,"--slow")>=0));
        }
    }
}
