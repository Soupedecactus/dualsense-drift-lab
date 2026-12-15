using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace DriftLab
{
    internal static class Storage
    {
        public static string Home {get {return Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));}}
        public static string Folder(string name) {return Path.Combine(Home,name);}
        public static T Read<T>(string path,int max=65536)
        {
            var f=new FileInfo(path);
            if(!f.Exists || f.Length<=0 || f.Length>max) throw new InvalidDataException("Taille de fichier incorrecte.");
            return new JavaScriptSerializer {MaxJsonLength=max, RecursionLimit=14}.Deserialize<T>(File.ReadAllText(path,Encoding.UTF8));
        }
        public static void AtomicWrite(string path,Action<StreamWriter> write)
        {
            path=Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+"."+Guid.NewGuid().ToString("N")+".part";
            try {
                using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var w=new StreamWriter(fs,new UTF8Encoding(false))) {write(w); w.Flush(); fs.Flush(true);}
                if(File.Exists(path)) File.Replace(temp,path,path+".previous");
                else File.Move(temp,path);
            } finally { if(File.Exists(temp)) File.Delete(temp); }
        }
        public static void Json(string path,object o)
        { AtomicWrite(path,w=>w.WriteLine(new JavaScriptSerializer().Serialize(o))); }
    }

    public sealed class CorrectionProfile
    {
        public int Schema=1;
        public string Name="Profil local", Hardware, Firmware, Update, Transport, Fit, State;
        public StickProfile Left=new StickProfile(), Right=new StickProfile();
        public void Validate()
        {
            if(Schema!=1 || string.IsNullOrWhiteSpace(Name) || Name.Length>100 || Left==null || Right==null || Name.Any(char.IsControl))
                throw new InvalidDataException("Profil non valide.");
            Left.Validate(); Right.Validate();
        }
        public bool Compatible(DeviceInfo d)
        {
            return d!=null && d.Vid=="054C" && d.Pid=="0CE6" && Transport==d.Transport &&
                   !string.IsNullOrEmpty(Hardware) && Hardware==d.Hardware && Firmware!=null && Firmware==d.Firmware &&
                   Update!=null && Update==d.Update;
        }
        public CorrectionProfile Copy()
        {
            var c=(CorrectionProfile)MemberwiseClone(); c.Left=Left.Copy(); c.Right=Right.Copy(); return c;
        }
        public void Save(string path) { Validate(); Storage.Json(path,this); }
        public static CorrectionProfile Load(string path)
        {
            var c=Storage.Read<CorrectionProfile>(path);
            if(c==null) throw new InvalidDataException("Profil vide.");
            c.Validate(); return c;
        }
        public static CorrectionProfile ForDevice(DeviceInfo d,string name)
        {
            return new CorrectionProfile{Name=name,Transport=d.Transport,Hardware=d.Hardware,Firmware=d.Firmware,Update=d.Update};
        }
    }

    public sealed class TraceFile
    {
        public string FileName;
        public CaptureMeta Meta;
        public Sample[] Samples;
        public double Hz { get {return (Samples.Length-1)*1e6/Samples[Samples.Length-1].Us;} }
        public static TraceFile Load(string path)
        {
            if(!path.EndsWith(".csv",StringComparison.OrdinalIgnoreCase) || path.EndsWith(".events.csv",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Choisis un CSV de capture terminé.");
            var meta=Storage.Read<CaptureMeta>(Path.ChangeExtension(path,".json"));
            if(meta==null || meta.Schema!=1 || !meta.Complete || meta.Device==null || meta.Device.Vid!="054C" ||
                meta.Device.Pid!="0CE6" || meta.Reports<2 || meta.Reports>2000000 || meta.DurationUs<=0 ||
                meta.DurationUs>7200000000L || meta.Kind==null || meta.Kind.Length>48 ||
                (meta.Device.Transport!="USB" && meta.Device.Transport!="Bluetooth"))
                throw new InvalidDataException("Métadonnées HID incompatibles.");
            if(new FileInfo(path).Length>128*1024*1024) throw new InvalidDataException("Capture trop grande.");
            var data=new Sample[meta.Reports];
            using(var r=new StreamReader(path,Encoding.UTF8)) {
                if(r.ReadLine()!=Capture.Header) throw new InvalidDataException("En-tête incorrect.");
                for(int i=0;i<data.Length;i++) {
                    string line=r.ReadLine();
                    if(line==null || line.Length>140) throw new InvalidDataException("Capture tronquée ou ligne trop longue.");
                    string[] v=line.Split(',');
                    if(v.Length!=8) throw new InvalidDataException("Nombre de colonnes inattendu.");
                    var inv=CultureInfo.InvariantCulture;
                    var p=new Sample{Us=long.Parse(v[0],inv),LX=byte.Parse(v[1],inv),LY=byte.Parse(v[2],inv),RX=byte.Parse(v[3],inv),RY=byte.Parse(v[4],inv),
                        Seq=int.Parse(v[5],inv),Id=byte.Parse(v[6],inv),Battery=int.Parse(v[7],inv)};
                    bool simple=meta.Device.Transport=="Bluetooth" && p.Id==1;
                    if((i==0?p.Us!=0:p.Us<data[i-1].Us) || p.Seq>255 || p.Battery>255 ||
                      (simple ? p.Seq!=-1 || p.Battery!=-1 : p.Seq<0 || p.Battery<0 || p.Id!=(meta.Device.Transport=="USB"?1:49)))
                        throw new InvalidDataException("Rapport ou chronologie incorrects.");
                    data[i]=p;
                }
                if(r.ReadLine()!=null || data[data.Length-1].Us!=meta.DurationUs) throw new InvalidDataException("Durée ou nombre de rapports incorrect.");
            }
            return new TraceFile{Meta=meta,FileName=path,Samples=data};
        }
        public IEnumerable<Sample> Slice(long fromUs,long endUs)
        {
            foreach(var p in Samples) {
                if(p.Us>=endUs) yield break;
                if(p.Us>=fromUs) yield return p;
            }
        }
    }
}
