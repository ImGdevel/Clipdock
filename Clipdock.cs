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
        Resources["TextControlBorderBrushFocused"]=Brush.Parse("#5043EB");
        Resources["TextControlPlaceholderForeground"]=Resources["TextControlPlaceholderForegroundPointerOver"]=
            Resources["TextControlPlaceholderForegroundFocused"]=Brush.Parse("#68758D");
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
        BorderBrush=Brush.Parse("#C8CFE2"),VerticalContentAlignment=VerticalAlignment.Center,Height=46};
    static ComboBox Combo()=>new(){HorizontalAlignment=HorizontalAlignment.Stretch,Height=46,CornerRadius=new CornerRadius(8),
        Background=Brushes.White,BorderBrush=Brush.Parse("#C8CFE2"),FontSize=13};
    readonly TextBox url=Input("YouTube 링크를 붙여넣으세요");
    readonly TextBox from=Input("처음"),to=Input("끝");
    readonly ComboBox quality=Combo(),rotation=Combo();
    readonly TextBlock heading=T("",17,Ink,true),channel=T("",13,Indigo,true),stats=T("",12,Gray),
        duration=T("",12,Brushes.White,true),estimate=T("",12,Indigo),status=T("",14,Green,true),note=T("",12,Gray);
    readonly Image cover=new(){Stretch=Stretch.UniformToFill};
    readonly ProgressBar bar=new(){Minimum=0,Maximum=100,Height=5,Foreground=Indigo,IsVisible=false};
    readonly Button go,paste,facts,showFile,more;
    readonly Grid card;
    readonly StackPanel report;
    readonly Grid edit;
    double length; // Seconds being downloaded, for progress.
    string folder,saved,error,mode;
    int wanted; // Preferred height, 0 for the best available.
    bool filling,queued;
    Engine lookup,current;
    Preview preview;
    bool closing;
    static readonly (string Key,string Name)[] Modes={("","자동"),("mp4","MP4"),("avc","MP4 (H.264)"),("webm","WebM"),("mkv","MKV")};
    static readonly List<Choice> Presets=new[]{0,2160,1440,1080,720,480,360}
        .Select(h=>new Choice{Height=h,Label=h==0?"최고 화질":Media.Quality(h)}).ToList();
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
        Width=600;MinWidth=480;SizeToContent=SizeToContent.Height;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=Brushes.White;
        folder=ReadSetting("folder",DefaultFolder());
        mode=ReadSetting("format","mp4");
        if(!Modes.Any(m=>m.Key==mode))mode="mp4";
        using(var icon=Resource("Clipdock.ico")) Icon=new WindowIcon(icon);
        var logo=new Image{Source=IconMetro(),Width=40,Height=40};
        var brand=new StackPanel{Orientation=Orientation.Horizontal,Spacing=11,HorizontalAlignment=HorizontalAlignment.Center,
            Margin=new Thickness(0,22,0,10)};
        brand.Children.Add(logo);brand.Children.Add(T("Clipdock",28,Ink,true));
        more=B("⋯",()=>{});more.Background=Brushes.Transparent;more.FontSize=18;more.Padding=new Thickness(10,2);
        more.HorizontalAlignment=HorizontalAlignment.Right;more.VerticalAlignment=VerticalAlignment.Top;
        more.Flyout=Menu();
        ToolTip.SetTip(more,"더보기");
        var head=new Grid();head.Children.Add(brand);head.Children.Add(more);
        paste=B("붙여넣기",Paste);paste.Foreground=Indigo;paste.Padding=new Thickness(10,6);paste.Margin=new Thickness(0,0,6,0);
        url.InnerRightContent=paste;
        var entry=Row("*,136",url,quality);
        Avalonia.Automation.AutomationProperties.SetName(more,"더보기");
        Avalonia.Automation.AutomationProperties.SetName(url,"YouTube 영상 주소");
        Avalonia.Automation.AutomationProperties.SetName(quality,"화질");
        var art=new Grid{Width=160,Height=90,Background=Brush.Parse("#232943")};
        var symbol=T("▶",21,Brushes.White);symbol.HorizontalAlignment=HorizontalAlignment.Center;
        art.Children.Add(symbol);art.Children.Add(cover);
        art.Children.Add(new Border{Child=duration,Background=Brush.Parse("#DA151929"),Padding=new Thickness(6,2),
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,CornerRadius=new CornerRadius(4),Margin=new Thickness(6)});
        heading.TextWrapping=TextWrapping.Wrap;heading.MaxLines=2;
        var metadata=Stack(4,heading,channel,stats,estimate);metadata.VerticalAlignment=VerticalAlignment.Center;
        card=Row("Auto,*",new Border{CornerRadius=new CornerRadius(8),ClipToBounds=true,Child=art,Margin=new Thickness(0,0,6,0)},metadata);
        card.IsVisible=false;
        quality.SelectionChanged+=(_,_)=>{
            if(!filling && quality.SelectedItem is Choice c)wanted=quality.SelectedIndex==0?0:c.Height;
            Selection();
        };
        go=B("다운로드",Start,true);
        go.HorizontalAlignment=HorizontalAlignment.Stretch;go.FontSize=16;go.Height=48;go.VerticalContentAlignment=VerticalAlignment.Center;
        go.IsDefault=true;
        facts=B("영상 정보",()=>Details(saved));facts.Foreground=Indigo;
        showFile=B("파일 보기",()=>{if(error!=null)Message("상세 정보",error);else Reveal(saved,true);});
        foreach(var box in new[]{from,to}) {
            box.Height=36;box.FontSize=13;box.Width=78;box.MinWidth=0;box.TextAlignment=TextAlignment.Center;
            ToolTip.SetTip(box,"예: 1:23 또는 1:02:03. 비워 두면 전체를 받습니다.");
            box.TextChanged+=(_,_)=>{
                if(preview!=null && current==null && saved==null && error==null)Ready();
                Selection();
            };
        }
        rotation.Height=36;rotation.ItemsSource=new[]{"회전 없음","오른쪽 90°","180°","왼쪽 90°"};rotation.SelectedIndex=0;
        Avalonia.Automation.AutomationProperties.SetName(from,"구간 시작");
        Avalonia.Automation.AutomationProperties.SetName(to,"구간 끝");
        Avalonia.Automation.AutomationProperties.SetName(rotation,"회전");
        edit=Row("Auto,Auto,Auto,Auto,*,136",T("구간",13,Ink,true),from,T("–",13,Gray),to,new Panel(),rotation);
        edit.IsVisible=false;
        report=Stack(8,Row("*,Auto,Auto",Stack(4,status,note),facts,showFile),bar);
        var body=Stack(12,head,entry,go,card,edit,report);
        card.Margin=report.Margin=new Thickness(0,6,0,0);
        body.Margin=new Thickness(26,14,26,28);
        Content=new ScrollViewer{Content=body};
        Options();Ready();
        url.TextChanged+=(_,_)=>{paste.IsVisible=string.IsNullOrEmpty(url.Text);Refresh();};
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
    void Ready(){error=null;report.IsVisible=false;}
    void State(string message,string info,IBrush color=null,string problem=null) {
        status.Text=message;status.Foreground=color??Green;note.Text=info;ToolTip.SetTip(note,info);
        error=problem;report.IsVisible=true;
        showFile.Content=problem==null?"파일 보기":"상세 보기";
        facts.IsVisible=saved!=null;
        showFile.IsVisible=saved!=null || problem!=null;
    }
    // Before a lookup the list holds common presets; afterwards, only what the video offers.
    void Options() {
        var items=preview?.Options(mode)??Presets;
        filling=true;
        quality.ItemsSource=items;
        quality.SelectedIndex=Choice.Nearest(items,wanted);
        filling=false;
        quality.IsEnabled=items.Count>0 && current==null;
        Selection();
        if(preview!=null && items.Count==0)Unavailable();
    }
    void Unavailable()=>State(Modes.First(m=>m.Key==mode).Name+" 형식이 없는 영상입니다.","오른쪽 위 ⋯ 메뉴에서 파일 형식을 바꿔 주세요.",Red);
    void Selection() {
        if(current!=null)return;
        var selected=quality.SelectedItem as Choice;
        estimate.Text=selected?.Id==null?"":selected.Codec+"   ·   "+Estimate(selected.Bytes);
        go.IsEnabled=!queued;
        go.Content=queued?"영상 확인 중…":"다운로드";
    }
    string Estimate(double bytes) {
        double total=preview?.duration??0;
        if(!Media.TrySection(from.Text,to.Text,total,out var section))return "구간 확인 필요";
        if(bytes<=0)return "용량 미상";
        if(section is var (start,end) && total>0)bytes*=(Math.Min(end,total)-start)/total;
        return "약 "+Media.Size(bytes);
    }
    async void Refresh(bool download=false) {
        lookup?.Stop();
        queued=download;
        saved=null;preview=null;lookup=null;
        card.IsVisible=edit.IsVisible=false;cover.Source=null;
        from.Text=to.Text="";rotation.SelectedIndex=0;
        Ready();
        var link=Engine.Link(url.Text);
        if(link==null) {Options();return;}
        var run=lookup=new Engine();
        Options();State("영상 확인 중",File.Exists(Engine.CachePath)?"저장할 수 있는 화질을 찾고 있습니다.":"공식 GitHub에서 yt-dlp를 받아 검증합니다.",Indigo);
        try {
            await Task.Delay(420);
            if(run.Stopped)return;
            var result=await Task.Run(()=>run.Inspect(link));
            if(run.Stopped)return;
            Ready();
            ShowPreview(result);
            _=LoadCover(result);
        } catch(Exception ex) {
            if(!run.Stopped) State("영상 정보를 가져오지 못했습니다.",Friendly(ex.Message),Red,ex.Message);
        } finally {
            if(lookup==run) {
                bool start=queued && preview!=null;
                lookup=null;queued=false;Selection();
                if(start)Start();
            }
        }
    }
    internal void ShowPreview(Preview item) {
        preview=item;
        heading.Text=item.title;ToolTip.SetTip(heading,item.title);
        channel.Text=item.channel;
        stats.Text=item.upload_date+"    ·    "+(item.view_count.HasValue?"조회수 "+item.view_count.Value.ToString("N0")+"회":"조회수 미제공");
        duration.Text=Media.Time(item.duration??0);
        card.IsVisible=edit.IsVisible=true;
        Options();
    }
    async Task LoadCover(Preview item) {
        try {
            var data=await Engine.Http.GetByteArrayAsync("https://i.ytimg.com/vi/"+item.id+"/mqdefault.jpg");
            if(preview==item)cover.Source=new Bitmap(new MemoryStream(data));
        }catch(Exception){/* Text preview is still useful without an image. */}
    }
    void Busy(bool b) {
        url.IsEnabled=paste.IsEnabled=more.IsEnabled=edit.IsEnabled=!b;
        quality.IsEnabled=!b && quality.SelectedItem is Choice;
        go.IsDefault=!b;go.IsEnabled=true;
        go.Background=b?Ink:Indigo;
        bar.IsVisible=b;bar.IsIndeterminate=b;bar.Value=0;
        if(b)go.Content="다운로드 취소";else Selection();
    }
    void Progress(string line) {
        var v=line.Split('|');
        if(v[0]=="TIME") {
            if(length<=0 || !double.TryParse(v[1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var us))return;
            bar.IsIndeterminate=false;bar.Value=Math.Clamp(us/1e4/length,0,100);
            State("구간 다운로드 중    "+bar.Value.ToString("0")+"%",preview.title,Indigo);
            return;
        }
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
        if(lookup!=null){queued=true;Selection();return;}
        var link=Engine.Link(url.Text);
        if(link==null){State("영상 주소를 확인하세요.","YouTube 영상 또는 Shorts 링크를 한 개 입력하세요.",Red);return;}
        if(preview==null){Refresh(true);return;}
        if(quality.SelectedItem is not Choice choice){Unavailable();return;}
        double total=preview.duration??0;
        if(!Media.TrySection(from.Text,to.Text,total,out var section)) {
            State("구간을 확인하세요.","1:23처럼 입력하고, 영상 길이("+Media.Time(total)+") 안에서 시작이 끝보다 앞서야 합니다.",Red);
            return;
        }
        length=section is var (start,end)?(double.IsInfinity(end)?total:end)-start:0;
        int turn=rotation.SelectedIndex*90;
        if(!ApplyFolder(folder))return;
        string type=mode=="avc"?"mp4":mode;
        var run=current=new Engine();
        saved=null;Busy(true);
        State(section==null?"다운로드 준비 중":"구간 다운로드 중",preview.title,Indigo);
        try {
            saved=await Task.Run(()=>run.Run(link,folder,line=>{
                if(line.StartsWith("STEP|") || line.StartsWith("TIME|")) Dispatcher.UIThread.Post(()=>{if(run==current && !run.Stopped && saved==null)Progress(line);});
            },choice.Id,type,section,turn));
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
