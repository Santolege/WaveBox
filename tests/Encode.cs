using System;
using System.IO;
using System.Linq;
class EncodeTest {
 static void Main(){
  string temp;
  using(var tool=new BundledFFmpeg()){
   temp=EncoderQueue.Encoder=tool.FileName;
   Run();
  }
  if(File.Exists(temp)||Directory.Exists(Path.GetDirectoryName(temp)))throw new Exception("Cleanup failed");
  Console.WriteLine("Temporary FFmpeg removed");
 }
 static void Run(){
 var dir=Directory.CreateDirectory(Path.Combine("build",Guid.NewGuid().ToString())).FullName;
 Console.WriteLine(dir);
 var dest=Directory.CreateDirectory(Path.Combine(dir,"MP3")).FullName;
 File.WriteAllText(Path.Combine(dest,"Песня (1).mp3"),"existing");
 for(int run=0;run<3;run++){
  if(run==2)EncoderQueue.Encoder=Path.Combine(dir,"missing.exe");
  var q=new EncoderQueue(Console.WriteLine);
  using(var p=new Parts(dir,48000,2,new string[0],true,2.5)){
   p.saved=q.Add;
   var pcm=Enumerable.Repeat((short)170,960).ToArray();
   for(int i=0;i<240;i++)p.Push(pcm,pcm.Length,"Песня",i==110,10000+i*10);
  }
  q.End();q.Finished.Wait();
  if(q.waiting!=0||q.ok!=(run==2?0:2)||Directory.GetFiles(dir,"*.wav").Length!=(run==2?2:0))throw new Exception("Wrong counts");
 }
 if(File.ReadAllText(Path.Combine(dest,"Песня (1).mp3"))!="existing"||Directory.GetFiles(dest).Length!=5)throw new Exception("collision");
 Console.WriteLine("OK");
 }
}

