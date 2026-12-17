using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

// WinMM returns ownership of each 50 ms PCM buffer before it is read.
sealed class Voice : IDisposable {
    [StructLayout(LayoutKind.Sequential, Pack=2)]
    struct Format { public ushort tag, channels; public uint rate, bytes; public ushort align, bits, extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct Header { public IntPtr data; public uint size, used; public IntPtr user; public uint flags, loops; public IntPtr next, reserved; }
    [DllImport("winmm.dll")] static extern uint waveInOpen(out IntPtr h,uint device,ref Format f,IntPtr cb,IntPtr arg,uint flags);
    [DllImport("winmm.dll")] static extern uint waveInPrepareHeader(IntPtr h,IntPtr p,uint size);
    [DllImport("winmm.dll")] static extern uint waveInAddBuffer(IntPtr h,IntPtr p,uint size);
    [DllImport("winmm.dll")] static extern uint waveInStart(IntPtr h);
    [DllImport("winmm.dll")] static extern uint waveInReset(IntPtr h);
    [DllImport("winmm.dll")] static extern uint waveInUnprepareHeader(IntPtr h,IntPtr p,uint size);
    [DllImport("winmm.dll")] static extern uint waveInClose(IntPtr h);
    const int Capacity=1600,Count=32;
    readonly uint size=(uint)Marshal.SizeOf(typeof(Header));
    readonly IntPtr[] p=new IntPtr[Count],data=new IntPtr[Count];
    readonly bool[] prepared=new bool[Count];
    IntPtr h;
    int next;
    static void Check(uint result){if(result!=0)throw new InvalidOperationException("Windows mic error "+result+". Check input device and privacy settings.");}
    static Format Pcm(){return new Format{tag=1,channels=1,rate=16000,bytes=32000,align=2,bits=16};}
    public static uint Probe(){
        var f=Pcm();IntPtr unused;
        return waveInOpen(out unused,0xffffffff,ref f,IntPtr.Zero,IntPtr.Zero,1); // WAVE_FORMAT_QUERY, no capture
    }
    public Voice(){
        var f=Pcm();
        try{
            Check(waveInOpen(out h,0xffffffff,ref f,IntPtr.Zero,IntPtr.Zero,0));
            for(int i=0;i<Count;i++){
                data[i]=Marshal.AllocHGlobal(Capacity);
                p[i]=Marshal.AllocHGlobal((int)size);
                Marshal.StructureToPtr(new Header{data=data[i],size=Capacity},p[i],false);
                Check(waveInPrepareHeader(h,p[i],size));prepared[i]=true;
                Check(waveInAddBuffer(h,p[i],size));
            }
            Check(waveInStart(h));
        }catch{Dispose();throw;}
    }
    public List<byte[]> Read(bool finish){
        if(finish)Check(waveInReset(h));
        var frames=new List<byte[]>();
        for(int n=0;n<Count;n++){
            int i=next;
            var info=(Header)Marshal.PtrToStructure(p[i],typeof(Header));
            if((info.flags&1)==0)break;
            if(info.used>Capacity||(info.used&1)!=0)throw new InvalidOperationException("Invalid microphone buffer.");
            if(info.used!=0){
                byte[] frame=new byte[info.used];Marshal.Copy(data[i],frame,0,frame.Length);frames.Add(frame);
            }
            if(!finish)Check(waveInAddBuffer(h,p[i],size));
            next=(i+1)%Count;
        }
        return frames;
    }
    public void Dispose(){
        if(h==IntPtr.Zero)return;
        waveInReset(h);
        for(int i=0;i<Count;i++){
            if(prepared[i]&&waveInUnprepareHeader(h,p[i],size)!=0)continue;
            if(p[i]!=IntPtr.Zero)Marshal.FreeHGlobal(p[i]);
            if(data[i]!=IntPtr.Zero){Marshal.Copy(new byte[Capacity],0,data[i],Capacity);Marshal.FreeHGlobal(data[i]);}
        }
        waveInClose(h);h=IntPtr.Zero;
    }
}

sealed class Phrases : IDisposable {
    readonly Queue<byte[]> lead=new Queue<byte[]>();
    readonly MemoryStream buf=new MemoryStream();
    int quiet,loud;
    double noise=50;
    public int Level{get;private set;}
    public byte[] Push(byte[] frame){
        long energy=0;
        for(int i=0;i+1<frame.Length;i+=2){int v=BitConverter.ToInt16(frame,i);energy+=v*v;}
        Level=(int)Math.Sqrt(energy/Math.Max(1,frame.Length/2));
        bool speech=Level>=Math.Max(135,Math.Min(1250,noise*3.2));
        if(buf.Length==0){
            if(!speech)noise=noise*.91+Level*.09;
            lead.Enqueue(frame);
            if(lead.Count>6)Wipe(lead.Dequeue());
            if(!speech)return null;
            while(lead.Count>0)Append(lead.Dequeue());
        }else Append(frame);
        if(speech){loud++;quiet=0;}else quiet++;
        if(buf.Length>950000)throw new InvalidOperationException("Pause between commands. Long recording discarded.");
        return quiet>=16?Flush():null;
    }
    void Append(byte[] b){buf.Write(b,0,b.Length);Wipe(b);}
    static void Wipe(byte[] b){Array.Clear(b,0,b.Length);}
    public byte[] Flush(){
        byte[] result=loud>=4 && buf.Length>=6400?buf.ToArray():null;
        Wipe(buf.GetBuffer());buf.SetLength(0);quiet=loud=0;
        while(lead.Count>0)Wipe(lead.Dequeue());
        return result;
    }
    public void Dispose(){FlushWithoutCopy();buf.Dispose();}
    void FlushWithoutCopy(){loud=0;Flush();}
}