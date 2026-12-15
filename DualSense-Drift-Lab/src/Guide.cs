using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Diagnostics;
using static DriftLab.Theme;

namespace DriftLab
{
    internal sealed class Guide : Form
    {
        const int W=920,H=644;
        readonly object gate=new object();
        readonly bool bt;
        readonly string kind;
        readonly System.Windows.Forms.Timer redraw=new System.Windows.Forms.Timer {Interval=33};
        readonly RectangleF action=new RectangleF(292,545,336,50);
        readonly int total=Step.Session().Count;
        volatile bool stop,startNow;
        bool connected,done,hover;
        Sample sample;
        string error;
        Step step;
        int idx,missed;
        double elapsed,holding;
        string deviceLabel;
        Thread worker;

        public Guide(bool bluetooth,string name)
        {
            bt=bluetooth; kind=name;
            Text="DualSense Drift Lab   •   Parcours guidé";
            BackColor=Ink; ForeColor=White;
            DoubleBuffered=true;
            AutoScaleMode=AutoScaleMode.None;
            var bounds=Screen.PrimaryScreen.WorkingArea;
            float scale=Math.Min(1.25f,Math.Min((bounds.Width-56)/(float)W,(bounds.Height-94)/(float)H));
            ClientSize=new Size((int)(W*scale),(int)(H*scale));
            MinimumSize=new Size(650,490);
            StartPosition=FormStartPosition.CenterScreen;
            Dark(this);
            redraw.Tick+=(s,e)=>Invalidate();
            Shown+=(s,e)=>{
                worker=new Thread(Read){IsBackground=true,Name="Parcours HID"};
                worker.Start(); redraw.Start();
            };
            FormClosing+=(s,e)=>{stop=true; redraw.Stop(); if(worker!=null) worker.Join(2000);};
            FormClosed+=(s,e)=>redraw.Dispose();
            KeyDown+=(s,e)=>{
                if(e.KeyCode==Keys.Escape) Close();
                if(e.KeyCode==Keys.Space || e.KeyCode==Keys.Enter) ActivateButton();
            };
            MouseMove+=(s,e)=>{
                hover=action.Contains(Canvas.Logical(e.Location,ClientSize,W,H));
                Cursor=hover?Cursors.Hand:Cursors.Default;
            };
            MouseClick+=(s,e)=>{ if(e.Button==MouseButtons.Left && action.Contains(Canvas.Logical(e.Location,ClientSize,W,H))) ActivateButton(); };
        }
        void ActivateButton()
        {
            if(done || error!=null) { Close(); return; }
            if(step==null && connected) startNow=true;
        }
        void Read()
        {
            GuidedRun run=null;
            try {
                using(var device=HidReader.Open(bt)) {
                    string label=device.Info.Transport+"    /    054C : 0CE6";
                    bool released=false;
                    while(!stop) {
                        var p=device.Next();
                        bool cross=(p.Buttons0&0x20)!=0;
                        if(!cross) released=true;
                        if(run==null && (startNow || cross && released))
                            run=new GuidedRun(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","captures"),device.Info,kind);
                        if(run!=null) run.Add(p);
                        lock(gate) {
                            connected=true; sample=p; deviceLabel=label;
                            if(run!=null) {
                                step=run.Current; idx=run.Index; missed=run.Missed; elapsed=run.Elapsed; holding=run.Holding;
                                if(run.Complete) { done=true; connected=false; return; }
                            }
                        }
                    }
                }
            } catch(Exception ex) {
                lock(gate){ error=ex.Message; connected=false; step=null; }
            } finally { if(run!=null) run.Dispose(); }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Step current; Sample p; string failure,label;
            double seconds,held; int index,miss; bool ok,finished;
            lock(gate) {
                current=step; p=sample; failure=error; label=deviceLabel;
                seconds=elapsed; held=holding; index=idx; miss=missed; ok=connected; finished=done;
            }
            using(var c=new Canvas(e.Graphics,ClientSize,W,H)) {
                c.Logo(51,39);
                c.Text("DualSense Drift Lab",82,17,280,42,21,White,true);
                c.Text("PARCOURS GUIDÉ",310,18,240,42,13,Soft,true);
                c.Dot(681,39,4,ok||finished?Green:Amber);
                c.Text(label??"Connexion…",697,21,200,34,14,Soft,false,0,true);
                c.Line(34,75,W-34,75,Border);
                if(finished || failure!=null) {
                    var color=finished?Green:Amber;
                    c.Ring(W/2,192,42,color,2);
                    c.Text(finished?"OK":"!",W/2-36,153,72,76,28,color,true,1);
                    c.Text(finished?"Parcours enregistré":"Parcours interrompu",20,260,W-40,65,38,White,true,1);
                    c.Text(finished?"Les rapports HID et les étapes sont enregistrés dans captures.":failure,23,330,W-46,40,19,Soft,false,1);
                    c.Text(finished?(miss>0?miss+" cible(s) non atteinte(s) à vérifier dans l’analyse.":"Les 16 cibles de direction ont été atteintes."):"Vérifie la connexion et relance le parcours.",20,380,W-40,40,17,color,true,1);
                    Button(c,"Fermer",true);
                } else if(current==null) {
                    c.Text("Diagnostic des deux sticks",30,108,W-60,70,39,White,true,1);
                    c.Text("Compte environ 3 minutes. Garde cette fenêtre visible.",30,177,W-60,34,20,Soft,false,1);
                    string[] lines={"Déplace les deux sticks ensemble, dans la même direction.","Tiens les cibles bleues jusqu’au signal de retour.","Relâche ou accompagne le mouvement selon la consigne."};
                    for(int i=0;i<3;i++) {
                        int y=238+i*78;
                        c.Box(88,y,744,66,12,Card,Border);
                        c.Dot(125,y+33,18,Raised);
                        c.Text((i+1).ToString(),106,y+13,38,38,17,Sky,true,1);
                        c.Text(lines[i],164,y+6,650,54,18,White,true);
                    }
                    c.Text("Reste hors jeu. La croix et les mouvements sont aussi visibles par les autres applications.",28,478,W-56,35,15,Soft,false,1);
                    Button(c,ok?"Commencer    •    Croix  /  Espace":"Connexion en cours…",ok);
                } else {
                    Color accent=current.IsRelease ? Green : current.IsRest ? Soft : Sky;
                    string tag=current.IsAim? (current.Kind=="aim_slow"?"RETOUR LENT":"RETOUR RAPIDE") : current.IsRest?"REPOS":current.IsRelease?"RETOUR":"MOUVEMENT";
                    c.Text(tag,37,93,260,32,14,accent,true);
                    c.Text(string.Format("ÉTAPE  {0:00} / {1}",index+1,total),W-300,93,263,32,14,Soft,true,2);
                    c.Text(current.Title,13,129,W-26,65,36,White,true,1);
                    c.Text(current.Hint,16,197,W-32,40,19,Soft,false,1);
                    double tx,ty; current.Target(seconds,out tx,out ty);
                    for(int i=0;i<2;i++) {
                        int x=i==0?268:652, y=384; const float r=111;
                        c.Grid(x,y,r);
                        float px=x+r*(p.Axis(2*i)-127.5f)/127.5f,py=y+r*(p.Axis(2*i+1)-127.5f)/127.5f;
                        if(!current.IsRest && !current.Kind.StartsWith("micro_") && current.Kind!="release_quick") {
                            float gx=x+(float)(r*tx),gy=y+(float)(r*ty);
                            bool hit=current.IsAim && current.OnTarget(p,i);
                            Color goal=hit?Green:Sky;
                            c.Line(x,y,gx,gy,Fade(goal,100),2);
                            c.Dot(gx,gy,22,Fade(goal,38)); c.Ring(gx,gy,22,goal,2);
                        }
                        c.Dot(px,py,14,Fade(Amber,42)); c.Dot(px,py,7,Amber);
                        c.Text(i==0?"GAUCHE":"DROIT",x-120,509,240,34,14,Soft,true,1);
                    }
                    c.Text(current.IsAim && held>0?"Tiens…":Math.Max(0,current.Seconds-seconds).ToString("0.0")+" s",378,350,164,50,24,accent,true,1);
                    c.Box(72,563,W-144,7,4,Raised);
                    c.Box(72,563,(W-144)*Fraction(current.IsAim?held/.50:seconds/current.Seconds),7,4,accent);
                    c.Text("Orange   •   position mesurée",72,582,360,35,15,Amber);
                    c.Text("Bleu   •   cible à suivre",W-390,582,318,35,15,Sky,false,2);
                }
                if(current==null) c.Text("Lecture seule     /     Échap pour quitter",8,601,W-16,30,14,Soft,false,1);
            }
        }
        void Button(Canvas c,string name,bool enabled)
        {
            c.Box(action.X,action.Y,action.Width,action.Height,10,enabled?(hover?White:Sky):Raised);
            c.Text(name,action.X,action.Y,action.Width,action.Height,17,enabled?Ink:Soft,true,1);
        }

        [STAThread] static int Main(string[] args)
        {
            Init();
            bool bt=Array.IndexOf(args,"--bt")>=0;
            string name=Array.IndexOf(args,"--after")>=0?"guided_after":"guided";
            using(var f=new Guide(bt,name)){
                if(args.Length==2 && args[0]=="--render-test") {
                    f.ClientSize=new Size(W,H);
                    f.connected=true; f.deviceLabel="USB    /    054C : 0CE6";
                    f.sample=new Sample{ LX=155,LY=129,RX=129,RY=130 };
                    using(var img=new Bitmap(W,H))
                    using(var g=Graphics.FromImage(img)){
                        f.OnPaint(new PaintEventArgs(g,f.ClientRectangle)); img.Save(args[1]+"-start.png");
                        f.step=Step.Session()[2]; f.idx=2;
                        f.OnPaint(new PaintEventArgs(g,f.ClientRectangle)); img.Save(args[1]+"-move.png");
                    }
                    return 0;
                }
                Application.Run(f);
            }
            return 0;
        }
    }
}
