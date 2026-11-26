using System;
using System.IO;
using Microsoft.Win32;

public static class StartupRegistration {
 const string KeyPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string ValueName="ScreenStudio";
 public static string Command(string executable){
  if(String.IsNullOrWhiteSpace(executable)||!Path.IsPathRooted(executable)||executable.IndexOf('"')>=0)throw new ArgumentException("启动程序路径无效");
  string command="\""+executable+"\" --autostart";
  if(command.Length>260)throw new ArgumentException("程序路径过长，请将 App 移到较短的目录后再启用开机启动");
  return command;
 }
 public static string Read(){using(var key=Registry.CurrentUser.OpenSubKey(KeyPath))return key==null?"":key.GetValue(ValueName,"") as string??"";}
 public static bool Enabled {get{return !String.IsNullOrEmpty(Read());}}
 public static void Set(bool enabled,string executable){
  string command=enabled?Command(executable):null;
  if(enabled&&!File.Exists(executable))throw new FileNotFoundException("找不到启动程序",executable);
  using(var key=Registry.CurrentUser.CreateSubKey(KeyPath)){
   if(key==null)throw new Exception("无法修改当前用户的启动项");
   if(enabled)key.SetValue(ValueName,command,RegistryValueKind.String);else key.DeleteValue(ValueName,false);
  }
  if(enabled?Read()!=command:Enabled)throw new Exception("启动项验证失败");
 }
}
