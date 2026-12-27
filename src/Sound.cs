using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
using System.Collections.Generic;

[ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class DeviceEnum{}
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices {void Skip();void GetDefault(int flow,int role,out Device d);}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device {void Activate(ref Guid g,int context,IntPtr p,[MarshalAs(UnmanagedType.IUnknown)]out object client);}
[ComImport,Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Client{
 void Initialize(int mode,uint flags,long duration,long period,IntPtr fmt,IntPtr session);
 void A();void B();void C();void D();void GetMixFormat(out IntPtr fmt);void E();
 void Start();void Stop();void F();void G();void GetService(ref Guid g,[MarshalAs(UnmanagedType.IUnknown)]out object capture);
}
[ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Capture{void GetBuffer(out IntPtr data,out uint frames,out uint flags,out ulong pos,out ulong time);void ReleaseBuffer(uint frames);void GetNextPacketSize(out uint n);}
class Loopback{
 public volatile bool stop;
 public Action<int,int> ready;
 public Action<short[],int,long> audio;
 public void Run(bool probe){
  Devices devices=null;Device d=null;Client client=null;Capture c=null;IntPtr fmt=IntPtr.Zero;bool started=false;
  try{
   devices=(Devices)new DeviceEnum();devices.GetDefault(0,1,out d);Guid g=typeof(Client).GUID;object o;
   d.Activate(ref g,23,IntPtr.Zero,out o);client=(Client)o;client.GetMixFormat(out fmt);
   int ch=Marshal.ReadInt16(fmt,2),rate=Marshal.ReadInt32(fmt,4),bits=Marshal.ReadInt16(fmt,14),type=(ushort)Marshal.ReadInt16(fmt);
   if(type==65534)type=Marshal.ReadInt32(fmt,24);
   if(!(type==3&&bits==32)&&!(type==1&&(bits==16||bits==24||bits==32)))throw new Exception("Неподдерживаемый формат устройства вывода.");
   client.Initialize(0,0x20000,2000000,0,fmt,IntPtr.Zero);
   g=typeof(Capture).GUID;client.GetService(ref g,out o);c=(Capture)o;
   ready(rate,Math.Min(2,ch));if(probe)return;
   float[] floats=new float[0];short[] pcm=new short[0];byte[] bytes=new byte[0];
   client.Start();started=true;
   while(!stop){
    uint n;c.GetNextPacketSize(out n);
    if(n==0){Thread.Sleep(5);continue;}
    uint frames,flags;ulong pos,t;IntPtr p;c.GetBuffer(out p,out frames,out flags,out pos,out t);
    int count=(int)frames*Math.Min(2,ch);
    try{
     int size=(int)frames*ch;
     if(pcm.Length<count)pcm=new short[count];
     if((flags&2)!=0||p==IntPtr.Zero)Array.Clear(pcm,0,count);
     else{
      if(type==3){if(floats.Length<size)floats=new float[size];Marshal.Copy(p,floats,0,size);}
      else{int len=size*(bits/8);if(bytes.Length<len)bytes=new byte[len];Marshal.Copy(p,bytes,0,len);}
      for(int i=0;i<count;i++){
       int j=ch<=2?i:(i/2)*ch+i%2;
       if(type==3)pcm[i]=(short)Math.Max(-32768,Math.Min(32767,(int)(floats[j]*32768)));
       else pcm[i]=BitConverter.ToInt16(bytes,(j+1)*(bits/8)-2);
      }
     }
    }finally{c.ReleaseBuffer(frames);}
    long wall=DateTime.UtcNow.Ticks;
    long delta=(long)(System.Diagnostics.Stopwatch.GetTimestamp()*(10000000.0/System.Diagnostics.Stopwatch.Frequency))-(long)t;
    if((flags&4)!=0||delta<0||delta>20000000)delta=frames*10000000L/rate;
    if(count>0)audio(pcm,count,wall-delta);
   }
  }finally{
   if(started)try{client.Stop();}catch{}
   if(fmt!=IntPtr.Zero)Marshal.FreeCoTaskMem(fmt);
   foreach(object obj in new object[]{c,client,d,devices})if(obj!=null)Marshal.ReleaseComObject(obj);
  }
 }
}
class Parts : IDisposable{
 readonly int rate,ch;readonly string dir;readonly string[] titles;readonly bool silence;readonly double threshold;
 public int SampleRate {get{return rate;}}
 public int Channels {get{return ch;}}
 BinaryWriter writer;string temp,current="",last="";int index,quiet;long size,headerAt,lastSignal;
 bool heardSignal;
 public Action<string> saved;public volatile int peak;public string active="";
 public Parts(string folder,int hz,int channels,string[] names,bool bySilence,double gap){
  rate=hz;ch=channels;dir=folder;titles=names;silence=bySilence;threshold=gap;
 }
 static string Clean(string name){
  foreach(char c in Path.GetInvalidFileNameChars())name=name.Replace(c,'_');
  name=name.Trim().TrimEnd('.');if(name.Length>105)name=name.Substring(0,105).TrimEnd(' ','.');
  if(System.Text.RegularExpressions.Regex.IsMatch(name,@"(?i)^(con|aux|nul|prn|com\d|lpt\d)(\.|$)"))name="_"+name;
  return name;
 }
 void Header(){
  long pos=writer.BaseStream.Position;writer.BaseStream.Position=0;
  writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write((int)size+36);writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
  writer.Write(16);writer.Write((short)1);writer.Write((short)ch);writer.Write(rate);writer.Write(rate*ch*2);
  writer.Write((short)(ch*2));writer.Write((short)16);writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write((int)size);
  writer.BaseStream.Position=Math.Max(44,pos);headerAt=size;
 }
 void Open(string name){
  size=0;temp=Path.Combine(dir,Guid.NewGuid()+".wav.part");writer=new BinaryWriter(new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.Read));
  Header();index++;current=name;active=name;
 }
 void Finish(){
  if(writer==null)return;
  try{Header();}finally{writer.Dispose();writer=null;}
  string name=Clean(index<=titles.Length?titles[index-1]:current);
  if(name.Length==0)name="Запись "+index.ToString("000");
  string dest=Path.Combine(dir,"MP3");
  int ordinal=File.Exists(Path.Combine(dir,name+".wav"))||File.Exists(Path.Combine(dest,name+".mp3"))?2:1;
  string file;
  do{file=Path.Combine(dir,name+" ("+(ordinal++)+").wav");}while(File.Exists(file)||File.Exists(Path.Combine(dest,Path.GetFileNameWithoutExtension(file)+".mp3")));
  File.Move(temp,file);active="";if(saved!=null)saved(file);
 }
 byte[] buf=new byte[0];
 public void Push(short[] data,int n,string title,bool cut,long now,bool protect=false){
  int max=0;for(int i=0;i<n;i++)max=Math.Max(max,Math.Abs((int)data[i]));peak=max;
  bool signal=max>=65;
  bool different=title!=""&&last!=""&&last!=title;
  if(title!="")last=title;
  if(writer!=null&&(cut||different||size>1900000000L||(!protect&&heardSignal&&signal&&silence&&(quiet>=threshold*rate*ch||now-lastSignal>=threshold*1000)))){
   Finish();heardSignal=false;quiet=0;
  }
  if(cut||different||protect){quiet=0;lastSignal=now;}
  if(signal){heardSignal=true;quiet=0;lastSignal=now;}else quiet=Math.Min(rate*ch*60,quiet+n);
  if(writer==null){if(max==0&&!protect&&!cut)return;Open(title);}
  if(current==""&&title!="")active=current=title;
  if(buf.Length<n*2)buf=new byte[n*2];Buffer.BlockCopy(data,0,buf,0,n*2);writer.Write(buf,0,n*2);size+=n*2;
  if(size-headerAt>=rate*ch*4)Header();
 }
 public void Dispose(){Finish();}
}
class BufferedAudio : IDisposable{
 class Block {
  public short[] data;
  public long time;
  public string name;
  public bool cut,zero;
 }
 readonly List<Block> queue=new List<Block>();
 readonly Parts parts;
 string last="";
 long guardUntil=0,lastBoundary=0,future=0;
 string futureName="";
 public BufferedAudio(Parts output){parts=output;}
 public void Add(short[] pcm,int n,long time,string name,long mark,bool manual){
  var block=new Block{data=new short[n],time=time,name=name,zero=true};
  Array.Copy(pcm,block.data,n);
  for(int i=0;i<n;i++)if(pcm[i]!=0){block.zero=false;break;}
  queue.Add(block);
  if(manual)future=0;
  if(future!=0){
   mark=future;name=futureName;future=0;
  }
  if(!manual&&mark>time&&mark<=time+1000000&&
     (mark-time)*parts.SampleRate>=10000000L*(n/parts.Channels)){
   future=mark;futureName=name;block.name=last;
   while(queue.Count>0&&time-queue[0].time>=16000000)WriteOne();
   return;
  }
  bool change=last!=""&&name!=""&&last!=name;
  if(name!="")last=name;
  if(manual||change||mark>0){
   if(!manual&&(mark<=0||mark<time-15500000||mark>time+1000000))mark=time;
   if(manual)mark=time;
   long target=mark;
   bool silent=false;
   if(!manual){
    for(int i=0;i<queue.Count;){
     if(!queue[i].zero){i++;continue;}
     int a=i++;
     while(i<queue.Count&&queue[i].zero)i++;
     long begin=queue[a].time,end=queue[i-1].time;
     if(end-begin<100000)continue;
     long until=end+queue[i-1].data.Length/parts.Channels*10000000L/parts.SampleRate;
     if(begin<=mark&&mark<=until){
      silent=true;target=Math.Max(begin,Math.Min(end,mark-300000));break;
     }
    }
   }
   int k=queue.Count-1;
   while(k>0&&queue[k].time>target&&!queue[k-1].cut)k--;
   int prior=-1;
   if(!manual&&lastBoundary!=0&&time-lastBoundary<12000000){
    prior=queue.FindLastIndex(x=>x.cut);
   }
   if(prior>=0)k=prior;
   else if(!manual&&!silent){
    // Split the interleaved PCM on a whole frame, with no overlap or discarded samples.
    Block left=queue[k];
    long frames=((target-left.time)*parts.SampleRate+5000000L)/10000000L;
    int length=left.data.Length/parts.Channels;
    if(frames>=length&&k+1<queue.Count)k++;
    else if(frames>0&&frames<length){
     int pos=(int)frames*parts.Channels;
     var right=new Block{time=target,name=name,zero=left.zero,data=new short[left.data.Length-pos]};
     Array.Copy(left.data,pos,right.data,0,right.data.Length);
     Array.Resize(ref left.data,pos);
     if(left==block)left.name=queue.Count>=2?queue[k-1].name:"";
     queue.Insert(++k,right);
    }
   }
   queue[k].cut=true;lastBoundary=time;
   for(int i=k;i<queue.Count;i++)queue[i].name=name;
  }
  while(queue.Count>0&&time-queue[0].time>=16000000)WriteOne();
 }
 void WriteOne(){
  var b=queue[0];queue.RemoveAt(0);
  if(b.cut)guardUntil=b.time+20000000;
  bool protect=b.time<guardUntil||queue.Exists(x=>x.cut);
  parts.Push(b.data,b.data.Length,b.name,b.cut,b.time/10000,protect);
 }
 public void Dispose(){
  try{while(queue.Count>0)WriteOne();}finally{parts.Dispose();}
 }
}
