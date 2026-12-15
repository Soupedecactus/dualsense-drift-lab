using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace DriftLab
{
    internal sealed class Step
    {
        public readonly string Kind, Title, Hint;
        public readonly int Dir;
        public readonly double Seconds;
        public Step(string kind,double secs,string title,string hint,int dir=-1)
        { Kind=kind; Seconds=secs; Title=title; Hint=hint; Dir=dir; }
        public bool IsAim { get {return Kind.StartsWith("aim_");} }
        public bool IsRelease { get {return Kind.StartsWith("release_");} }
        public bool IsRest { get {return Kind.StartsWith("rest_") || Kind=="pause";} }
        public static string[] Names={"droite","bas à droite","bas","bas à gauche","gauche","haut à gauche","haut","haut à droite"};
        public static string[] Labels={"E","SE","S","SO","O","NO","N","NE"};
        public static List<Step> Session()
        {
            var a=new List<Step>();
            a.Add(new Step("rest_pre",6,"Laisse les deux sticks libres","Garde la manette en main, sans toucher les sticks."));
            foreach(bool slow in new[]{false,true}) {
                string mode=slow?"slow":"quick";
                a.Add(new Step("pause",6,slow?"Retour lent  •  8 directions":"Retour rapide  •  8 directions",
                    slow?"Atteins les deux cibles, puis accompagne le retour au signal.":"Vise les deux cibles à la fois. Au signal, enlève les pouces."));
                foreach(int dir in new[]{0,4,6,2,7,3,5,1}) {
                    a.Add(new Step("aim_"+mode,10,"Les deux sticks "+(dir==0||dir==4?"à ":"en ")+Names[dir],
                        "Va jusqu’au bord et tiens les cibles bleues un instant.",dir));
                    a.Add(new Step("release_"+mode,slow?3.8:2.5,
                        slow?"Reviens lentement, puis lâche":"Lâche les deux sticks",
                        slow?"Accompagne le retour sur 2 secondes, puis enlève les pouces.":"Enlève les pouces et laisse les sticks revenir tout seuls.",dir));
                }
            }
            a.Add(new Step("pause",4,"La course des sticks","Suis les cibles avec les deux pouces. Pas besoin de forcer."));
            a.Add(new Step("circle_cw",12,"Deux tours dans le sens horaire","Pars à droite et longe le bord, sans appuyer sur les sticks."));
            a.Add(new Step("pause",3,"Relâche les sticks","Le sens de rotation va changer."));
            a.Add(new Step("circle_ccw",12,"Deux tours dans l’autre sens","Longe le bord des deux sticks dans le sens inverse des aiguilles."));
            a.Add(new Step("pause",3,"Relâche les sticks","On va mesurer la régularité des déplacements."));
            a.Add(new Step("sweep_x",12,"Va doucement de gauche à droite","Suis les deux cibles. Traverse le centre sans t’arrêter."));
            a.Add(new Step("sweep_y",12,"Va doucement de haut en bas","Suis les deux cibles. Traverse le centre sans t’arrêter."));
            a.Add(new Step("pause",3,"Relâche les sticks","On va mesurer le maintien et les petits mouvements."));
            a.Add(new Step("hold_e",5,"Maintiens les sticks à mi-course","Tiens la position vers la droite, sans corriger de petits écarts.",0));
            a.Add(new Step("hold_w",5,"Maintiens les sticks à mi-course","Tiens la position vers la gauche, sans corriger de petits écarts.",4));
            a.Add(new Step("pause",3,"Relâche les sticks","Le prochain test concerne les très petits gestes."));
            a.Add(new Step("micro_e",5,"Pousse à peine vers la droite","Fais un mouvement minuscule et maintiens-le, sans viser le point.",0));
            a.Add(new Step("pause",3,"Laisse les sticks libres","Enlève les deux pouces."));
            a.Add(new Step("micro_w",5,"Pousse à peine vers la gauche","Fais un mouvement minuscule et maintiens-le, sans viser le point.",4));
            a.Add(new Step("rest_post",30,"Laisse les deux sticks libres","Dernière mesure. Pose la manette et ne touche plus aux sticks."));
            return a;
        }
        public void Target(double t,out double x,out double y)
        {
            double a=Dir*Math.PI/4, r=IsAim ? 0.94 : Kind.StartsWith("hold_") ? 0.5 : 0;
            if(Kind=="release_slow") r=0.94*Math.Max(0,1-t/2);
            if(Kind.StartsWith("circle_")) { a=(Kind=="circle_cw"?1:-1)*t*4*Math.PI/Seconds; r=0.96; }
            x=r*Math.Cos(a); y=r*Math.Sin(a);
            double wave=-0.96*Math.Sin(t*2*Math.PI/Seconds);
            if(Kind=="sweep_x") x=wave;
            if(Kind=="sweep_y") y=wave;
        }
        public bool OnTarget(Sample p,int s)
        {
            double x=(p.Axis(2*s)-127.5)/127.5, y=(p.Axis(2*s+1)-127.5)/127.5;
            double a=Dir*Math.PI/4;
            return (x*Math.Cos(a)+y*Math.Sin(a) > .72 && Math.Abs(x*Math.Sin(a)-y*Math.Cos(a))<.42);
        }
    }

    // Guide timestamps come from the same clock as the HID data. Labels describe
    // requested gestures, not proof that the gesture actually occurred.
    internal sealed class GuidedRun : IDisposable
    {
        public readonly List<Step> Steps=Step.Session();
        public int Index {get;private set;}
        public double Elapsed {get;private set;}
        public double Holding {get;private set;}
        public int Missed {get;private set;}
        public bool Complete {get {return Index==Steps.Count;}}
        public Step Current {get{return Complete?null:Steps[Index];}}
        readonly Capture capture;
        readonly string labels;
        readonly StreamWriter log;
        long start=-1,phase,hold=-1;
        public GuidedRun(string directory,DeviceInfo info,string name)
        {
            capture=new Capture(directory,info,name,0,"Parcours guidé. Les phases sont des consignes à valider sur le signal.");
            labels=Path.ChangeExtension(capture.PathCsv,".events.csv");
            try {
                log=new StreamWriter(new FileStream(labels+".part",FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(false));
                log.WriteLine("index,kind,direction,from_us,to_us,quality");
            } catch {capture.Dispose(); throw;}
        }
        public void Add(Sample p)
        {
            if(Complete) return;
            if(start<0) start=phase=p.Us;
            capture.Add(p);
            Elapsed=(p.Us-phase)/1e6;
            var step=Current;
            if(step.IsAim && step.OnTarget(p,0) && step.OnTarget(p,1)) {
                if(hold<0) hold=p.Us;
            } else hold=-1;
            Holding=hold<0?0:(p.Us-hold)/1e6;
            if(Elapsed<step.Seconds && Holding<.50) return;
            bool missed=step.IsAim && Holding<.50;
            if(missed) Missed++;
            log.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5}",
                Index,step.Kind,step.Dir<0?"-":Step.Labels[step.Dir],phase-start,p.Us-start,step.IsAim?(missed?"missed":"reached"):"requested"));
            log.Flush();
            Index++; phase=p.Us; Elapsed=0; Holding=0; hold=-1;
            if(Complete) {
                log.Dispose();
                File.Move(labels+".part",labels);
                capture.Finish();
            }
        }
        public void Dispose() { log.Dispose(); capture.Dispose(); }
    }
}
