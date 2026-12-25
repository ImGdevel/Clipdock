// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.Themes.Fluent;
using Avalonia.Styling;

internal class App:Application {
    [STAThread] public static int Main(string[] args) {
        if(args.Contains("--self-test")) return Tests.Run(args);
        return AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }
    public override void Initialize() {
        RequestedThemeVariant=ThemeVariant.Light;
        Styles.Add(new FluentTheme());
    }
    public override void OnFrameworkInitializationCompleted() {
        if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d) d.MainWindow=new Clipdock();
        base.OnFrameworkInitializationCompleted();
    }
}

internal sealed partial class Clipdock:Window {
    static IBrush Ink=Brush.Parse("#192039"), Gray=Brush.Parse("#53617A"), Indigo=Brush.Parse("#5043EB"), Mist=Brush.Parse("#F1F2FA");
    static IBrush Green=Brush.Parse("#08775F"), Red=Brush.Parse("#BE4028");
    internal static Stream Resource(string name)=>typeof(App).Assembly.GetManifestResourceStream("Clipdock."+name);
    static TextBlock T(string text="",double size=13,IBrush color=null,bool bold=false)=>new() {
        Text=text,FontSize=size,Foreground=color??Ink,FontWeight=bold?FontWeight.SemiBold:FontWeight.Normal,
        TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center
    };
    static Button B(string label,Action click,bool primary=false) {
        var b=new Button{Content=label,CornerRadius=new CornerRadius(8),Background=primary?Indigo:Mist,
            Foreground=primary?Brushes.White:Ink,BorderThickness=new Thickness(0),VerticalAlignment=VerticalAlignment.Center,
            HorizontalContentAlignment=HorizontalAlignment.Center,Padding=new Thickness(12,8),FontSize=13,
            FontWeight=FontWeight.SemiBold,Cursor=new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand)};
        b.Click+=(_,_)=>click();
        return b;
    }
    static StackPanel Stack(double gap,params Control[] children) {
        var s=new StackPanel{Spacing=gap};
        foreach(var child in children) s.Children.Add(child);
        return s;
    }
    static Grid Row(string cols,params Control[] children) {
        var g=new Grid{ColumnDefinitions=ColumnDefinitions.Parse(cols),ColumnSpacing=9};
        for(int i=0;i<children.Length;i++){Grid.SetColumn(children[i],i);g.Children.Add(children[i]);}
        return g;
    }
    static TextBox Input(string hint)=>new(){Watermark=hint,CornerRadius=new CornerRadius(8),FontSize=14,
        BorderBrush=Brush.Parse("#C8CFE2"),VerticalContentAlignment=VerticalAlignment.Center,Height=39};
    static ComboBox Combo()=>new(){HorizontalAlignment=HorizontalAlignment.Stretch,Height=38,CornerRadius=new CornerRadius(8),
        Background=Brushes.White,BorderBrush=Brush.Parse("#C8CFE2"),FontSize=13};
    readonly TextBox url=Input("YouTube 영상 또는 Shorts 링크"),destination=Input("저장할 폴더의 전체 경로");
    readonly ComboBox container=Combo(),quality=Combo();
    readonly TextBlock heading=T("",17,Ink,true),channel=T("",13,Indigo,true),stats=T("",12,Gray),
        duration=T("",12,Brushes.White,true),estimate=T("",12,Indigo),status=T("",14,Green,true),note=T("",12,Gray);
    readonly Image cover=new(){Stretch=Stretch.UniformToFill};
    readonly ProgressBar bar=new(){Minimum=0,Maximum=100,Height=5,Foreground=Indigo,IsVisible=false};
    readonly Button go,choose,paste,facts,showFile,history,inspect,open;
    readonly Grid card;
    string folder,saved,error;
    Engine lookup,current;
    Preview preview;
    bool closing;
    static readonly string[] Modes={"","mp4","avc","webm","mkv"};
    string Mode=>Modes[Math.Max(container.SelectedIndex,0)];
    static string Setting(string name)=>Path.Combine(Engine.Home,name+".txt");
    static string ReadSetting(string key,string fallback) {
        try{return File.ReadAllText(Setting(key));} catch{return fallback;}
    }
    static void Remember(string key,string value) {
        Directory.CreateDirectory(Engine.Home);
        File.WriteAllText(Setting(key),value);
    }
    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr path);
    static string DefaultFolder() {
        if(OperatingSystem.IsWindows()) {
            var downloads=new Guid("374DE290-123F-4565-9164-39C4925E467B");
            if(SHGetKnownFolderPath(ref downloads,0,IntPtr.Zero,out var ptr)==0) {
                try{return Marshal.PtrToStringUni(ptr);}finally{Marshal.FreeCoTaskMem(ptr);}
            }
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
    }
    public Clipdock() {
        Title="Clipdock 1.1   ·   YouTube 다운로드";
        Width=704;MinWidth=584;MinHeight=380;SizeToContent=SizeToContent.Height;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=Brushes.White;
        using(var icon=Resource("Clipdock.ico")) Icon=new WindowIcon(icon);
        var logo=new Image{Source=IconMetro(),Width=36,Height=36};
        history=B("다운로드 기록",History);
        inspect=B("파일 정보 열기",PickFile);
        var head=Row("Auto,*,Auto,Auto,Auto",logo,T("Clipdock",23,Ink,true),inspect,history,B("앱 정보",About));
        paste=B("붙여넣기",Paste);paste.Foreground=Indigo;
        var entry=Row("*,Auto",url,paste);
        var art=new Grid{Width=160,Height=90,Background=Brush.Parse("#232943")};
        var symbol=T("▶",21,Brushes.White);symbol.HorizontalAlignment=HorizontalAlignment.Center;
        art.Children.Add(symbol);art.Children.Add(cover);
        art.Children.Add(new Border{Child=duration,Background=Brush.Parse("#DA151929"),Padding=new Thickness(6,2),
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,CornerRadius=new CornerRadius(4),Margin=new Thickness(6)});
        heading.TextWrapping=TextWrapping.Wrap;heading.MaxLines=2;
        var metadata=Stack(4,heading,channel,stats);metadata.VerticalAlignment=VerticalAlignment.Center;
        card=Row("Auto,*",new Border{CornerRadius=new CornerRadius(8),ClipToBounds=true,Child=art,Margin=new Thickness(0,0,6,0)},metadata);
        card.IsVisible=false;
        container.ItemsSource=new[]{"자동","MP4","MP4 (H.264)","WebM","MKV"};
        container.SelectedIndex=Math.Max(0,Array.IndexOf(Modes,ReadSetting("format","mp4")));
        container.SelectionChanged+=(_,_)=>{
            Options();
            try{Remember("format",Mode);}catch{State("형식을 기억할 수 없습니다.","이번 실행에는 적용됩니다.",Red);}
        };
        quality.SelectionChanged+=(_,_)=>Selection();
        estimate.HorizontalAlignment=HorizontalAlignment.Right;
        var pick=Row("176,*",Stack(6,T("파일 형식",13,Ink,true),container),Stack(6,Row("Auto,*",T("화질",13,Ink,true),estimate),quality));
        folder=ReadSetting("folder",DefaultFolder());
        destination.Text=folder;
        choose=B("폴더 선택",PickFolder);
        open=B("열기",()=>{if(ApplyFolder())Reveal(folder,false);});
        var where=Row("Auto,*,Auto,Auto",T("저장 위치",13,Ink,true),destination,choose,open);
        go=B("영상 정보 확인",Start,true);
        go.HorizontalAlignment=HorizontalAlignment.Stretch;go.FontSize=16;go.Height=47;
        go.IsDefault=true;
        facts=B("영상 정보",()=>Details(saved));facts.Foreground=Indigo;
        showFile=B("파일 보기",()=>{if(error!=null)Message("상세 정보",error);else Reveal(saved,true);});
        var footer=new Border{Padding=new Thickness(26,15),Background=Brush.Parse("#F6F7FC"),
            Child=Stack(7,Row("*,Auto,Auto",Stack(4,status,note),facts,showFile),bar)};
        var body=Stack(15,head,Stack(5,T("YouTube 영상 다운로드",23,Ink,true),
            T("링크를 붙여넣으면 저장 가능한 화질과 예상 용량이 표시됩니다.",13,Gray)),entry,card,pick,where,go);
        body.Margin=new Thickness(26,21,26,18);
        Content=new ScrollViewer{Content=Stack(0,body,footer)};
        Options();Ready();
        url.TextChanged+=(_,_)=>Refresh();
        Opened+=(_,_)=>{
            var screen=Screens.ScreenFromWindow(this);
            if(screen!=null) MaxHeight=screen.WorkingArea.Height/screen.Scaling-60;
            url.Focus();
        };
        Closing+=(_,e)=>{
            lookup?.Stop();
            if(current==null)return;
            e.Cancel=true;closing=true;current.Stop();
        };
    }
    static Bitmap IconMetro() {
        using var s=Resource("Clipdock.ico");
        using var br=new BinaryReader(s);
        br.ReadInt32();int count=br.ReadUInt16();
        s.Position=6+16*(count-1)+8;
        int length=br.ReadInt32();s.Position=br.ReadInt32();
        return new Bitmap(new MemoryStream(br.ReadBytes(length)));
    }
    void Ready()=>State("다운로드 준비 완료","YouTube 약관과 권리자가 허용하는 범위에서만 사용하세요.");
    void State(string message,string info,IBrush color=null,string problem=null) {
        status.Text=message;status.Foreground=color??Green;note.Text=info;ToolTip.SetTip(note,info);
        error=problem;
        showFile.Content=problem==null?"파일 보기":"상세 보기";
        facts.IsVisible=saved!=null;
        showFile.IsVisible=saved!=null || problem!=null;
    }
    void Options() {
        var items=preview?.Options(Mode);
        quality.ItemsSource=items==null?new[]{"최고 화질 · 자동 선택"}:items.Count==0?new[]{"제공되지 않는 형식"}:items;
        quality.SelectedIndex=0;
        quality.IsEnabled=items!=null && items.Count>0 && current==null;
        Selection();
    }
    void Selection() {
        if(current!=null)return;
        var selected=quality.SelectedItem as Choice;
        estimate.Text=selected==null?"":selected.Codec+"   ·   "+selected.Size;
        go.IsEnabled=lookup==null && (preview==null || selected!=null);
        go.Content=lookup!=null?"영상 정보 확인 중…":preview==null?"영상 정보 확인":
            selected==null?"다른 파일 형식을 선택하세요":(Mode==""?"":container.SelectedItem+" · ")+(quality.SelectedIndex==0?"최고 화질로 다운로드":"선택 화질로 다운로드");
    }
    async void Refresh() {
        lookup?.Stop();
        saved=null;preview=null;lookup=null;
        card.IsVisible=false;cover.Source=null;
        Ready();
        var link=Engine.Link(url.Text);
        if(link==null) {Options();return;}
        var run=lookup=new Engine();
        Options();State("영상 정보 확인 중",File.Exists(Engine.CachePath)?"사용 가능한 화질을 확인하고 있습니다.":"공식 GitHub에서 yt-dlp를 받아 검증합니다.",Indigo);
        try {
            await Task.Delay(420);
            if(run.Stopped)return;
            var result=await Task.Run(()=>run.Inspect(link));
            if(run.Stopped)return;
            preview=result;
            ShowPreview(result);
            State("영상 정보 확인 완료","형식과 화질을 선택한 후 다운로드하세요.");
            _=LoadCover(result);
        } catch(Exception ex) {
            if(!run.Stopped) State("영상 정보를 가져오지 못했습니다.",Friendly(ex.Message),Red,ex.Message);
        } finally {if(lookup==run){lookup=null;Options();}}
    }
    internal void ShowPreview(Preview item) {
        heading.Text=item.title;ToolTip.SetTip(heading,item.title);
        channel.Text=item.channel;
        stats.Text=item.upload_date+"    ·    "+(item.view_count.HasValue?"조회수 "+item.view_count.Value.ToString("N0")+"회":"조회수 미제공");
        duration.Text=Media.Time(item.duration??0);
        card.IsVisible=true;
    }
    async Task LoadCover(Preview item) {
        try {
            var data=await Engine.Http.GetByteArrayAsync("https://i.ytimg.com/vi/"+item.id+"/mqdefault.jpg");
            if(preview==item)cover.Source=new Bitmap(new MemoryStream(data));
        }catch(Exception){/* Text preview is still useful without an image. */}
    }
    void Busy(bool b) {
        url.IsEnabled=choose.IsEnabled=paste.IsEnabled=history.IsEnabled=inspect.IsEnabled=container.IsEnabled=destination.IsEnabled=open.IsEnabled=!b;
        quality.IsEnabled=!b && quality.SelectedItem is Choice;
        go.IsDefault=!b;go.IsEnabled=true;
        go.Background=b?Ink:Indigo;
        bar.IsVisible=b;bar.IsIndeterminate=b;bar.Value=0;
        if(b)go.Content="다운로드 취소";else Selection();
    }
    void Progress(string line) {
        var v=line.Split('|');
        if(v.Length!=4 || v[0]!="STEP")return;
        bool known=double.TryParse(v[2].Trim().TrimEnd('%'),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var n);
        bar.IsIndeterminate=!known;
        if(known)bar.Value=Math.Clamp(n,0,100);
        var phase=v[1]=="none"?(n>=100?"파일 합치는 중":"음성 다운로드 중"):"영상 다운로드 중";
        var speed=v[3].Contains("Unknown")?"":v[3].Trim();
        State(phase+(known?"    "+n.ToString("0.#")+"%   ":"   ")+speed,preview.title,Indigo);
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
        if(current!=null){go.IsEnabled=false;current.Stop();return;}
        if(lookup!=null)return;
        var link=Engine.Link(url.Text);
        if(link==null){State("영상 주소를 확인하세요.","YouTube 영상 또는 Shorts 링크를 한 개 입력하세요.",Red);return;}
        if(preview==null){Refresh();return;}
        if(quality.SelectedItem is not Choice choice || !ApplyFolder())return;
        string mode=Mode=="avc"?"mp4":Mode;
        var run=current=new Engine();
        saved=null;Busy(true);
        State("다운로드 준비 중",choice.Label,Indigo);
        try {
            saved=await Task.Run(()=>run.Run(link,folder,line=>{
                if(line.StartsWith("STEP|")) Dispatcher.UIThread.Post(()=>{if(run==current && !run.Stopped && saved==null)Progress(line);});
            },choice.Id,mode));
            go.IsEnabled=false;
            Media m=null;
            try{m=await Task.Run(()=>Media.Read(saved));}catch{}
            var detail=m==null?"파일 분석 실패 · 파일 정보 열기로 다시 시도하세요.":m.Container+"   ·   "+m.Video+"   ·   "+m.FileSize;
            try {
                new Entry{File=saved,Link=link,Title=preview.title,Channel=preview.channel,Uploaded=preview.upload_date,
                    Date=DateTime.Now.ToString("yyyy.MM.dd HH:mm"),Summary=m?.Summary}.Save();
            }catch{detail+="   ·   기록 저장 실패";}
            State("저장 완료   "+m?.Summary,detail);
        }catch(Exception ex) {
            if(run.Stopped)State("다운로드 취소","다시 다운로드할 수 있습니다.",Gray);
            else State("저장하지 못했습니다.",Friendly(ex.Message),Red,ex.Message);
        }finally {
            current=null;Busy(false);
            if(closing)Close();else {url.Focus();url.SelectAll();}
        }
    }
}
