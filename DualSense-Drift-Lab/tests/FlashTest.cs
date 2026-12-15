using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DriftLab;

class FlashTest
{
    static int checks;
    static void Check(bool ok,string msg) { if(!ok) throw new Exception(msg); checks++; }
    class Model : IFlashLink
    {
        public List<string> ops=new List<string>();
        public uint start=FlashLogic.Locked, end=FlashLogic.Locked;
        public bool failUnlock, wrongValues, changeAfter, failFinalState;
        public int failLocks;
        bool unlocked;
        public uint NvsState() {
            ops.Add("state");
            if(ops.Count(o=>o=="state")==1) return start;
            if(failFinalState) throw new IOException("gone");
            return end;
        }
        public void Unlock() { ops.Add("unlock"); if(failUnlock) throw new IOException("x"); unlocked=true; }
        public void Lock() { ops.Add("lock"); if(failLocks-->0) throw new IOException("x"); unlocked=false; }
        public ushort[] Values() {
            ops.Add("values");
            var v=(ushort[])FlashLogic.Expected.Clone();
            if(wrongValues || (changeAfter && ops.Contains("lock"))) v[8]=1522;
            return v;
        }
        public bool Unlocked {get {return unlocked;}}
    }
    static void Fails(Model m,string msg)
    {
        try { FlashLogic.Run(m,_=>{}); } catch(InvalidDataException) { checks++; return; }
        throw new Exception(msg);
    }
    public static void Main()
    {
        var m=new Model();
        Check(FlashLogic.Run(m,_=>{})=="verrouillée","nominal");
        Check(m.ops.SequenceEqual(new[]{"state","values","unlock","lock","state","values"}),"sequence");
        var p=new Model{end=FlashLogic.PendingReboot};
        Check(FlashLogic.Run(p,_=>{})=="redémarrage en attente","pending");
        // Refusals before any write.
        foreach(var s in new uint[]{FlashLogic.Unlocked,FlashLogic.PendingReboot,0,0xFFFFFFFF}) {
            var x=new Model{start=s}; Fails(x,"start state"); Check(!x.ops.Contains("unlock") && !x.ops.Contains("lock"),"no write");
        }
        var w=new Model{wrongValues=true}; Fails(w,"values"); Check(!w.ops.Contains("unlock"),"no write on values");
        // Unlock failure still closes, never retries unlock.
        var u=new Model{failUnlock=true}; Fails(u,"unlock error");
        Check(u.ops.Count(o=>o=="unlock")==1 && u.ops.Count(o=>o=="lock")==1,"close after unlock error");
        // Lock retried once, never more, never a second unlock.
        var l1=new Model{failLocks=1}; Check(FlashLogic.Run(l1,_=>{})=="verrouillée","retry");
        Check(l1.ops.Count(o=>o=="lock")==2 && l1.ops.Count(o=>o=="unlock")==1,"one retry");
        var l2=new Model{failLocks=2,end=FlashLogic.Unlocked}; Fails(l2,"open NVS");
        Check(l2.ops.Count(o=>o=="lock")==2 && l2.ops.Count(o=>o=="unlock")==1,"bounded retries");
        Fails(new Model{end=FlashLogic.Unlocked},"final unlocked");
        Fails(new Model{changeAfter=true},"changed values");
        var f=new Model{failFinalState=true}; Fails(f,"unreadable final state");
        Check(f.ops.Count(o=>o=="lock")==1 && !f.ops.Skip(f.ops.IndexOf("lock")).Contains("values"),"no read after unreadable state");
        Console.WriteLine("FlashTest: "+checks+" checks passed (simulated only).");
    }
}
