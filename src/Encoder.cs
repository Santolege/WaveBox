using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.Threading;

class EncoderQueue{
 readonly BlockingCollection<string> files=new BlockingCollection<string>();
 public readonly Task Finished;
 public int waiting,ok,errors;
 readonly Action<string> notify;
 public static string Encoder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Convertilla","ffmpeg.exe");
 public EncoderQueue(Action<string> callback){notify=callback;Finished=Task.Run((Action)ProcessAll);}
 public void Add(string file){Interlocked.Increment(ref waiting);files.Add(file);}
 public void End(){files.CompleteAdding();}
 void ProcessAll(){
  foreach(var file in files.GetConsumingEnumerable()){
   string msg;
   try{
    string dest=ConvertFile(file);Interlocked.Increment(ref ok);
    msg=Path.GetFileName(dest);
    try{File.Delete(file);}catch(Exception ex){msg+="   •   WAV остался: "+ex.Message;Interlocked.Increment(ref errors);}
   }catch(Exception ex){
    Interlocked.Increment(ref errors);
    msg="WAV сохранён   •   "+Path.GetFileName(file)+"   •   "+ex.Message;
   }
   Interlocked.Decrement(ref waiting);notify(msg);
  }
 }
 static string Invoke(string args,out long bytes){
  bytes=0;
  var info=new ProcessStartInfo(Encoder,"-nostdin -hide_banner -nostats -xerror -n "+args){
    UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
  };
  using(var proc=Process.Start(info)){
   var log=proc.StandardError.ReadToEndAsync();
   byte[] data=new byte[65536];int n;
   while((n=proc.StandardOutput.BaseStream.Read(data,0,data.Length))>0)bytes+=n;
   proc.WaitForExit();string result=log.GetAwaiter().GetResult();
   if(proc.ExitCode!=0)throw new IOException("Ошибка FFmpeg ("+proc.ExitCode+"). Проверьте свободное место и права на папку.");
   return result;
  }
 }
 static string ConvertFile(string file){
  if(!File.Exists(Encoder))throw new IOException("FFmpeg из Convertilla не найден.");
  string dir=Path.Combine(Path.GetDirectoryName(file),"MP3");Directory.CreateDirectory(dir);
  string dst=Path.Combine(dir,Path.GetFileNameWithoutExtension(file)+".mp3");
  string temp=Path.Combine(dir,Guid.NewGuid()+".part.mp3");
  if(File.Exists(dst))throw new IOException("Имя MP3 занято.");
  using(var src=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
   byte[] header=new byte[44];
   if(src.Read(header,0,44)!=44||src.Length<=44||src.Length!=44L+BitConverter.ToInt32(header,40))throw new IOException("Неполная запись WAV.");
   int ch=BitConverter.ToInt16(header,22),rate=BitConverter.ToInt32(header,24);
   int hz=rate==44100||rate==32000?rate:48000;
   long frames=(src.Length-44)/(ch*2);
   try{
    long decoded;
    Invoke("-loglevel error -i \""+file+"\" -map 0:a:0 -c:a libmp3lame -b:a 320k -compression_level 0 -ar "+hz+" -write_xing 1 \""+temp+"\"",out decoded);
    string log=Invoke("-i \""+temp+"\" -map 0:a:0 -f s16le pipe:1",out decoded);
    if(!Regex.IsMatch(log,"Audio: mp3.*"+hz+" Hz, "+(ch==1?"mono":"stereo")+".*320 kb/s")||decoded==0||
       Math.Abs(decoded/(ch*2)-frames*(double)hz/rate)>(rate==hz?0:2))
     throw new IOException("Не совпали параметры или длительность MP3.");
    using(var flush=File.Open(temp,FileMode.Open,FileAccess.ReadWrite,FileShare.None))flush.Flush(true);
    File.Move(temp,dst);
    return dst;
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
 }
}
