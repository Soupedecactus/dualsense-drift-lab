using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace DriftLab
{
    public sealed class CaptureMeta
    {
        public int Schema=1;
        public string StartUtc, Kind, Source="Windows HID / ReadFile";
        public DeviceInfo Device;
        public int RequestedSeconds, Reports;
        public long DurationUs;
        public bool Complete;
        public string Note;
    }
    public sealed class Capture : IDisposable
    {
        public const string Header="t_us,LX,LY,RX,RY,seq,report_id,status0";
        readonly string file;
        readonly StreamWriter csv;
        long first;
        public CaptureMeta Meta { get; private set; }
        public string PathCsv { get {return file+".csv";} }
        public Capture(string directory, DeviceInfo device, string kind, int seconds, string note="")
        {
            if(!System.Text.RegularExpressions.Regex.IsMatch(kind,@"\A[a-z0-9_-]{1,48}\z")) throw new ArgumentException("Nom de test incorrect.");
            Directory.CreateDirectory(directory);
            file=Path.Combine(directory,DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'_",CultureInfo.InvariantCulture)+kind);
            Meta=new CaptureMeta { Kind=kind, Device=device, RequestedSeconds=seconds, Note=note };
            csv=new StreamWriter(new FileStream(file+".csv.part",FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(false),65536);
            csv.WriteLine(Header);
        }
        public void Add(Sample p)
        {
            if(Meta.Reports==0) { first=p.Us; Meta.StartUtc=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture); }
            long dt=p.Us-first;
            if(dt<Meta.DurationUs) throw new InvalidDataException("Horloge non monotone.");
            csv.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5},{6},{7}",dt,p.LX,p.LY,p.RX,p.RY,p.Seq,p.Id,p.Battery));
            Meta.Reports++;
            Meta.DurationUs=dt;
            if(Meta.Reports%1024==0) csv.Flush();
        }
        public void Finish()
        {
            if(Meta.Reports<2 || Meta.DurationUs<Meta.RequestedSeconds*1000000L) throw new InvalidDataException("Capture incomplète.");
            csv.Dispose();
            Meta.Complete=true;
            File.WriteAllText(file+".json.part",new JavaScriptSerializer().Serialize(Meta),new UTF8Encoding(false));
            File.Move(file+".json.part",file+".json");
            File.Move(file+".csv.part",PathCsv);
        }
        public void Dispose() { csv.Dispose(); }
    }
}
