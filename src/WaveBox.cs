using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.Control;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

class TrackClock{
 long previous=-1,stamp=-1,duration,blocked;
 public void Reset(){previous=stamp=-1;duration=blocked=0;}
 public bool Next(long raw,long end,long update,long now,bool same){
  if(update<=0||raw<0||now-update>86400000)return false;
  long elapsed=Math.Max(0,now-update);
  long pos=raw+elapsed;
  if(end>0)pos=Math.Min(pos,end);
  bool changed=duration>0&&end>0&&Math.Abs(duration-end)>300;
  bool restart=stamp>=0&&update>stamp&&pos<3000&&previous-pos>2500;
  bool next=same&&now>=blocked&&(restart||(changed&&pos<4000&&previous>2500));
  if(next||!same)blocked=now+1800;
  if(end>0)duration=end;
  previous=pos;stamp=update;
  return next;
 }
}
class WaveBox:Form{
 GlobalSystemMediaTransportControlsSessionManager manager;
 Session session;
 ComboBox source=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
 Button start,stop,next,refresh,folderBtn,namesBtn;
 Label path,metadata,status;
 CheckBox pauses=new CheckBox{Text="Делить по тишине от",Checked=true};
 NumericUpDown gap=new NumericUpDown{DecimalPlaces=1,Minimum=0.5m,Maximum=30,Value=2.5m,Increment=0.5m};
 ListBox list=new ListBox{HorizontalScrollbar=true,IntegralHeight=false};
 ProgressBar level=new ProgressBar{Maximum=32768};
 string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),"WaveBox");
 string[] names=new string[0];
 volatile string title="";
 readonly object sync=new object();
 long boundary;
 BufferedAudio pending;
 EncoderQueue enc;
 Label progress;
 TrackClock clock=new TrackClock();int split;bool reading,closing;
 Loopback loop;Parts parts;Stopwatch watch=new Stopwatch();
 Timer timer=new Timer{Interval=105};
 Label LabelAt(string text,int x,int y,int w,int h,float sz=10,bool bold=false){
  Label l=new Label{Text=text,Font=new Font("Segoe UI",sz,bold?FontStyle.Bold:FontStyle.Regular),AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
  Put(l,x,y,w,h);return l;
 }
 void Put(Control c,int x,int y,int w,int h){c.SetBounds(x,y,w,h);Controls.Add(c);}
 Button Btn(string text,int x,int y,int w,Action act,bool dark=false){
  Button b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=dark?Color.FromArgb(14,109,102):Color.White,ForeColor=dark?Color.White:ForeColor,Cursor=Cursors.Hand};
  b.FlatAppearance.BorderSize=0;b.Click+=delegate{try{act();}catch(Exception e){MessageBox.Show(e.Message);}};
  Put(b,x,y,w,38);return b;
 }
 public WaveBox(){
  Text="WaveBox 1.8  •  Запись в MP3";Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(241,245,247);ForeColor=Color.FromArgb(23,45,57);
  FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;ClientSize=new Size(814,620);StartPosition=FormStartPosition.CenterScreen;
  LabelAt("WaveBox  1.8",22,12,240,44,21,true);LabelAt("MP3   /   320 кбит/с",428,17,196,36,11,true);
  Btn("О программе",630,16,160,()=>{using(var about=new AboutBox())about.ShowDialog(this);});
  LabelAt("Записывается весь звук основного выхода Windows. Выбор приложения задаёт только названия.",24,60,770,33);
  LabelAt("Источник названий",24,103,173,32,10,true);Put(source,200,105,444,31);
  refresh=Btn("Обновить",655,100,135,()=>RefreshSources());
  metadata=LabelAt("",24,143,762,30);
  Put(pauses,24,182,182,31);Put(gap,210,183,68,30);LabelAt("сек.",286,181,60,30);
  namesBtn=Btn("Список названий TXT",366,177,212,Names);
  folderBtn=Btn("Папка записи",590,177,200,Choose);
  path=LabelAt(Path.Combine(folder,"MP3"),24,220,764,30);
  start=Btn("●  Записать",24,267,184,Begin,true);stop=Btn("Остановить",218,267,163,Stop);next=Btn("Новый трек",391,267,177,()=>System.Threading.Interlocked.Exchange(ref split,1));
  Btn("Открыть MP3",578,267,212,()=>{Directory.CreateDirectory(path.Text);Process.Start(path.Text);});
  Put(level,24,319,766,10);
  status=LabelAt("Нажмите «Записать», затем запустите свой плейлист.",24,338,765,37,10,true);
  progress=LabelAt("Сохранённые файлы",24,382,752,31,11,true);Put(list,24,421,766,143);
  LabelAt("После проверки MP3 программа удаляет временный WAV. При ошибке WAV остаётся в папке записи.",24,571,766,41,9);
  source.SelectedIndexChanged+=delegate{title="";clock.Reset();session=null;};
  source.Items.Add("Активный проигрыватель Windows");source.SelectedIndex=0;
  timer.Tick+=delegate{if(enc!=null)Totals();if(parts!=null){level.Value=parts.peak;status.Text=watch.Elapsed.ToString(@"hh\:mm\:ss")+"   •   "+(parts.active==""?"Ожидание звука или названия":parts.active);}ReadTitle();};
  Shown+=delegate{RefreshSources();timer.Start();};
  FormClosing+=(s,e)=>{if(loop!=null){closing=true;e.Cancel=true;Stop();}else timer.Stop();};Mode(false);
 }
 void Mode(bool run){
  start.Enabled=pauses.Enabled=gap.Enabled=source.Enabled=folderBtn.Enabled=namesBtn.Enabled=refresh.Enabled=!run;
  stop.Enabled=next.Enabled=run;
 }
 class Entry{
  public Session s;public string label;
  public override string ToString(){return label;}
 }
 async void RefreshSources(){
  refresh.Enabled=false;
  try{
   manager=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
   if(IsDisposed||loop!=null)return;
   source.Items.Clear();source.Items.Add("Активный проигрыватель Windows");source.Items.Add("Без метаданных • только паузы и ручное деление");source.SelectedIndex=0;
   foreach(Session s in manager.GetSessions()){
    string name=s.SourceAppUserModelId;
    try{name+="  ·  "+(await s.TryGetMediaPropertiesAsync()).Title;}catch{}
    if(IsDisposed||loop!=null)return;
    source.Items.Add(new Entry{s=s,label=name});
   }
  }catch{metadata.Text="Нет доступа к медиасеансам. Доступно деление по тишине.";}
  finally{if(!IsDisposed&&loop==null)refresh.Enabled=true;}
 }
 async void ReadTitle(){
  if(reading||manager==null)return;reading=true;
  try{
   int id=source.SelectedIndex;
   var selected=source.SelectedItem as Entry;
   Session s=selected!=null?selected.s:id==0?manager.GetCurrentSession():null;
   if(s==null){metadata.Text="Нет названия. Можно загрузить TXT или использовать нумерацию.";if(loop==null)title="";return;}
   var info=await s.TryGetMediaPropertiesAsync();if(IsDisposed||id!=source.SelectedIndex)return;
   string text=(info.Title??"").Trim();
   bool playing=s.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
   metadata.Text=(playing?"Сейчас играет: ":"Пауза: ")+text;
   if(!playing){if(loop==null)title="";return;}
   var t=s.GetTimelineProperties();
   bool rewind=clock.Next((long)t.Position.TotalMilliseconds,(long)t.EndTime.TotalMilliseconds,t.LastUpdatedTime.UtcTicks/10000,DateTime.UtcNow.Ticks/10000,loop!=null&&title==text&&text.Length>0);
   lock(sync){
    if(loop!=null&&(rewind||(text.Length>0&&title.Length>0&&text!=title)))
      boundary=t.LastUpdatedTime.UtcTicks-t.Position.Ticks;
    session=s;
    if(text.Length>0||loop==null)title=text;
   }
  }catch{if(!IsDisposed)metadata.Text="Источник названий недоступен. Проверьте выбранный проигрыватель.";}
  finally{reading=false;}
 }
 void Names(){
  if(names.Length>0){names=new string[0];namesBtn.Text="Список названий TXT";return;}
  using(var d=new OpenFileDialog{Filter="Список UTF-8|*.txt",Title="По одному названию на строку в порядке воспроизведения"}){
   if(d.ShowDialog()!=DialogResult.OK)return;names=File.ReadAllLines(d.FileName).Select(s=>s.Trim()).Where(s=>s.Length>0).ToArray();
   if(names.Length>0)namesBtn.Text="Убрать TXT ("+names.Length+")";
  }
 }
 void Totals(){progress.Text="Готово MP3: "+enc.ok+"      В обработке: "+enc.waiting+"      Ошибок: "+enc.errors;}
 void Choose(){using(var d=new FolderBrowserDialog()){if(d.ShowDialog()==DialogResult.OK){folder=d.SelectedPath;path.Text=Path.Combine(folder,"MP3");}}}
 void Stop(){if(loop!=null){loop.stop=true;stop.Enabled=next.Enabled=false;}}
 async void Begin(){
  if(loop!=null)return;
  try{
   if(!File.Exists(EncoderQueue.Encoder))throw new IOException("Встроенный FFmpeg недоступен. Перезапустите WaveBox.");
   Directory.CreateDirectory(Path.Combine(folder,"MP3"));list.Items.Clear();Mode(true);watch.Restart();split=0;clock.Reset();
   enc=new EncoderQueue(msg=>BeginInvoke(new Action(()=>{list.Items.Add(msg);list.TopIndex=list.Items.Count-1;})));
   bool useGaps=pauses.Checked;double seconds=(double)gap.Value;var input=loop=new Loopback();
   boundary=0;pending=null;
   input.ready=(rate,ch)=>{parts=new Parts(folder,rate,ch,names,useGaps,seconds);pending=new BufferedAudio(parts);parts.saved=enc.Add;};
   input.audio=(samples,n,time)=>{
    long mark;string name;
    lock(sync){mark=boundary;boundary=0;name=title;}
    pending.Add(samples,n,time,name,mark,System.Threading.Interlocked.Exchange(ref split,0)!=0);
   };
   Exception failed=null;
   try{await Task.Run(()=>{try{input.Run(false);}finally{if(pending!=null)pending.Dispose();}});}
   catch(Exception ex){failed=ex;}
   {
    parts=null;stop.Enabled=next.Enabled=false;level.Value=0;
    status.Text="Завершаю обработку и проверку MP3…";
    enc.End();await enc.Finished;Totals();
   }
   if(failed!=null)throw failed;
   status.Text=enc.errors==0?"Запись завершена. MP3 готовы.":"Проверьте сообщения в списке. При ошибке WAV сохранён.";
  }catch(Exception ex){status.Text="Запись остановлена.";MessageBox.Show(ex.Message,"WaveBox");}
  finally{loop=null;parts=null;level.Value=0;watch.Stop();Mode(false);if(closing)Close();}
 }
 [STAThread]static void Main(){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  try{
   using(var ffmpeg=new BundledFFmpeg()){
    EncoderQueue.Encoder=ffmpeg.FileName;
    Application.Run(new WaveBox());
   }
  }catch(Exception ex){MessageBox.Show(ex.Message,"WaveBox",MessageBoxButtons.OK,MessageBoxIcon.Error);}
 }
}



