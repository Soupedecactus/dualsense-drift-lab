using System;
using System.IO;
using System.Linq;

namespace DriftLab
{
    internal enum CenterOperation { Begin, Sample, Finish }
    internal interface ITrialLink
    {
        void RequireLocked();
        void Center(CenterOperation operation);
        Sample Read();
    }

    // One directed experiment on the specific, measured controller. The safeguard
    // envelope is intentionally not a general calibration policy for other devices.
    internal static class TrialLogic
    {
        internal static byte[] Frame(CenterOperation command)
        {
            var bytes=new byte[64]; bytes[0]=0x82;
            switch(command) {
                case CenterOperation.Begin: bytes[1]=1; break;
                case CenterOperation.Sample: bytes[1]=3; break;
                case CenterOperation.Finish: bytes[1]=2; break;
                default: throw new ArgumentOutOfRangeException("command");
            }
            bytes[2]=1; bytes[3]=1;
            return bytes;
        }
        internal static void VerifyReply(CenterOperation command,byte[] reply)
        {
            if(reply==null || reply.Length!=64 || reply[0]!=0x83 || reply[1]!=1 || reply[2]!=1 ||
                reply[3]!=(command==CenterOperation.Finish?2:1))
                throw new InvalidDataException("Réponse de calibration inattendue. Aucune autre commande.");
        }
        internal static bool PowerOk(int status)
        {
            int state=status>>4, level=status&15;
            return status>=0 && status<=255 && level<=10 && (state==2 || (state==0 || state==1) && level>=6);
        }
        internal sealed class Bounds
        {
            readonly int[] lo={255,255,255,255}, hi={0,0,0,0};
            public void Add(Sample p,bool before)
            {
                if(p.Id!=1 || !PowerOk(p.Battery) || p.Seq<0 || p.Seq>255)
                    throw new InvalidDataException("Alimentation ou format HID non conforme.");
                if(p.Buttons0!=8 || p.Buttons1!=0 || (p.Buttons2&7)!=0 || p.L2>2 || p.R2>2)
                    throw new InvalidDataException("Une commande physique est active.");
                if(p.LX<(before?147:119) || p.LX>160 || p.LY<119 || p.LY>136 ||
                   p.RX<119 || p.RX>136 || p.RY<119 || p.RY>136)
                    throw new InvalidDataException("Position hors du repos attendu. Refaire le diagnostic.");
                for(int j=0;j<4;j++) {
                    int x=p.Axis(j);
                    lo[j]=Math.Min(lo[j],x); hi[j]=Math.Max(hi[j],x);
                    if(hi[j]-lo[j]>3) throw new InvalidDataException("Les sticks ne sont pas suffisamment stables.");
                }
            }
            public override string ToString()
            {
                return string.Join(" ",Enumerable.Range(0,4).Select(j=>lo[j]+".."+hi[j]));
            }
        }
        static void Stable(ITrialLink link,Bounds limits,int durationMs,bool before)
        {
            var p=link.Read();
            long start=p.Us; int count=1;
            limits.Add(p,before);
            do {
                Sample q=link.Read();
                if((q.Seq-p.Seq+256)%256!=1 || q.Us<p.Us || q.Us-p.Us>30000)
                    throw new InvalidDataException("Flux HID non continu.");
                p=q; count++;
                limits.Add(p,before);
            } while(p.Us-start<durationMs*1000L);
            if(count<durationMs*.21 || count>durationMs*.30+3) throw new InvalidDataException("Cadence USB inattendue.");
        }
        public static string Preflight(ITrialLink link)
        {
            for(int i=0;i<40;i++) link.Read(); // discard buffered input during the repeated snapshot queries
            var bounds=new Bounds();
            Stable(link,bounds,5000,true);
            return bounds.ToString();
        }
        public static void Run(ITrialLink link,Action<string> log)
        {
            log("Repos vérifié : "+Preflight(link));
            link.RequireLocked();
            for(int i=0;i<36;i++) link.Read();
            Stable(link,new Bounds(),500,true);
            log("Début de la passe centre temporaire.");
            link.Center(CenterOperation.Begin);
            // No persistent-memory command, no competing request during the handshake,
            // no automatic close after a failure (closing would accept a partial sample).
            var session=new Bounds();
            for(int i=0;i<4;i++) {
                Stable(link,session,300,false);
                link.Center(CenterOperation.Sample);
            }
            Stable(link,session,520,false);
            // These are two distinct feature channels. Re-check the lock immediately
            // before accepting the samples. No closing command on any anomaly.
            link.RequireLocked();
            for(int i=0;i<36;i++) session.Add(link.Read(),false);
            Stable(link,session,160,false);
            log("Quatre échantillons acceptés. Enveloppe pendant la passe : "+session);
            link.Center(CenterOperation.Finish);
            log("Réponse finale conforme. Contrôle du verrou.");
            link.RequireLocked();
        }
    }
}
