using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PulseExplorer
{
    public static class ShellIntegration
    {
        const string ClassesPath=@"Software\Classes";
        const string DirectoryPath=@"Software\Classes\Directory";
        const string ShellPath=@"Software\Classes\Directory\shell";
        const string Verb="ELIX.PulseExplorer.Open";
        const string OwnerName="ELIX.PulseExplorer.Owner";
        const string OwnerValue="ELIX.PulseExplorer.DirectoryVerb.v1.{4263D2BD-43E5-45B4-B755-955A592D565E}";
        const string Label="Открыть в Pulse Explorer";
        const string MutexName=@"Local\ELIX.PulseExplorer.DirectoryAssociation";
        const string Version="PULSE-EXPLORER-DIRECTORY-2";
        static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);

        sealed class State
        {
            public readonly bool Exists;
            public readonly RegistryValueKind Kind;
            public readonly string Value;
            public State(bool exists,RegistryValueKind kind,string value)
            {Exists=exists;Kind=kind;Value=value;}
        }
        sealed class Saved
        {
            public readonly State Previous;
            public readonly string Command;
            public readonly bool DirectoryExisted,ShellExisted;
            public Saved(State previous,string command,bool directoryExisted,bool shellExisted)
            {Previous=previous;Command=command;DirectoryExisted=directoryExisted;ShellExisted=shellExisted;}
        }

        [DllImport("shell32.dll")]
        static extern void SHChangeNotify(uint eventId,uint flags,IntPtr first,IntPtr second);
        static void Notify()
        {
            try{SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);}catch(EntryPointNotFoundException){}
        }

        static string InstallDirectory()
        {
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolderOption.DoNotVerify);
            if(String.IsNullOrWhiteSpace(local))throw new IOException("Не найден локальный каталог Windows.");
            return Path.Combine(local,"PulseExplorer");
        }
        static string SettingsDirectory(){return Path.Combine(InstallDirectory(),"ShellIntegration");}
        static string BackupPath{get{return Path.Combine(SettingsDirectory(),"previous-default.dat");}}
        public static string RecoveryPath{get{return Path.Combine(SettingsDirectory(),"Restore-folder-opening.cmd");}}
        static string ExpectedCommand()
        {
            string exe=Path.Combine(InstallDirectory(),"PulseExplorer.exe");
            if(exe.IndexOf('"')>=0)throw new IOException("Недопустимый путь к программе.");
            // Appending \. inside the quote ensures a root C:\ cannot escape
            // the closing quote in Windows argument parsing.
            return "\""+Path.GetFullPath(exe)+"\" --open-folder \"%1\\.\"";
        }
        static void VerifyInstalled()
        {
            string installed=Path.GetFullPath(Path.Combine(InstallDirectory(),"PulseExplorer.exe"));
            if(!String.Equals(Path.GetFullPath(Application.ExecutablePath),installed,StringComparison.OrdinalIgnoreCase)||!File.Exists(installed))
                throw new IOException("Сначала установите Pulse Explorer через установочный BAT, затем включите открытие папок по умолчанию.");
        }

        static bool HasValue(RegistryKey key,string name)
        {
            if(key==null)return false;
            foreach(string item in key.GetValueNames())if(String.Equals(item,name,StringComparison.OrdinalIgnoreCase))return true;
            return false;
        }
        static State ReadDefault(RegistryKey key)
        {
            if(!HasValue(key,""))return new State(false,RegistryValueKind.Unknown,null);
            RegistryValueKind kind=key.GetValueKind("");
            if(kind!=RegistryValueKind.String&&kind!=RegistryValueKind.ExpandString)
                throw new IOException("Необычный тип существующей настройки Windows. Для безопасности изменение отклонено.");
            string value=key.GetValue("",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
            if(value==null)throw new IOException("Не удалось прочитать прежний способ открытия папок.");
            return new State(true,kind,value);
        }
        static bool NamesOurVerb(State state)
        {return state.Exists&&String.Equals(state.Value,Verb,StringComparison.OrdinalIgnoreCase);}
        static bool OurDefault(State state)
        {return state.Kind==RegistryValueKind.String&&NamesOurVerb(state);}
        static bool EqualState(State a,State b)
        {
            return a.Exists==b.Exists&&(!a.Exists||(a.Kind==b.Kind&&String.Equals(a.Value,b.Value,StringComparison.Ordinal)));
        }
        static void Restore(RegistryKey key,State state)
        {
            if(state.Exists)key.SetValue("",state.Value,state.Kind);else key.DeleteValue("",false);
        }
        static bool ExactString(RegistryKey key,string name,string expected)
        {
            return HasValue(key,name)&&key.GetValueKind(name)==RegistryValueKind.String&&
                String.Equals(key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string,expected,StringComparison.Ordinal);
        }
        static bool Owned(RegistryKey key){return ExactString(key,OwnerName,OwnerValue);}
        static bool Registered(RegistryKey key,string command)
        {
            if(!Owned(key)||!ExactString(key,"",Label)||key.ValueCount!=2||key.SubKeyCount!=1)return false;
            using(var child=key.OpenSubKey("command",false))
                return ExactString(child,"",command)&&child.ValueCount==1&&child.SubKeyCount==0;
        }
        static bool Empty(RegistryKey key)
        {return key!=null&&key.ValueCount==0&&key.SubKeyCount==0;}
        static void RemoveExact(RegistryKey key,string name,string value)
        {if(ExactString(key,name,value))key.DeleteValue(name,false);}
        // Leaves any foreign or modified data in place, even within our
        // uniquely named verb; only our exact values are removed.
        static void CleanOwned(RegistryKey shell,string command,bool allowCreatedEmpty)
        {
            bool removeVerb=false;
            using(var key=shell.OpenSubKey(Verb,true))
            {
                if(key==null)return;
                if(Owned(key))
                {
                    bool removeCommand=false;
                    using(var child=key.OpenSubKey("command",true))
                    {
                        if(child!=null)
                        {
                            RemoveExact(child,"",command);
                            removeCommand=Empty(child);
                        }
                    }
                    if(removeCommand)key.DeleteSubKey("command",false);
                    RemoveExact(key,"",Label);
                    RemoveExact(key,OwnerName,OwnerValue);
                    removeVerb=Empty(key);
                }
                else if(allowCreatedEmpty)removeVerb=Empty(key);
            }
            if(removeVerb)shell.DeleteSubKey(Verb,false);
        }

        // Remove only empty keys that were absent before our registration.
        // Never remove Software\Classes or any pre-existing Directory key.
        static void RemoveCreatedEmpty(Saved saved)
        {
            if(saved.ShellExisted)return;
            bool removeDirectory=false;
            using(var directory=Registry.CurrentUser.OpenSubKey(DirectoryPath,true))
            {
                if(directory==null)return;
                bool removeShell;
                using(var shell=directory.OpenSubKey("shell",false))removeShell=Empty(shell);
                if(removeShell)directory.DeleteSubKey("shell",false);
                removeDirectory=!saved.DirectoryExisted&&Empty(directory);
            }
            if(removeDirectory)
                using(var classes=Registry.CurrentUser.OpenSubKey(ClassesPath,true))
                {
                    if(classes==null)return;
                    bool empty;
                    using(var directory=classes.OpenSubKey("Directory",false))empty=Empty(directory);
                    if(empty)classes.DeleteSubKey("Directory",false);
                }
        }

        // Encode UTF-16 code units exactly, including empty and non-ASCII
        // registry strings; no environment expansion or text escaping.
        static string Encode(string value)
        {
            if(value==null)return "";
            var bytes=new byte[value.Length*2];
            for(int i=0;i<value.Length;i++){bytes[i*2]=(byte)value[i];bytes[i*2+1]=(byte)(value[i]>>8);}
            return Convert.ToBase64String(bytes);
        }
        static string Decode(string value)
        {
            byte[] bytes=Convert.FromBase64String(value);
            if(bytes.Length%2!=0)throw new IOException("Повреждён файл восстановления.");
            var chars=new char[bytes.Length/2];
            for(int i=0;i<chars.Length;i++)chars[i]=(char)(bytes[i*2]|(bytes[i*2+1]<<8));
            return new String(chars);
        }
        static string Digest(string payload)
        {
            using(var hash=SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(Utf8.GetBytes(payload)));
        }
        static byte[] Serialize(Saved saved)
        {
            if(saved.Previous.Exists&&saved.Previous.Value.Length>500000)throw new IOException("Прежняя настройка слишком велика для безопасного восстановления.");
            string payload=Version+"\n"+(saved.Previous.Exists?((int)saved.Previous.Kind).ToString(CultureInfo.InvariantCulture):"absent")+
                "\n"+Encode(saved.Previous.Value)+"\n"+Encode(saved.Command)+"\n"+
                (saved.DirectoryExisted?"1":"0")+(saved.ShellExisted?"1":"0");
            return Utf8.GetBytes(payload+"\n"+Digest(payload)+"\n");
        }
        static Saved Deserialize(byte[] bytes)
        {
            if(bytes.Length>3000000)throw new IOException("Повреждён файл восстановления.");
            string[] lines=Utf8.GetString(bytes).Split('\n');
            if(lines.Length!=7||lines[0]!=Version||lines[6]!="")throw new IOException("Повреждён файл восстановления.");
            string payload=String.Join("\n",lines,0,5);
            if(!String.Equals(Digest(payload),lines[5],StringComparison.Ordinal))throw new IOException("Контрольная сумма восстановления не совпадает.");
            State state;
            if(lines[1]=="absent")
            {
                if(lines[2]!="")throw new IOException("Повреждён файл восстановления.");
                state=new State(false,RegistryValueKind.Unknown,null);
            }
            else
            {
                int kind;
                if(!Int32.TryParse(lines[1],NumberStyles.None,CultureInfo.InvariantCulture,out kind)||
                    (kind!=(int)RegistryValueKind.String&&kind!=(int)RegistryValueKind.ExpandString))throw new IOException("Неподдерживаемый тип прежней настройки.");
                state=new State(true,(RegistryValueKind)kind,Decode(lines[2]));
            }
            string command=Decode(lines[3]);
            if(String.IsNullOrWhiteSpace(command)||NamesOurVerb(state))throw new IOException("Повреждён файл восстановления.");
            string flags=lines[4];
            if(flags!="00"&&flags!="10"&&flags!="11")throw new IOException("Повреждён файл восстановления.");
            if(state.Exists&&flags!="11")throw new IOException("Повреждён файл восстановления.");
            return new Saved(state,command,flags[0]=='1',flags[1]=='1');
        }
        static Saved ReadBackup()
        {
            try
            {
                using(var file=new FileStream(BackupPath,FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    if(file.Length>3000000)throw new IOException("Файл восстановления слишком велик.");
                    var bytes=new byte[(int)file.Length];
                    int offset=0;
                    while(offset<bytes.Length){int n=file.Read(bytes,offset,bytes.Length-offset);if(n==0)throw new IOException("Повреждён файл восстановления.");offset+=n;}
                    return Deserialize(bytes);
                }
            }
            catch(FileNotFoundException ex){throw new IOException("Нет резервной копии прежней настройки; изменение отклонено. Используйте сохранённый файл восстановления.",ex);}
            catch(FormatException ex){throw new IOException("Повреждён файл восстановления.",ex);}
            catch(DecoderFallbackException ex){throw new IOException("Повреждён файл восстановления.",ex);}
        }
        static void AtomicWrite(string path,byte[] bytes)
        {
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){file.Write(bytes,0,bytes.Length);file.Flush(true);}
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }
            finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }

        static string RecoveryScript(Saved saved)
        {
            // Self-contained conditional recovery: HKCU only, no application
            // binary or data file needed. Previous REG_SZ/REG_EXPAND_SZ restored
            // exactly; foreign replacement of the default is never reverted.
            string previousKind=saved.Previous.Exists?((int)saved.Previous.Kind).ToString(CultureInfo.InvariantCulture):"0";
            return @"$ErrorActionPreference='Stop'
function Decode([string]$s) {
  $b=[Convert]::FromBase64String($s)
  $c=New-Object char[] ($b.Length/2)
  for($i=0;$i -lt $c.Length;$i++){ $c[$i]=[char]([int]$b[$i*2] -bor ([int]$b[$i*2+1] -shl 8)) }
  return (-join $c)
}
function Exact($k,[string]$name,[string]$value) {
  return ($null -ne $k -and $k.GetValueNames() -contains $name -and $k.GetValueKind($name) -eq [Microsoft.Win32.RegistryValueKind]::String -and
    [string]$k.GetValue($name,$null,[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames) -ceq $value)
}
function IsEmpty($k){ return ($null -ne $k -and $k.ValueCount -eq 0 -and $k.SubKeyCount -eq 0) }
$mutex=New-Object System.Threading.Mutex($false,'"+MutexName+@"')
$locked=$false
try {
  try{$locked=$mutex.WaitOne(3000)}catch [System.Threading.AbandonedMutexException]{$locked=$true}
  if(!$locked){throw 'Another Pulse Explorer association change is in progress.'}
  $path='"+ShellPath+@"'
  $verb='"+Verb+@"'
  $owner='"+OwnerName+@"'
  $marker='"+OwnerValue+@"'
  [string]$label=Decode '"+Encode(Label)+@"'
  [string]$command=Decode '"+Encode(saved.Command)+@"'
  $previousKind="+previousKind+@"
  [string]$previous=Decode '"+Encode(saved.Previous.Value)+@"'
  $directoryExisted=$"+(saved.DirectoryExisted?"true":"false")+@"
  $shellExisted=$"+(saved.ShellExisted?"true":"false")+@"
  $touched=$false
  $shell=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($path,$true)
  if($null -ne $shell){
    try{
      if($shell.GetValueNames() -contains '' -and $shell.GetValueKind('') -eq [Microsoft.Win32.RegistryValueKind]::String -and
         [string]$shell.GetValue('',$null,[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames) -eq $verb){
        $touched=$true
        if($previousKind -eq 0){$shell.DeleteValue('',$false)}
        else{$shell.SetValue('',$previous,[Microsoft.Win32.RegistryValueKind]$previousKind)}
      }
      $key=$shell.OpenSubKey($verb,$true)
      $remove=$false
      if($null -ne $key){
        try{
          if(Exact $key $owner $marker){
            $touched=$true
            $child=$key.OpenSubKey('command',$true)
            $removeChild=$false
            if($null -ne $child){
              try{if(Exact $child '' $command){$child.DeleteValue('',$false)}
                  $removeChild=IsEmpty $child}
              finally{$child.Dispose()}
            }
            if($removeChild){$key.DeleteSubKey('command',$false)}
            if(Exact $key '' $label){$key.DeleteValue('',$false)}
            if(Exact $key $owner $marker){$key.DeleteValue($owner,$false)}
            $remove=IsEmpty $key
          }
        }finally{$key.Dispose()}
        if($remove){$shell.DeleteSubKey($verb,$false)}
      }
    }finally{$shell.Dispose()}
  }
  if($touched -and !$shellExisted){
    $directory=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('"+DirectoryPath+@"',$true)
    $removeDirectory=$false
    if($null -ne $directory){
      try{
        $emptyShell=$directory.OpenSubKey('shell',$false)
        $removeShell=$false
        if($null -ne $emptyShell){try{$removeShell=IsEmpty $emptyShell}finally{$emptyShell.Dispose()}}
        if($removeShell){$directory.DeleteSubKey('shell',$false)}
        $removeDirectory=(!$directoryExisted -and (IsEmpty $directory))
      }finally{$directory.Dispose()}
    }
    if($removeDirectory){
      $classes=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('"+ClassesPath+@"',$true)
      if($null -ne $classes){
        try{
          $emptyDir=$classes.OpenSubKey('Directory',$false)
          $removeDir=$false
          if($null -ne $emptyDir){try{$removeDir=IsEmpty $emptyDir}finally{$emptyDir.Dispose()}}
          if($removeDir){$classes.DeleteSubKey('Directory',$false)}
        }finally{$classes.Dispose()}
      }
    }
  }
  try{
    Add-Type -TypeDefinition 'using System;using System.Runtime.InteropServices; public static class PulseShellRefresh{[DllImport(""shell32.dll"")]public static extern void SHChangeNotify(uint e,uint f,IntPtr i,IntPtr j);}'
    [PulseShellRefresh]::SHChangeNotify(0x08000000,0,[IntPtr]::Zero,[IntPtr]::Zero)
  }catch{}
  Write-Host 'Folder opening restored (or a newer setting left untouched).'
  exit 0
}catch{
  Write-Host ('Recovery failed: '+$_.Exception.Message)
  exit 1
}finally{
  if($locked){$mutex.ReleaseMutex()}
  $mutex.Dispose()
}
";
        }
        static byte[] RecoveryFile(Saved saved)
        {
            // A readable self-contained recovery CMD. The PowerShell script
            // is stored as plain comment lines, not as opaque encoded code.
            // Only registry text values use safe base64 literals.
            var script=new StringBuilder();
            script.Append("@echo off\r\nsetlocal EnableExtensions DisableDelayedExpansion\r\n");
            script.Append("rem Pulse Explorer: conditional restoration of HKCU Directory shell default only.\r\n");
            script.Append("rem The readable PowerShell below checks ownership and preserves any newer default.\r\n");
            script.Append("set \"PULSE_RECOVERY=%~f0\"\r\n");
            script.Append("\"%SystemRoot%\\System32\\WindowsPowerShell\\v1.0\\powershell.exe\" -NoProfile -NonInteractive -Command \"$s=[IO.File]::ReadAllText($env:PULSE_RECOVERY); $records=[regex]::Matches($s,'(?m)^::PS ([^\\r\\n]*)\\r?$'); if($records.Count -eq 0){exit 1}; $body=($records | ForEach-Object {$_.Groups[1].Value}) -join [Environment]::NewLine; & ([scriptblock]::Create($body))\"\r\n");
            script.Append("set \"PULSE_RESULT=%errorlevel%\"\r\n");
            script.Append("if not \"%PULSE_RESULT%\"==\"0\" echo Recovery was not completed. Existing settings were not blindly overwritten.\r\n");
            script.Append("pause\r\nexit /b %PULSE_RESULT%\r\n");
            foreach(string line in RecoveryScript(saved).Replace("\r\n","\n").Split('\n'))
                script.Append("::PS ").Append(line).Append("\r\n");
            return Encoding.ASCII.GetBytes(script.ToString());
        }
        static void SaveBackup(Saved saved)
        {
            Directory.CreateDirectory(SettingsDirectory());
            AtomicWrite(BackupPath,Serialize(saved));
            AtomicWrite(RecoveryPath,RecoveryFile(saved));
        }
        static void Locked(Action action)
        {
            using(var mutex=new Mutex(false,MutexName))
            {
                bool held=false;
                try
                {
                    try{held=mutex.WaitOne(3000);}catch(AbandonedMutexException){held=true;}
                    if(!held)throw new IOException("Другое окно меняет способ открытия папок. Повторите позже.");
                    action();
                }
                finally{if(held)mutex.ReleaseMutex();}
            }
        }

        public static bool IsEnabled()
        {
            using(var key=Registry.CurrentUser.OpenSubKey(ShellPath,false))
                return OurDefault(ReadDefault(key));
        }

        public static void Enable()
        {
            VerifyInstalled();
            string command=ExpectedCommand();
            Locked(delegate{
                State previous;
                bool existingOwned=false,directoryExisted,shellExisted;
                using(var directory=Registry.CurrentUser.OpenSubKey(DirectoryPath,false))directoryExisted=directory!=null;
                using(var initial=Registry.CurrentUser.OpenSubKey(ShellPath,false))
                {
                    shellExisted=initial!=null;
                    if(shellExisted)directoryExisted=true;
                    previous=ReadDefault(initial);
                    using(var verb=initial==null?null:initial.OpenSubKey(Verb,false))
                    {
                        if(verb!=null)
                        {
                            if(!Registered(verb,command))
                                throw new IOException("Уникальная команда Pulse Explorer уже занята или изменена. Восстановите прежний способ открытия, затем повторите.");
                            existingOwned=true;
                        }
                    }
                }
                if(NamesOurVerb(previous)&&!OurDefault(previous))
                    throw new IOException("Необычный тип существующей команды Pulse Explorer. Изменение отклонено.");
                if(OurDefault(previous))
                {
                    // Idempotent re-enable: never overwrite the original backup
                    // with our current value.
                    Saved original=ReadBackup();
                    if(!existingOwned||!String.Equals(original.Command,command,StringComparison.Ordinal))
                        throw new IOException("Регистрация открытия папок неполная. Сначала выполните восстановление.");
                    AtomicWrite(RecoveryPath,RecoveryFile(original));
                    return;
                }

                var saved=new Saved(previous,command,directoryExisted,shellExisted);
                SaveBackup(saved); // BOTH recovery records committed before registry writes
                bool createdVerb=false,attemptDefault=false;
                try
                {
                    using(var shell=Registry.CurrentUser.CreateSubKey(ShellPath,RegistryKeyPermissionCheck.ReadWriteSubTree))
                    {
                        if(shell==null)throw new IOException("Не удалось открыть настройки открытия папок.");
                        if(!EqualState(ReadDefault(shell),previous))
                            throw new IOException("Способ открытия папок изменился другим приложением. Повторите.");
                        using(var verb=shell.OpenSubKey(Verb,false))
                        {
                            if(existingOwned)
                            {
                                if(!Registered(verb,command))throw new IOException("Регистрация Pulse Explorer изменилась.");
                            }
                            else if(verb!=null)throw new IOException("Уникальная команда Pulse Explorer уже занята.");
                        }
                        if(!existingOwned)
                        {
                            using(var verb=shell.CreateSubKey(Verb,RegistryKeyPermissionCheck.ReadWriteSubTree))
                            {
                                if(verb==null)throw new IOException("Не удалось создать команду открытия.");
                                createdVerb=true;
                                if(!Empty(verb))throw new IOException("Команда открытия была изменена другим приложением.");
                                verb.SetValue(OwnerName,OwnerValue,RegistryValueKind.String);
                                verb.SetValue("",Label,RegistryValueKind.String);
                                using(var child=verb.CreateSubKey("command",RegistryKeyPermissionCheck.ReadWriteSubTree))
                                {
                                    if(child==null||!Empty(child))throw new IOException("Команда открытия была изменена другим приложением.");
                                    child.SetValue("",command,RegistryValueKind.String);
                                }
                            }
                        }
                        if(!EqualState(ReadDefault(shell),previous))
                            throw new IOException("Способ открытия папок изменился другим приложением. Повторите.");
                        attemptDefault=true;
                        shell.SetValue("",Verb,RegistryValueKind.String);
                        if(!OurDefault(ReadDefault(shell)))throw new IOException("Не удалось проверить новое открытие папок.");
                        using(var verb=shell.OpenSubKey(Verb,false))
                            if(!Registered(verb,command))throw new IOException("Не удалось проверить команду открытия.");
                    }
                    Notify();
                }
                catch(Exception failure)
                {
                    try
                    {
                        using(var shell=Registry.CurrentUser.OpenSubKey(ShellPath,true))
                        {
                            if(shell!=null)
                            {
                                if(attemptDefault&&OurDefault(ReadDefault(shell)))Restore(shell,previous);
                                if(createdVerb)CleanOwned(shell,command,true);
                            }
                        }
                        RemoveCreatedEmpty(saved);
                        Notify();
                    }
                    catch(Exception rollback)
                    {throw new IOException("Изменение не завершено, автоматическое восстановление неполное. Запустите файл восстановления: "+RecoveryPath,new AggregateException(failure,rollback));}
                    throw;
                }
            });
        }

        public static void Disable()
        {
            Locked(delegate{
                Saved cleanupBackup=null;
                bool touched=false;
                using(var shell=Registry.CurrentUser.OpenSubKey(ShellPath,true))
                {
                    if(shell==null)return;
                    State current=ReadDefault(shell);
                    Saved saved=null;
                    using(var verb=shell.OpenSubKey(Verb,false))touched=Owned(verb);
                    touched=touched||OurDefault(current);
                    if(OurDefault(current))
                    {
                        saved=ReadBackup();
                        // Restore default first so that cleanup can never leave
                        // Directory pointing at a missing application verb.
                        if(OurDefault(ReadDefault(shell)))
                        {
                            Restore(shell,saved.Previous);
                            if(!EqualState(ReadDefault(shell),saved.Previous))
                                throw new IOException("Не удалось проверить восстановление прежней настройки.");
                        }
                    }
                    else
                    {
                        // A newer external default wins. Backup is optional for
                        // removal of our verified static verb only.
                        try{saved=ReadBackup();}catch(IOException){}catch(UnauthorizedAccessException){}
                    }
                    cleanupBackup=saved;
                    try{CleanOwned(shell,saved==null?ExpectedCommand():saved.Command,false);}
                    catch(Exception cleanup)
                    {
                        // The user's opening mode has already been recovered.
                        // Never re-point it to a potentially incomplete verb.
                        Notify();
                        throw new IOException("Прежнее открытие папок сохранено, но не удалось удалить часть нашей команды. Повторите возврат или запустите "+RecoveryPath,cleanup);
                    }
                }
                if(touched&&cleanupBackup!=null)RemoveCreatedEmpty(cleanupBackup);
                Notify();
            });
        }
    }
}
