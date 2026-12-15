using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace DriftLab
{
    internal static class Theme
    {
        public static Color Ink=Color.FromArgb(8,16,30), Card=Color.FromArgb(15,28,47),
            Raised=Color.FromArgb(22,39,62), Border=Color.FromArgb(43,65,91), Soft=Color.FromArgb(164,184,207),
            Sky=Color.FromArgb(64,222,238), White=Color.FromArgb(236,245,255), Amber=Color.FromArgb(255,182,106),
            Green=Color.FromArgb(113,233,180), Red=Color.FromArgb(255,125,133);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr handle,int attr,ref int value,int size);
        public static void Init()
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
        }
        public static void Dark(Form f)
        {
            int yes=1;
            try { DwmSetWindowAttribute(f.Handle,20,ref yes,4); } catch (DllNotFoundException) {}
        }
        public static Color Fade(Color c,int alpha) { return Color.FromArgb(alpha,c); }
        public static float Fraction(double value) { return (float)Math.Min(1,Math.Max(0,value)); }
    }

    internal sealed class Canvas : IDisposable
    {
        public readonly Graphics G;
        Dictionary<string,Font> fonts=new Dictionary<string,Font>();
        GraphicsState save;
        public Canvas(Graphics g,Size viewport,int w,int h)
        {
            G=g;
            save=g.Save();
            g.Clear(Theme.Ink);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            float s=Math.Min(viewport.Width/(float)w,viewport.Height/(float)h);
            g.TranslateTransform((viewport.Width-s*w)/2,(viewport.Height-s*h)/2);
            g.ScaleTransform(s,s);
        }
        public static PointF Logical(Point p,Size viewport,int w,int h)
        {
            float s=Math.Min(viewport.Width/(float)w,viewport.Height/(float)h);
            return new PointF((p.X-(viewport.Width-s*w)/2)/s,(p.Y-(viewport.Height-s*h)/2)/s);
        }
        public void Dispose()
        {
            G.Restore(save);
            foreach(var font in fonts.Values) font.Dispose();
        }
        public void Text(string s,float x,float y,float w,float h,float size,Color color,bool bold=false,int align=0,bool mono=false)
        {
            string key=size+"-"+bold+"-"+mono;
            Font font;
            if(!fonts.TryGetValue(key,out font)) {
                font=new Font(mono ? "Consolas" : (bold ? "Segoe UI Semibold" : "Segoe UI"),size,FontStyle.Regular,GraphicsUnit.Pixel);
                fonts.Add(key,font);
            }
            using(var fmt=new StringFormat(StringFormat.GenericTypographic))
            using(var brush=new SolidBrush(color)) {
                fmt.Alignment=align==0 ? StringAlignment.Near : align==1 ? StringAlignment.Center : StringAlignment.Far;
                fmt.LineAlignment=StringAlignment.Center;
                fmt.Trimming=StringTrimming.EllipsisCharacter;
                fmt.FormatFlags=StringFormatFlags.NoWrap;
                G.DrawString(s??"",font,brush,new RectangleF(x,y,w,h),fmt);
            }
        }
        public void Box(float x,float y,float w,float h,float r,Color fill,Color? stroke=null)
        {
            if(w<=0||h<=0) return;
            float d=Math.Min(Math.Min(w,h),Math.Max(1,2*r));
            using(var shape=new GraphicsPath())
            using(var brush=new SolidBrush(fill)){
                shape.AddArc(x,y,d,d,180,90); shape.AddArc(x+w-d,y,d,d,270,90);
                shape.AddArc(x+w-d,y+h-d,d,d,0,90); shape.AddArc(x,y+h-d,d,d,90,90);
                shape.CloseFigure(); G.FillPath(brush,shape);
                if(stroke.HasValue) using(var pen=new Pen(stroke.Value,1)) G.DrawPath(pen,shape);
            }
        }
        public void Line(float a,float b,float x,float y,Color color,float width=1)
        {
            using(var pen=new Pen(color,width)) G.DrawLine(pen,a,b,x,y);
        }
        public void Dot(float x,float y,float r,Color c)
        {
            using(var b=new SolidBrush(c)) G.FillEllipse(b,x-r,y-r,2*r,2*r);
        }
        public void Ring(float x,float y,float r,Color c,float width=1)
        {
            using(var p=new Pen(c,width)) G.DrawEllipse(p,x-r,y-r,2*r,2*r);
        }
        public void Logo(int x,int y)
        {
            Ring(x,y,15,Theme.Sky,2); Ring(x,y,8,Theme.Fade(Theme.Sky,140),1.5f);
            Line(x-19,y,x-9,y,Theme.Sky,2); Line(x+9,y,x+19,y,Theme.Sky,2);
            Dot(x+3,y-4,4,Theme.Sky);
        }
        public void Grid(float x,float y,float r)
        {
            Dot(x,y,r,Color.FromArgb(10,21,37));
            for(int i=1;i<=4;i++) Ring(x,y,r*i/4, i==4 ? Theme.Border : Theme.Fade(Theme.Border,145),i==4?2:1);
            for(int i=0;i<32;i++) {
                double a=i*Math.PI/16;
                float dx=(float)Math.Cos(a),dy=(float)Math.Sin(a), l=i%4==0 ? 8:3;
                Line(x+dx*(r-l),y+dy*(r-l),x+dx*r,y+dy*r,Theme.Border,1);
            }
            Line(x-r,y,x+r,y,Theme.Border);
            Line(x,y-r,x,y+r,Theme.Border);
        }
    }
}
