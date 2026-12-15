using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DriftLab;

class TrialTest
{
    static int checks;
    static void Check(bool ok,string msg) { if(!ok) throw new Exception(msg); checks++; }
    class Model : ITrialLink
    {
        public int reads=0,locks=0,failLock=0,failCommand=0,moveAt=0,gapAt=0,badSeq=0;
        public List<CenterOperation> ops=new List<CenterOperation>();
        public bool low,other,pressed;
        public void RequireLocked() { if(++locks==failLock) throw new InvalidDataException("unlock"); }
        public void Center(CenterOperation op) {
            ops.Add(op);
            if(failCommand==ops.Count) throw new InvalidDataException("bad reply");
        }
        public Sample Read() {
            int k=++reads;
            return new Sample{ Us=4000L*k+(k==gapAt?100000:0), LX=(byte)(moveAt==k?169:other?128:155),
                LY=131, RX=128,RY=129,Seq=(k+(badSeq==k?1:0))%256,Id=1, Battery=low?2:0x28,Buttons0=(byte)(pressed?40:8) };
        }
    }
    static void Fails(Action body,string msg) {
        try { body(); }
        catch(InvalidDataException) {checks++;return;}
        throw new Exception(msg);
    }
    static void Reject(Model d, int? count=null)
    {
        Fails(()=>TrialLogic.Run(d,x=>{}),"trial not rejected");
        Check(count.HasValue?d.ops.Count==count.Value:!d.ops.Contains(CenterOperation.Finish),"unsafe close");
    }
    public static void Main()
    {
        var m=new Model(); TrialLogic.Run(m,_=>{});
        Check(m.ops.SequenceEqual(new[]{CenterOperation.Begin,CenterOperation.Sample,CenterOperation.Sample,CenterOperation.Sample,CenterOperation.Sample,CenterOperation.Finish}),"handshake");
        Check(m.locks==3,"lock count");
        var before=new Model();
        TrialLogic.Preflight(before);
        Check(before.ops.Count==0,"preflight");
        foreach(var op in Enum.GetValues(typeof(CenterOperation)).Cast<CenterOperation>()) {
            var frame=TrialLogic.Frame(op);
            Check(frame.Length==64 && frame[0]==0x82 && frame[1]==(op==CenterOperation.Begin?1:op==CenterOperation.Sample?3:2) && frame[2]==1 && frame[3]==1 && frame.Skip(4).All(b=>b==0),"frame");
            var good=new byte[64]; good[0]=0x83; good[1]=good[2]=1; good[3]=(byte)(op==CenterOperation.Finish?2:1);
            TrialLogic.VerifyReply(op,good);
            for(int j=0;j<4;j++) {
                byte[] bad=(byte[])good.Clone(); bad[j]=0;
                Fails(()=>TrialLogic.VerifyReply(op,bad),"bad frame");
            }
            Fails(()=>TrialLogic.VerifyReply(op,new byte[4]),"truncated");
        }
        for(int i=1;i<=6;i++) Reject(new Model {failCommand=i},i);
        Reject(new Model{low=true},0); Reject(new Model{other=true},0); Reject(new Model{pressed=true},0);
        Reject(new Model{failLock=1},0); Reject(new Model{failLock=2},5); Reject(new Model{failLock=3},6);
        Reject(new Model{moveAt=420}); Reject(new Model{moveAt=1520}); Reject(new Model{moveAt=m.reads-1});
        Reject(new Model{badSeq=1600}); Reject(new Model{gapAt=800});
        foreach(int b in new[]{-1,0,1,5,0x15,0x2f,0x3a,0xa0,0xb0,0xf1,0x100}) Check(!TrialLogic.PowerOk(b),"power");
        Console.WriteLine("TrialTest: "+checks+" checks passed (simulated only).");
    }
}
