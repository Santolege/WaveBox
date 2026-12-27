using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;
[assembly: AssemblyTitle("WaveBox")]
[assembly: AssemblyProduct("WaveBox")]
[assembly: AssemblyDescription("Запись системного звука и автоматическое разделение треков")]
[assembly: AssemblyVersion("1.8.0.0")]
[assembly: AssemblyFileVersion("1.8.0.0")]
[assembly: AssemblyCompany("Santolege")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Santolege")]

sealed class AboutBox:Form {
 static readonly Color ink=Color.FromArgb(23,45,57),green=Color.FromArgb(14,109,102);
 static void Line(Control parent,string value,int x,int y,int width,int height,bool bold=false,float size=10){
  parent.Controls.Add(new Label{Bounds=new Rectangle(x,y,width,height),Text=value,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false});
 }
 static void Link(Control parent,string text,string url,int x,int y,int width){
  var l=new LinkLabel{Bounds=new Rectangle(x,y,width,30),Text=text,LinkColor=green,ActiveLinkColor=ink,TextAlign=ContentAlignment.MiddleLeft,AccessibleDescription=url};
  l.LinkClicked+=delegate{try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{MessageBox.Show("Откройте ссылку в браузере\n"+url,"WaveBox");}};
  parent.Controls.Add(l);
 }
 public AboutBox(){
  Text="О программе • WaveBox";Font=new Font("Segoe UI",10);ForeColor=ink;BackColor=Color.FromArgb(241,245,247);
  FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;ShowInTaskbar=false;StartPosition=FormStartPosition.CenterParent;
  ClientSize=new Size(630,486);
  Line(this,"WaveBox",22,9,226,52,true,22);
  Line(this,"Версия 1.8   /   Windows x64",358,16,250,38,true,11);
  var tabs=new TabControl{Bounds=new Rectangle(20,74,590,340),Padding=new Point(16,6)};
  var info=new TabPage("О программе"){BackColor=Color.White};
  var license=new TabPage("Лицензия"){BackColor=Color.White};
  var tools=new TabPage("Компоненты"){BackColor=Color.White};
  tabs.TabPages.AddRange(new[]{info,license,tools});Controls.Add(tabs);
  Line(info,"Запись системного звука",20,10,545,33,true,12);
  Line(info,"WaveBox разделяет запись по названиям, позиции воспроизведения и паузам. После проверки MP3 программа удаляет временный WAV.",20,44,540,60);
  Line(info,"Авторы",20,112,530,30,true,11);
  Line(info,"Santolege — идея и тестирование.\nКод создан с помощью OpenAI Codex.",20,144,540,54);
  Link(info,"Репозиторий GitHub ↗","https://github.com/Santolege/WaveBox",20,208,207);
  Link(info,"Релизы ↗","https://github.com/Santolege/WaveBox/releases",240,208,106);
  Link(info,"Сообщить об ошибке ↗","https://github.com/Santolege/WaveBox/issues",353,208,218);
  Line(info,"Запись и преобразование звука выполняются на компьютере.",20,252,540,36);
  Line(license,"WaveBox   /   MIT License",20,8,535,32,true,12);
  using(var r=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("LICENSE"))){
   license.Controls.Add(new TextBox{Text=r.ReadToEnd().Replace("\r\n","\n").Replace("\n","\r\n"),ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Bounds=new Rectangle(20,46,540,205),BackColor=Color.White,ForeColor=ink,BorderStyle=BorderStyle.None});
  }
  Link(license,"Открыть LICENSE на GitHub ↗","https://github.com/Santolege/WaveBox/blob/main/LICENSE",20,258,530);
  Line(tools,"FFmpeg   /   преобразование и проверка MP3",20,9,545,35,true,11);
  Line(tools,"FFmpeg встроен в WaveBox. Установка не требуется.",20,45,540,29);
  Line(tools,"В комплекте FFmpeg 9.1 Essentials от Gyan.dev (GNU GPL v3). FFmpeg запускается отдельно от WaveBox.",20,75,540,56);
  Link(tools,"Исходники FFmpeg ↗","https://github.com/FFmpeg/FFmpeg/commit/74e4393595cf2b5857f0da925c4e0dd74ea306e5",20,130,196);
  Link(tools,"Лицензии FFmpeg ↗","https://ffmpeg.org/legal.html",230,130,193);
  var notices=new Button{Text="GPL и сборка",Bounds=new Rectangle(420,128,144,34)};
  notices.Click+=delegate{
   using(var form=new Form{Text="FFmpeg 9.1 • GNU GPL v3",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(685,480)}){
    var text=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Font=new Font("Consolas",10)};
    foreach(var item in new[]{"FFmpeg-LICENSE.txt","FFmpeg-BUILD.txt"}){
     using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(item)))
      text.AppendText(reader.ReadToEnd().Replace("\r\n","\n").Replace("\n","\r\n")+"\r\n");
    }
    text.Select(0,0);form.Controls.Add(text);form.ShowDialog(this);
   }
  };
  tools.Controls.Add(notices);
  Line(tools,"LAME   /   кодирование MP3",20,172,540,34,true,11);
  Line(tools,"Проект LAME. Кодировщик libmp3lame используется через FFmpeg.",20,208,540,38);
  Link(tools,"Сайт LAME и сведения о лицензии LGPL ↗","https://lame.sourceforge.io/",20,251,536);
  var close=new Button{Text="Закрыть",Bounds=new Rectangle(470,430,140,38),FlatStyle=FlatStyle.Flat,BackColor=green,ForeColor=Color.White,DialogResult=DialogResult.OK};
  close.FlatAppearance.BorderSize=0;Controls.Add(close);CancelButton=AcceptButton=close;
 }
}
