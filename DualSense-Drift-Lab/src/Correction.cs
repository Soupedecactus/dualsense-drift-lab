using System;
using System.IO;

namespace DriftLab
{
    // Axis values are in HID counts for calibration, fractions of full scale after normalization.
    public struct XY
    {
        public double X,Y;
        public XY(double x,double y) { X=x; Y=y; }
        public double R {get{return Math.Sqrt(X*X+Y*Y);}}
        public double Angle {get{return Math.Atan2(Y,X);}}
        public static XY operator +(XY a,XY b) {return new XY(a.X+b.X,a.Y+b.Y);}
        public static XY operator -(XY a,XY b) {return new XY(a.X-b.X,a.Y-b.Y);}
        public static XY operator *(XY a,double k) {return new XY(a.X*k,a.Y*k);}
        public static XY Raw(int x,int y) {return new XY((x-127.5)/127.5,(y-127.5)/127.5);}
        public static double Clamp(double x) {return Math.Max(-1,Math.Min(1,x));}
    }

    public enum Model
    {
        Raw, Translation, Axis, Asymmetric, RadialOnly, Radial, Ellipse, Directional, Adaptive,
        Hysteresis, Median3, Exponential, LowPass, Kalman, Circular, Curve, History, Combined
    }

    public sealed class StickProfile
    {
        public string Method="Raw";
        public double X=127.5,Y=127.5;
        public double MinX=0,MinY=0,MaxX=255,MaxY=255;
        public double Dead,DeadX,DeadY;
        public double[] Polar=new double[16];
        public double Power=1.2;
        public double Alpha=.55;
        public double CutoffHz=35;
        public double NoiseRatio=.5;
        public double HistoryBoost=.012;
        public double AdaptiveLimit=.012;
        public StickProfile Copy()
        {
            var p=(StickProfile)MemberwiseClone();
            p.Polar=(double[])Polar.Clone();
            return p;
        }
        static void Limit(double d,double min,double max,string name)
        {
            if(double.IsNaN(d) || double.IsInfinity(d) || d<min || d>max)
                throw new InvalidDataException("Profil hors limites : "+name);
        }
        internal Model Validate()
        {
            Model model;
            if(!Enum.TryParse(Method,out model) || !Enum.IsDefined(typeof(Model),model) || model.ToString()!=Method)
                throw new InvalidDataException("Méthode inconnue.");
            Limit(X,74,181,"centre X"); Limit(Y,74,181,"centre Y");
            Limit(MinX,0,50,"min X"); Limit(MinY,0,50,"min Y"); Limit(MaxX,205,255,"max X"); Limit(MaxY,205,255,"max Y");
            Limit(Dead,0,.4,"zone morte"); Limit(DeadX,0,.4,"zone X"); Limit(DeadY,0,.4,"zone Y");
            if(Polar==null || Polar.Length!=16) throw new InvalidDataException("Il faut 16 rayons.");
            foreach(double d in Polar) Limit(d,0,.4,"zone directionnelle");
            Limit(Power,.6,2,"exposant"); Limit(Alpha,.02,1,"coefficient EMA");
            Limit(CutoffHz,1,200,"coupure"); Limit(NoiseRatio,.001,100,"Q/R");
            Limit(HistoryBoost,0,.05,"transition"); Limit(AdaptiveLimit,0,.05,"adaptation");
            return model;
        }
    }

    // One instance per stick and per continuous stream. No fitting during gameplay.
    public sealed class Corrector
    {
        readonly StickProfile p;
        readonly Model model;
        long lastUs;
        bool started, active;
        XY prev,prev2,filtered;
        double covariance=1, chatter, releaseTime;
        public Corrector(StickProfile profile)
        {
            if(profile==null) throw new ArgumentNullException("profile");
            model=profile.Validate();
            p=profile.Copy();
        }
        public void Reset() { started=false; active=false; chatter=0; covariance=1; releaseTime=0; }
        static double AxisNorm(double x,double c,double low,double high)
        {return XY.Clamp((x-c)/(x>=c ? high-c : c-low));}
        public static XY Normalize(StickProfile p,int x,int y)
        {return new XY(AxisNorm(x,p.X,p.MinX,p.MaxX),AxisNorm(y,p.Y,p.MinY,p.MaxY));}
        static double Axial(double v,double t)
        {return Math.Sign(v)*Math.Max(0,Math.Abs(v)-t)/(1-t);}
        public static XY Rescale(XY u,double t)
        {
            double r=u.R;
            if(r<=t+1e-12) return new XY();
            // The curve reaches one at unit radius. Preserve the original diagonals above it.
            if(r>=1 || t<=0) return u;
            return u*((r-t)/(r*(1-t)));
        }
        public static double RadiusAt(StickProfile p,double angle)
        {
            double idx=angle*(8/Math.PI);
            if(idx<0) idx+=16;
            int a=(int)Math.Floor(idx);
            return p.Polar[a&15]+(p.Polar[(a+1)&15]-p.Polar[a&15])*(idx-a);
        }
        public static double EllipseRadius(StickProfile p,double angle)
        {
            double x=Math.Cos(angle),y=Math.Sin(angle);
            if(p.DeadX<1e-12 || p.DeadY<1e-12) {
                if(Math.Abs(x)<1e-10) return p.DeadY;
                if(Math.Abs(y)<1e-10) return p.DeadX;
                return 0;
            }
            return 1/Math.Sqrt(x*x/(p.DeadX*p.DeadX)+y*y/(p.DeadY*p.DeadY));
        }
        static double Mid(double a,double b,double c)
        {return Math.Max(Math.Min(a,b),Math.Min(Math.Max(a,b),c));}

        public XY Apply(int x,int y,long us)
        {
            if((uint)x>255 || (uint)y>255) throw new ArgumentOutOfRangeException("Axe HID");
            if(model==Model.Raw) return XY.Raw(x,y);
            if(model==Model.RadialOnly) return Rescale(XY.Raw(x,y),p.Dead);
            if(model==Model.Translation) return new XY(XY.Clamp((x-p.X)/127.5),XY.Clamp((y-p.Y)/127.5));
            XY u=Normalize(p,x,y);
            switch(model) {
                case Model.Asymmetric: return u;
                case Model.Axis: return new XY(Axial(u.X,p.DeadX),Axial(u.Y,p.DeadY));
                case Model.Ellipse: return Rescale(u,EllipseRadius(p,u.Angle));
                case Model.Directional: return Rescale(u,RadiusAt(p,u.Angle));
                case Model.Radial: return Rescale(u,p.Dead);
                case Model.Circular: return u.R>1 ? u*(1/u.R) : u;
                case Model.Curve: {
                    var r=u.R;
                    return r<1e-12 ? new XY() : r>=1 ? u : u*Math.Pow(r,p.Power-1);
                }
            }
            if(started && (us<lastUs || us-lastUs>50000)) Reset();
            double dt=started?Math.Max(1,us-lastUs)/1e6:.004;
            lastUs=us;
            if(!started) {prev=prev2=filtered=u; started=true;}
            XY answer=u;
            double radius=u.R;
            switch(model) {
                case Model.Median3: answer=new XY(Mid(u.X,prev.X,prev2.X),Mid(u.Y,prev.Y,prev2.Y)); break;
                case Model.Exponential:
                case Model.LowPass: {
                    double alpha=model==Model.Exponential?p.Alpha:1-Math.Exp(-2*Math.PI*p.CutoffHz*dt);
                    filtered=filtered+(u-filtered)*alpha;
                    answer=filtered;
                    break;
                }
                case Model.Kalman: {
                    covariance+=p.NoiseRatio*dt/.004;
                    double k=covariance/(covariance+1);
                    filtered=filtered+(u-filtered)*k;
                    covariance*=1-k; answer=filtered; break;
                }
                case Model.Hysteresis: {
                    active=radius>(active?.75*p.Dead:p.Dead);
                    answer=active?Rescale(u,.75*p.Dead):new XY();
                    break;
                }
                case Model.Adaptive: {
                    // Only high-frequency direction reversals can increase the threshold.
                    // Never learn a center from a sustained or slow input.
                    XY v=u-prev, w=prev-prev2;
                    double z=v.X*w.X+v.Y*w.Y<0 ? Math.Min(v.R,w.R) : 0;
                    chatter=radius<.12?Math.Min(p.AdaptiveLimit,Math.Max(z,chatter*Math.Exp(-dt/.03))):0;
                    answer=Rescale(u,p.Dead+chatter);
                    break;
                }
                case Model.History:
                case Model.Combined: {
                    // Measure the cost of a brief, bounded increase after a large release.
                    if(radius>.55) releaseTime=.12;
                    else releaseTime=Math.Max(0,releaseTime-dt);
                    double t=model==Model.Combined?RadiusAt(p,u.Angle):p.Dead;
                    answer=Rescale(u,t+p.HistoryBoost*releaseTime/.12);
                    break;
                }
            }
            prev2=prev; prev=u;
            return answer;
        }
    }
}
