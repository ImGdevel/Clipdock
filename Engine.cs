using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

internal sealed class Engine {
    internal static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clipdock");
    const string Hash = "4ECF269CF8D492DF9A1E5C8B52658A2B531BB18CB7739045229707FA3D8C76B6";
    static string Digest(string path) {
        using (var s = File.OpenRead(path))
        using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "");
    }
    internal static string Binary() {
        Directory.CreateDirectory(Home);
        string file = Path.Combine(Home, "yt-dlp-" + Hash.Substring(0,12) + ".exe");
        if (File.Exists(file) && Digest(file)==Hash) return file;
        string tmp = file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("engine"))
            using (var output = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write)) s.CopyTo(output);
            if (Digest(tmp)!=Hash) throw new IOException("내장 파일을 검증하지 못했습니다.");
            try { File.Move(tmp,file); }
            catch (IOException) { if (!File.Exists(file) || Digest(file)!=Hash) throw new IOException("다운로드 엔진 검증 실패. " + file); }
        } finally { if (File.Exists(tmp)) File.Delete(tmp); }
        return file;
    }
    internal static string Tool(string name) {
        var folders = new List<string> {Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WinGet","Links"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".deno","bin")};
        folders.AddRange((Environment.GetEnvironmentVariable("PATH")??"").Split(';'));
        folders.AddRange((Environment.GetEnvironmentVariable("PATH",EnvironmentVariableTarget.User)??"").Split(';'));
        foreach (string f in folders) {
            string d = f.Trim().Trim('"');
            if (!Regex.IsMatch(d,@"^[a-zA-Z]:\\")) continue;
            try {
                string p = Path.Combine(d,name+".exe");
                if (File.Exists(p)) return p;
            } catch (ArgumentException) {}
        }
        return null;
    }
    internal static string Link(string text) {
        string input = text.Trim();
        if (input.Length>4096 || input.IndexOfAny(new char[]{'\r','\n','\\',' '})>=0) return null;
        if (!input.Contains("://")) input = "https://" + input;
        Uri u;
        if (!Uri.TryCreate(input,UriKind.Absolute,out u) || (u.Scheme!="http" && u.Scheme!="https") ||
            !u.IsDefaultPort || u.UserInfo.Length>0) return null;
        string id = null;
        if (u.Host=="youtu.be" || u.Host=="www.youtu.be") id=u.AbsolutePath.Trim('/');
        else if (new[]{"youtube.com","www.youtube.com","m.youtube.com","music.youtube.com","youtube-nocookie.com","www.youtube-nocookie.com"}.Contains(u.Host)) {
            if (u.AbsolutePath.TrimEnd('/')=="/watch") {
                id=System.Web.HttpUtility.ParseQueryString(u.Query)["v"];
            } else id=Regex.Match(u.AbsolutePath,@"^/(?:shorts|embed|live|v)/([A-Za-z0-9_-]{11})/?$").Groups[1].Value;
        }
        return id!=null && Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{11}\z") ? "https://www.youtube.com/watch?v="+id : null;
    }
    static string Q(string s) { return "\""+s+"\""; }
    internal static string Arguments(string link) {
        string ff = Tool("ffmpeg"), node=Tool("node"), deno=Tool("deno");
        if (ff==null || !File.Exists(Path.Combine(Path.GetDirectoryName(ff),"ffprobe.exe")))
            throw new InvalidOperationException("FFmpeg와 FFprobe가 필요합니다. PowerShell에서 winget install Gyan.FFmpeg 실행 후 앱을 다시 열어 주세요.");
        if (deno==null && node==null)
            throw new InvalidOperationException("Deno 또는 Node.js가 필요합니다. PowerShell에서 winget install DenoLand.Deno 실행 후 앱을 다시 열어 주세요.");
        return "--ignore-config --no-plugin-dirs --no-remote-components --no-js-runtimes --js-runtimes "+
            Q(deno!=null?"deno:"+deno:"node:"+node)+" --ffmpeg-location "+Q(ff)+
            " --no-playlist --no-simulate --no-overwrites --windows-filenames --encoding utf-8 --color never"+
            " --match-filters \"!is_live\" --abort-on-unavailable-fragments --socket-timeout 20 --retries 4 --fragment-retries 4"+
            " -S res,fps -f \"bv+ba/b\" --newline --progress --progress-delta 0.4"+
            " --progress-template "+Q("download:STEP|%(info.vcodec)s|%(progress._percent_str)s|%(progress._speed_str)s")+
            " --print "+Q("before_dl:INFO|%(resolution)s|%(title)s")+
            " --print "+Q("after_move:FILE|%(filepath)s")+
            " -o "+Q("%(title).90s [%(id)s].%(ext)s")+" -- "+Q(link);
    }
    [DllImport("kernel32.dll")] static extern IntPtr CreateJobObject(IntPtr a, string name);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr job, uint code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    readonly object gate = new object();
    IntPtr job;
    bool stopped,committed;
    internal bool Stopped { get { lock(gate) return stopped; } }
    internal bool Stop() {
        lock(gate) {
            if (committed) return false;
            stopped=true;
            if(job!=IntPtr.Zero) TerminateJobObject(job,1);
            return true;
        }
    }
    internal static string MoveUnique(string file,string folder) {
        string stem=Path.GetFileNameWithoutExtension(file),ext=Path.GetExtension(file);
        for(int i=0;i<10000;i++) {
            string dest=Path.Combine(folder,stem+(i>0?" ("+i+")":"")+ext);
            try { File.Move(file,dest); return dest; }
            catch(IOException) { if(!File.Exists(dest)) throw; }
        }
        throw new IOException("저장할 파일 이름을 정하지 못했습니다.");
    }
    internal string Run(string link, string folder, Action<string> report) {
        if (link==null || Link(link)!=link) throw new ArgumentException("주소 확인이 필요합니다.");
        var args=Arguments(link);
        var binary=Binary();
        Directory.CreateDirectory(folder);
        string stage=Path.Combine(folder,".clip-"+Guid.NewGuid().ToString("N").Substring(0,12));
        Directory.CreateDirectory(stage);
        try {
            string path=null;
            var error=new StringBuilder();
            using(var p=new Process()) {
                p.StartInfo = new ProcessStartInfo(binary,args) {UseShellExecute=false, CreateNoWindow=true,
                    WorkingDirectory=stage,RedirectStandardOutput=true,RedirectStandardError=true,
                    StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
                p.OutputDataReceived+=delegate(object o,DataReceivedEventArgs e) {
                    string line=e.Data;
                    if (line==null) return;
                    if (line.StartsWith("FILE|")) path=line.Substring(5);
                    else report(line);
                };
                p.ErrorDataReceived+=delegate(object o,DataReceivedEventArgs e) {
                    if(e.Data==null) return;
                    if(e.Data.StartsWith("STEP|")) report(e.Data);
                    else { error.AppendLine(e.Data); if(error.Length>5000) error.Remove(0,error.Length-5000); }
                };
                lock(gate) {
                    if(stopped) throw new OperationCanceledException();
                    job=CreateJobObject(IntPtr.Zero,null);
                    if(job==IntPtr.Zero) throw new IOException("다운로드 작업을 준비하지 못했습니다.");
                    p.Start();
                    if(!AssignProcessToJobObject(job,p.Handle)) {
                        if(!p.HasExited) p.Kill();
                        throw new IOException("다운로드 프로세스를 시작하지 못했습니다.");
                    }
                }
                p.BeginOutputReadLine(); p.BeginErrorReadLine();
                p.WaitForExit();
                lock(gate) {
                    if(stopped) throw new OperationCanceledException();
                    if(p.ExitCode!=0) throw new Exception(error.Length>0 ? error.ToString().Trim() : "다운로드 엔진 오류 " + p.ExitCode);
                    if(string.IsNullOrEmpty(path)) throw new Exception("진행 중인 실시간 방송은 저장할 수 없습니다.");
                    path=Path.GetFullPath(Path.Combine(stage,path));
                    if(!string.Equals(Path.GetDirectoryName(path),stage,StringComparison.OrdinalIgnoreCase)
                        || !Regex.IsMatch(path,@"\.(mp4|mkv|webm|mov|m4v|avi|flv|3gp|ts)\z",RegexOptions.IgnoreCase)
                        || !File.Exists(path) || new FileInfo(path).Length==0) throw new IOException("완성된 동영상 파일을 확인할 수 없습니다.");
                    string result=MoveUnique(path,folder);
                    committed=true;
                    return result;
                }
            }
        } finally {
            lock(gate) { if(job!=IntPtr.Zero) { TerminateJobObject(job,1); CloseHandle(job); job=IntPtr.Zero; } }
            for(int i=0;i<4;i++) {
                try { Directory.Delete(stage,true); break; }
                catch(IOException) {Thread.Sleep(150);}
                catch(UnauthorizedAccessException) {break;}
            }
        }
    }
}
