// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;

internal sealed class Engine {
    internal static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Clipdock");
    internal static readonly HttpClient Http=new(){Timeout=TimeSpan.FromSeconds(90)};
    static readonly SemaphoreSlim Install=new(1);
    internal static (string name,string hash) Asset() {
        bool arm=RuntimeInformation.ProcessArchitecture==Architecture.Arm64;
        if(OperatingSystem.IsMacOS()) return ("yt-dlp_macos","1f5896e8d8f6a29c97ce1b9831923284cbe852d086a52b9d7286065e5bbed619");
        if(OperatingSystem.IsLinux()) return arm
            ? ("yt-dlp_linux_aarch64","13bfe554bc33a4c476a57f95484ddc3003a67d57381002ce2193005b84cbb81a")
            : ("yt-dlp_linux","57fb976d662123be366065e364f0f4a8924007c2988c7b1ca3b309201333cc7a");
        if(arm) return ("yt-dlp_arm64.exe","3d672ebda85418e572033f6239c9f93f1c93b0db4f85460a84e62333e3e2a229");
        if(!Environment.Is64BitProcess) return ("yt-dlp_x86.exe","297e4b4e86a1b7fe35c154b1391e99bca7e3025b7dd96afa9fca794389acc863");
        return ("yt-dlp.exe","4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6");
    }
    internal static string CachePath => Path.Combine(Home,"yt-dlp-"+Asset().hash[..12].ToUpperInvariant()+(OperatingSystem.IsWindows()?".exe":""));
    static string Digest(string path) {
        using var input=File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(input));
    }
    static async Task<string> Binary(CancellationToken token) {
        await Install.WaitAsync(token);
        string file=CachePath, temp=file+"."+Guid.NewGuid().ToString("N");
        var (name,hash)=Asset();
        try {
            Directory.CreateDirectory(Home);
            if(File.Exists(file) && Digest(file)==hash) return file;
            var bytes=await Http.GetByteArrayAsync("https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.12/"+name,token);
            await File.WriteAllBytesAsync(temp,bytes,token);
            if(Digest(temp)!=hash) throw new IOException("yt-dlp 파일 검증에 실패했습니다.");
            if(!OperatingSystem.IsWindows()) File.SetUnixFileMode(temp,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
            File.Move(temp,file,true);
            return file;
        } finally {Install.Release(); if(File.Exists(temp)) File.Delete(temp);}
    }
    internal static string Tool(string name) {
        string exe=name+(OperatingSystem.IsWindows()?".exe":"");
        var folders=new List<string> {Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".deno","bin")};
        if(OperatingSystem.IsWindows()) {
            folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs"));
            folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WinGet","Links"));
            folders.AddRange((Environment.GetEnvironmentVariable("PATH",EnvironmentVariableTarget.User)??"").Split(';'));
        } else folders.AddRange(new[]{"/opt/homebrew/bin","/usr/local/bin","/usr/bin",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".local","bin")});
        folders.AddRange((Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator));
        return folders.Select(x=>x.Trim().Trim('"')).Where(Path.IsPathFullyQualified).Select(x=>Path.Combine(x,exe)).FirstOrDefault(File.Exists);
    }
    internal static string Link(string text) {
        string input = (text??"").Trim();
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
    static bool SplitsRequests(string ffmpeg) {
        using var p=Process.Start(new ProcessStartInfo(ffmpeg,"-hide_banner -h protocol=http"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true});
        return p.StandardOutput.ReadToEnd().Contains("-request_size");
    }
    static string Q(string s) { return "\""+s+"\""; }
    internal static string Arguments(string link, string format="bv+ba/b", bool preview=false, string container="", (double From,double To)? section=null) {
        if (!new[]{"","mp4","webm","mkv"}.Contains(container)) throw new ArgumentException("지원하지 않는 형식입니다.");
        if (link==null || Link(link)!=link) throw new ArgumentException("영상 주소를 확인해 주세요.");
        if (format!="bv+ba/b" && !Regex.IsMatch(format,@"\A[A-Za-z0-9_-]+(?:\+[A-Za-z0-9_-]+)?\z"))
            throw new ArgumentException("잘못된 화질 정보입니다.");
        string ff = Tool("ffmpeg"), node=Tool("node"), deno=Tool("deno");
        if (ff==null || Tool("ffprobe")==null)
            throw new InvalidOperationException("FFmpeg와 FFprobe가 필요합니다. 앱 정보의 설치 안내를 확인하세요.");
        if (deno==null && node==null)
            throw new InvalidOperationException("Deno 또는 Node.js가 필요합니다. 앱 정보의 설치 안내를 확인하세요.");
        var common="--ignore-config --no-plugin-dirs --no-remote-components --no-js-runtimes --js-runtimes "+
            Q(deno!=null?"deno:"+deno:"node:"+node)+" --ffmpeg-location "+Q(ff)+
            " --no-playlist --no-overwrites --windows-filenames --encoding utf-8 --color never"+
            " --match-filters \"!is_live\" --abort-on-unavailable-fragments --socket-timeout 20 --retries 4 --fragment-retries 4"+
            " -S res,fps -f "+Q(format);
        if(preview) return common+" --simulate --print "+
            Q("%(.{id,title,channel,uploader,upload_date,view_count,duration,format_id})j")+
            " --print "+Q("%(formats.:.{format_id,ext,width,height,vcodec,acodec,fps,filesize,filesize_approx,tbr,has_drm})j")+" -- "+Q(link);
        if(container!="") common+=" --merge-output-format "+container+" --remux-video "+container;
        if(section is var (from,to)) {
            if(!(from>=0 && to>from)) throw new ArgumentException("구간을 확인해 주세요.");
            string N(double n)=>double.IsInfinity(n)?"inf":n.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);
            common+=" --download-sections "+Q("*"+N(from)+"-"+N(to))+" --downloader-args "+Q("ffmpeg_o:-progress pipe:2 -nostats");
            // YouTube throttles the single open-ended request FFmpeg makes by default.
            if(SplitsRequests(ff)) common+=" --downloader-args "+Q("ffmpeg_i:-request_size 10485760");
        }
        return common+" --no-simulate --embed-metadata --no-embed-info-json --newline --progress --progress-delta 0.4"+
            " --progress-template "+Q("download:STEP|%(info.vcodec)s|%(progress._percent_str)s|%(progress._speed_str)s")+
            " --print "+Q("before_dl:INFO|%(resolution)s|%(title)s")+
            " --print "+Q("after_move:FILE|%(filepath)s")+
            " -o "+Q("%(title).90s [%(id)s].%(ext)s")+" -- "+Q(link);
    }
    readonly CancellationTokenSource cancel=new();
    internal bool Stopped=>cancel.IsCancellationRequested;
    internal void Stop()=>cancel.Cancel();
    internal static string MoveUnique(string file,string folder) {
        string stem=Path.GetFileNameWithoutExtension(file),ext=Path.GetExtension(file);
        for(int i=0;i<10000;i++) {
            string dest=Path.Combine(folder,stem+(i>0?" ("+i+")":"")+ext);
            try { File.Move(file,dest); return dest; }
            catch(IOException) { if(!File.Exists(dest)) throw; }
        }
        throw new IOException("저장할 파일 이름을 정하지 못했습니다.");
    }
    // Sets the display rotation (clockwise degrees) without re-encoding.
    async Task Rotate(string path,string stage,int degrees) {
        string output=Path.Combine(stage,"rotated"+Path.GetExtension(path));
        bool mp4=path.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase);
        try {
            await Execute(Tool("ffmpeg"),"-nostdin -v error -display_rotation:v:0 "+(-degrees)+" -i "+Q(path)+
                " -map 0 -dn -c copy "+(mp4?"-movflags use_metadata_tags ":"")+Q(output),stage,_=>{},0);
        } catch(IOException ex) when(ex.Message.Contains("display_rotation")) {
            throw new IOException("영상을 회전하려면 FFmpeg를 최신 버전으로 업데이트하세요.");
        }
        File.Move(output,path,true);
    }
    async Task Execute(string binary,string args,string working,Action<string> report,int timeout) {
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel.Token);
        if(timeout>0) limit.CancelAfter(timeout);
        var token=limit.Token;
        binary??=await Binary(token);
        var error=new StringBuilder();
        using var p=new Process();
        p.StartInfo=new ProcessStartInfo(binary,args){UseShellExecute=false,CreateNoWindow=true,
            WorkingDirectory=working,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        p.OutputDataReceived+=(o,e)=>{if(e.Data!=null)report(e.Data);};
        p.ErrorDataReceived+=(o,e)=>{
            if(e.Data==null)return;
            if(e.Data.StartsWith("STEP|"))report(e.Data);
            else if(e.Data.StartsWith("out_time_us="))report("TIME|"+e.Data[12..]);
            else if(Regex.IsMatch(e.Data,@"\A[a-z0-9_]+=\s*\S*\z")) {/* Other FFmpeg progress fields. */}
            else {error.AppendLine(e.Data);if(error.Length>5000)error.Remove(0,error.Length-5000);}
        };
        token.ThrowIfCancellationRequested();
        p.Start();
        using var stop=token.Register(()=>{try{p.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
        p.BeginOutputReadLine();p.BeginErrorReadLine();
        await p.WaitForExitAsync();
        token.ThrowIfCancellationRequested();
        if(p.ExitCode!=0) throw new IOException(error.Length>0?error.ToString().Trim():"다운로드 오류 "+p.ExitCode);
    }
    internal async Task<Preview> Inspect(string link) {
        var lines=new List<string>();
        await Execute(null,Arguments(link,"bv+ba/b",true),Home,line=>{
            if(line.StartsWith("{") || line.StartsWith("[")) lines.Add(line);
        },150000);
        return Preview.Parse(lines,link);
    }
    internal async Task<string> Run(string link, string folder, Action<string> report, string format="bv+ba/b",string container="",
        (double From,double To)? section=null,int rotate=0) {
        var args=Arguments(link,format,false,container,section);
        Directory.CreateDirectory(folder);
        string stage=Path.Combine(folder,".clip-"+Guid.NewGuid().ToString("N").Substring(0,12));
        Directory.CreateDirectory(stage);
        try {
            string path=null;
            await Execute(null,args,stage,line=>{
                if(line.StartsWith("FILE|")) path=line.Substring(5);
                else report(line);
            },0);
            {
                if(Stopped) throw new OperationCanceledException();
                if(string.IsNullOrEmpty(path)) throw new Exception("진행 중인 실시간 방송은 저장할 수 없습니다.");
                path=Path.GetFullPath(Path.Combine(stage,path));
                if(container!="" && !path.EndsWith("."+container,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("선택한 형식으로 병합하지 못했습니다. 다른 형식을 선택하세요.");
                if(!string.Equals(Path.GetDirectoryName(path),stage,StringComparison.OrdinalIgnoreCase)
                    || !Regex.IsMatch(path,@"\.(mp4|mkv|webm|mov|m4v|avi|flv|3gp|ts)\z",RegexOptions.IgnoreCase)
                    || !File.Exists(path) || new FileInfo(path).Length==0) throw new IOException("완성된 동영상 파일을 확인할 수 없습니다.");
                if(rotate!=0) await Rotate(path,stage,rotate);
                string result=MoveUnique(path,folder);
                return result;
            }
        } finally {
            for(int i=0;i<4;i++) {
                try { Directory.Delete(stage,true); break; }
                catch(IOException) {Thread.Sleep(150);}
                catch(UnauthorizedAccessException) {break;}
            }
        }
    }
}
