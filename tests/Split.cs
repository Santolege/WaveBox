using System;
using System.IO;
using System.Linq;
class Verify {
 static int cnt;
 static void Check(short[] src,int hz,int ch,int edge,int latency,bool same,int gap){
  string dir=Directory.CreateDirectory(Path.Combine("build",Guid.NewGuid().ToString())).FullName;
  long t=DateTime.UtcNow.Ticks; int packet=hz/100;
  int fire=edge/packet+latency;
  using(var output=new BufferedAudio(new Parts(dir,hz,ch,new string[0],true,2.5))){
   for(int j=0;j*packet*ch<src.Length;j++){
    int n=Math.Min(packet*ch,src.Length-j*packet*ch);
    var pcm=new short[n];Array.Copy(src,j*packet*ch,pcm,0,n);
    output.Add(pcm,n,t+100000*j,(j<fire||same)?"A":"B",j==fire?t+(long)Math.Round(edge*1e7/hz):0,false);
   }
  }
  var files=Directory.GetFiles(dir).OrderBy(x=>x).ToArray();
  if(files.Length!=2)throw new Exception("count "+files.Length);
  int offset=0;
  foreach(var f in files){
   var data=File.ReadAllBytes(f);
   if(data.Length-44!=BitConverter.ToInt32(data,40))throw new Exception("header");
   for(int i=44;i<data.Length;i+=2)if(BitConverter.ToInt16(data,i)!=src[offset++])throw new Exception("lost sample");
   if(f==files[0]&&(offset>edge*ch||offset<(edge-gap)*ch))throw new Exception("boundary "+offset+" "+edge*ch);
  }
  if(offset!=src.Length)throw new Exception("length");
  cnt++;
 }
 static void Main(){
  foreach(int hz in new[]{44100,48000})foreach(int ch in new[]{1,2})foreach(int latency in new[]{-4,0,8,135})foreach(bool same in new[]{true,false}){
   int edge=hz*2+137;
   short[] signal=new short[4*hz*ch];
   for(int i=0;i<signal.Length;i++)signal[i]=i<edge*ch?(short)765:(short)-7;
   Check(signal,hz,ch,edge,latency,same,0);
  }
  Console.WriteLine("Exact PCM and exact gapless boundary: "+cnt);
 }
}
