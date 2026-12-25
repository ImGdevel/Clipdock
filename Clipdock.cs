using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using Path=System.IO.Path;
using Forms=System.Windows.Forms;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("Clipdock")]
[assembly: AssemblyProduct("Clipdock")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

internal class Clipdock {
    Window w;
    T Get<T>(string name) where T:class { return (T)w.FindName(name); }
    TextBlock Text(string n) {return Get<TextBlock>(n);}
    Button Btn(string n) {return Get<Button>(n);}
    static Brush ColorOf(string text) {return (Brush)new BrushConverter().ConvertFromString(text);}
    TextBox url;
    ProgressBar bar;
    string folder,details,saved,resolution,title;
    Engine current;
    bool closing;
    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id, uint f, IntPtr token, out IntPtr path);
    static string DefaultFolder() {
        var id=new Guid("374DE290-123F-4565-9164-39C4925E467B");
        IntPtr ptr;
        if(SHGetKnownFolderPath(ref id,0,IntPtr.Zero,out ptr)==0) {
            try {return Marshal.PtrToStringUni(ptr);} finally {Marshal.FreeCoTaskMem(ptr);}
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
    }
    internal static Window ReadUI() {
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("ui")) return (Window)XamlReader.Load(s);
    }
    public Clipdock() {
        w=ReadUI();
        url=Get<TextBox>("Url");
        bar=Get<ProgressBar>("Bar");
        string settings=Path.Combine(Engine.Home,"folder.txt");
        folder=DefaultFolder();
        try {
            if(File.Exists(settings)) {
                var last=File.ReadAllText(settings);
                if(Directory.Exists(last)) folder=last;
            }
        } catch(Exception) {}
        ShowFolder();
        w.ContentRendered+=delegate {url.Focus();};
        url.TextChanged+=delegate {Text("Hint").Visibility=url.Text.Length==0?Visibility.Visible:Visibility.Collapsed;};
        url.GotKeyboardFocus+=delegate {Get<Border>("Field").BorderBrush=ColorOf("#6155F4");};
        url.LostKeyboardFocus+=delegate {Get<Border>("Field").BorderBrush=ColorOf("#CBD1E2");};
        Btn("Paste").Click+=delegate {
            try {
                var s=Clipboard.GetText().Trim();
                if(s.Length==0) {State("클립보드에 링크가 없습니다.","YouTube에서 공유 → 링크 복사를 선택하세요.","#E28027"); return;}
                url.Text=s; url.Focus(); url.SelectAll();
            } catch(Exception) {State("붙여넣을 수 없습니다.","주소 입력란에서 Ctrl+V를 눌러 주세요.","#E28027");}
        };
        Btn("Choose").Click+=delegate {
            using(var d=new Forms.FolderBrowserDialog {Description="영상을 저장할 폴더를 선택하세요.",SelectedPath=folder}) {
                if(d.ShowDialog()!=Forms.DialogResult.OK) return;
                folder=d.SelectedPath; ShowFolder();
                try {Directory.CreateDirectory(Engine.Home); File.WriteAllText(settings,folder);}
                catch(Exception) { State("이번 실행에만 저장 위치를 적용합니다.",folder,"#DF8625"); }
            }
        };
        Btn("Open").Click+=delegate { Open(folder,false); };
        Btn("Details").Click+=delegate {
            if(!string.IsNullOrEmpty(saved)) Open(saved,true);
            else MessageBox.Show(w,details??"","오류 상세 정보",MessageBoxButton.OK,MessageBoxImage.Information);
        };
        Btn("Go").Click+=delegate { if(current!=null) Cancel(); else Start(); };
        w.Closing+=delegate(object o,System.ComponentModel.CancelEventArgs e) {
            if(current==null) return;
            e.Cancel=true;
            if(closing || MessageBox.Show(w,"다운로드를 취소하고 종료할까요?","Clipdock",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes) return;
            closing=true; Cancel();
        };
    }
    void Open(string target,bool select) {
        try {
            if(select && !File.Exists(target)) throw new FileNotFoundException("파일이 이동되었거나 삭제되었습니다.");
            if(!select) Directory.CreateDirectory(target);
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                (select?"/select,":"")+"\""+target+"\""){UseShellExecute=false});
        } catch(Exception e) {MessageBox.Show(w,e.Message,"폴더를 열 수 없습니다.");}
    }
    void ShowFolder(){ Text("Folder").Text=folder; Text("Folder").ToolTip=folder; }
    void State(string status,string note,string color,string metric="",string action="") {
        Get<Ellipse>("Dot").Fill=ColorOf(color);
        Text("Status").Text=status; Text("Note").Text=note; Text("Note").ToolTip=note;
        Text("Metric").Text=metric;
        Btn("Details").Content=action;
        Btn("Details").Visibility=action==""?Visibility.Collapsed:Visibility.Visible;
    }
    void Busy(bool b) {
        url.IsEnabled=Btn("Choose").IsEnabled=Btn("Paste").IsEnabled=!b;
        Btn("Go").IsDefault=!b; Btn("Go").IsEnabled=true;
        Btn("Go").Background=ColorOf(b?"#394261":"#5043EB");
        Get<System.Windows.Shapes.Path>("Arrow").Visibility=b?Visibility.Collapsed:Visibility.Visible;
        Text("Label").Text=b?"다운로드 취소":"최고 화질로 다운로드";
        bar.Visibility=b?Visibility.Visible:Visibility.Collapsed;
        bar.IsIndeterminate=b; bar.Value=0;
    }
    void Cancel() {
        if(current.Stop()) {
            Btn("Go").IsEnabled=false;
            State("취소하는 중","임시 파일을 정리하고 있습니다.","#697894");
        }
    }
    void Progress(string line) {
        var v=line.Split(new[]{'|'},4);
        if(v[0]=="INFO" && v.Length>=3) {
            resolution=v[1]=="NA"?"":v[1].Replace("x"," × ");
            title=string.Join("|",v,2,v.Length-2);
            State("다운로드 시작",title,"#5043EB",resolution);
        } else if(v[0]=="STEP" && v.Length==4) {
            double n;
            bool known=double.TryParse(v[2].Trim().TrimEnd('%'),NumberStyles.Float,CultureInfo.InvariantCulture,out n);
            bar.IsIndeterminate=!known;
            if(known) bar.Value=Math.Max(0,Math.Min(100,n));
            bool audio=v[1]=="none";
            string metric=(v[3].Contains("/s") && !v[3].Contains("Unknown")?v[3].Trim()+"    ":"")+(known?n.ToString("0.#")+"%":"");
            string status=audio?"음성 다운로드 중":"영상 다운로드 중";
            if(known && n>=100 && audio) { status="파일 합치는 중"; bar.IsIndeterminate=true; metric=resolution; }
            State(status,title,"#5043EB",metric);
        }
    }
    static string Friendly(string s) {
        string t=s.ToLowerInvariant();
        if(t.Contains("sign in") || t.Contains("private video") || t.Contains("members-only")) return "로그인이나 시청 권한이 필요한 영상입니다.";
        if(t.Contains("unavailable") || t.Contains("removed")) return "영상을 재생할 수 없습니다. 공개 상태와 주소를 확인하세요.";
        if(t.Contains("timed out") || t.Contains("resolve") || t.Contains("network")) return "인터넷 연결을 확인한 후 다시 시도하세요.";
        if(t.Contains("403") || t.Contains("429")) return "YouTube가 요청을 제한했습니다. 잠시 후 다시 시도하세요.";
        if(t.Contains("format is not available")) return "저장할 수 있는 화질을 찾지 못했습니다.";
        return s.Split('\n')[0].Trim();
    }
    async void Start() {
        string link=Engine.Link(url.Text);
        if(link==null) {
            State("영상 주소를 확인하세요.","YouTube 영상 또는 Shorts 링크 한 개를 입력하세요.","#DD641E");
            url.Focus(); url.SelectAll(); return;
        }
        var run=new Engine();
        current=run; saved=null; resolution=""; title="";
        Busy(true);
        State("영상 정보 확인 중","저장 가능한 최고 화질을 찾고 있습니다.","#5043EB");
        try {
            saved=await Task.Run(()=>run.Run(link,folder,line=>{
                if(line.StartsWith("INFO|") || line.StartsWith("STEP|"))
                    w.Dispatcher.BeginInvoke(new Action(()=>{if(current==run && !run.Stopped) Progress(line);}));
            }));
            State("저장 완료",Path.GetFileName(saved),"#119479",resolution,"파일 보기");
            url.SelectAll();
        } catch(Exception e) {
            if(run.Stopped) State("다운로드를 취소했습니다.","다른 링크를 입력하거나 다시 시도하세요.","#697894");
            else {
                details=e.Message;
                State("저장하지 못했습니다.",Friendly(details),"#D84C35","","상세 보기");
            }
        } finally {
            current=null; Busy(false);
            if(closing) w.Close(); else url.Focus();
        }
    }
    [STAThread] public static void Main() {
        try { var app=new Application(); app.Run(new Clipdock().w); }
        catch(Exception e) {MessageBox.Show(e.GetBaseException().Message,"Clipdock");}
    }
}
