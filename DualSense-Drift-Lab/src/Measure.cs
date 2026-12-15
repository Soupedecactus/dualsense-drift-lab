using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace DriftLab
{
    internal sealed class Metric
    {
        public int Count, Active;
        public double SumSquared,Maximum,PeakStep;
        public double Rms {get{return Count>0?Math.Sqrt(SumSquared/Count):0;}}
        public double Fraction {get{return Count>0?(double)Active/Count:0;}}
        XY last;
        public void Add(XY v)
        {
            double r=v.R;
            if(Count>0) PeakStep=Math.Max(PeakStep,(v-last).R);
            Count++;
            if(r>1e-10) Active++;
            SumSquared+=r*r; Maximum=Math.Max(Maximum,r);
            last=v;
        }
    }

    internal static class Measure
    {
        public static double Median(int[] counts)
        {
            int n=counts.Sum();
            if(n<=0) throw new InvalidDataException("Aucune mesure.");
            int left=(n-1)/2,right=n/2,seen=0,a=-1;
            for(int j=0;j<counts.Length;j++) {
                seen+=counts[j];
                if(a<0 && seen>left) a=j;
                if(seen>right) return (a+j)*.5;
            }
            throw new InvalidDataException("Histogramme incohérent.");
        }
        public static double[] Centers(IEnumerable<Sample> samples)
        {
            int[][] hist={new int[256],new int[256],new int[256],new int[256]};
            foreach(var s in samples) for(int j=0;j<4;j++) hist[j][s.Axis(j)]++;
            return hist.Select(Median).ToArray();
        }
        public static StickProfile Fit(Sample[] rest,int side,double[] centers=null,double padding=0)
        {
            if(side<0 || side>1 || rest==null || rest.Length<2) throw new ArgumentException("Repos manquant.");
            if(centers==null) centers=Centers(rest);
            int i=side*2;
            var p=new StickProfile{X=centers[i],Y=centers[i+1],Method="Radial"};
            p.Validate();
            foreach(var s in rest) {
                XY v=Corrector.Normalize(p,s.Axis(i),s.Axis(i+1));
                double r=v.R;
                p.Dead=Math.Max(p.Dead,r);
                p.DeadX=Math.Max(p.DeadX,Math.Abs(v.X));
                p.DeadY=Math.Max(p.DeadY,Math.Abs(v.Y));
                int bin=(int)Math.Floor(v.Angle*8/Math.PI);
                p.Polar[bin&15]=Math.Max(p.Polar[bin&15],r);
                p.Polar[(bin+1)&15]=Math.Max(p.Polar[(bin+1)&15],r);
            }
            if(p.Dead>.35) throw new InvalidDataException("Fenêtre trop dispersée pour un profil au repos.");
            // Cover the largest observed normalized elliptical distance by scaling both semiaxes.
            double scale=1;
            if(p.DeadX>0 && p.DeadY>0) foreach(var s in rest) {
                XY v=Corrector.Normalize(p,s.Axis(i),s.Axis(i+1));
                double inner=Corrector.EllipseRadius(p,v.Angle);
                scale=Math.Max(scale,v.R/inner);
            }
            p.DeadX=Math.Max(1.0/255,p.DeadX*scale)+padding;
            p.DeadY=Math.Max(1.0/255,p.DeadY*scale)+padding;
            p.Dead+=padding;
            for(int j=0;j<16;j++) p.Polar[j]=Math.Max(1.0/255,p.Polar[j])+padding;
            p.Validate();
            return p;
        }
        public static Metric[] Summarize(IEnumerable<Sample> samples,CorrectionProfile profile)
        {
            var a=new Corrector(profile.Left);
            var b=new Corrector(profile.Right);
            var values=new[]{new Metric(),new Metric(),new Metric(),new Metric()};
            foreach(var s in samples) {
                values[0].Add(XY.Raw(s.LX,s.LY)); values[1].Add(a.Apply(s.LX,s.LY,s.Us));
                values[2].Add(XY.Raw(s.RX,s.RY)); values[3].Add(b.Apply(s.RX,s.RY,s.Us));
            }
            return values;
        }
    }
}
