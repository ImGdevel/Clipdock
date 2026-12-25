// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Input.Platform;

internal sealed partial class Clipdock {
    MenuFlyout Menu() {
        MenuItem Item(object header,Action click) {
            var item=new MenuItem{Header=header};item.Click+=(_,_)=>click();return item;
        }
        var place=T("",12,Gray);place.MaxWidth=260;
        var formats=new MenuItem{Header="파일 형식"};
        void Mark() {for(int i=0;i<Modes.Length;i++)((MenuItem)formats.Items[i]).IsChecked=Modes[i].Key==mode;}
        foreach(var (key,name) in Modes) {
            var item=Item(name,()=>{
                mode=key;Mark();Ready();
                try{Remember("format",mode);}catch{State("형식을 기억할 수 없습니다.","이번 실행에는 적용됩니다.",Red);}
                Options();
            });
            item.ToggleType=MenuItemToggleType.Radio;
            formats.Items.Add(item);
        }
        var menu=new MenuFlyout{Placement=PlacementMode.BottomEdgeAlignedRight};
        foreach(var item in new Control[]{Item(Stack(2,T("저장 위치 변경"),place),PickFolder),
            Item("저장 폴더 열기",()=>{if(ApplyFolder(folder))Reveal(folder,false);}),formats,new Separator(),
            Item("다운로드 기록",History),Item("파일 정보 열기",PickFile),Item("앱 정보",About)})menu.Items.Add(item);
        menu.Opening+=(_,_)=>{place.Text=folder;ToolTip.SetTip(place,folder);Mark();};
        return menu;
    }
    async void Paste() {
        try {
            string value=(await Clipboard.TryGetTextAsync())?.Trim();
            if(string.IsNullOrEmpty(value)) {State("클립보드에 링크가 없습니다.","YouTube의 공유 버튼에서 링크를 복사하세요.",Red);return;}
            if(url.Text==value)Refresh();else url.Text=value;
            url.Focus();url.SelectAll();
        } catch {State("클립보드를 읽지 못했습니다.","주소 입력란에 직접 붙여넣어 주세요.",Red);}
    }
    bool ApplyFolder(string path) {
        try {
            if(!Path.IsPathFullyQualified(path)) throw new IOException("⋯ 메뉴에서 저장 위치를 다시 선택하세요.");
            folder=Path.GetFullPath(path);
            Directory.CreateDirectory(folder);
            Remember("folder",folder);
            return true;
        }catch(Exception e){State("저장 위치를 확인하세요.",e.Message,Red);return false;}
    }
    async void PickFolder() {
        try {
            var initial=await StorageProvider.TryGetFolderFromPathAsync(folder);
            var chosen=await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {Title="영상 저장 위치",SuggestedStartLocation=initial,AllowMultiple=false});
            var path=chosen.FirstOrDefault()?.TryGetLocalPath();
            if(path!=null) ApplyFolder(path);
        } catch(Exception e){Message("폴더를 선택하지 못했습니다.",e.Message);}
    }
    async void PickFile() {
        try {
            var files=await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {Title="영상 파일 정보",AllowMultiple=false,
                FileTypeFilter=new[]{new FilePickerFileType("영상"){Patterns=new[]{"*.mp4","*.webm","*.mkv","*.mov","*.m4v","*.avi","*.ts","*.flv","*.3gp"}},FilePickerFileTypes.All}});
            var file=files.FirstOrDefault()?.TryGetLocalPath();
            if(file!=null)Details(file);
        }catch(Exception e){Message("파일 선택 실패",e.Message);}
    }
    void Reveal(string path,bool file) {
        try {
            if(file && !File.Exists(path))throw new IOException("파일이 이동되었거나 삭제되었습니다.");
            var p=new ProcessStartInfo{UseShellExecute=false};
            if(OperatingSystem.IsWindows()) {
                p.FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
                if(file)p.ArgumentList.Add("/select,");
            }else if(OperatingSystem.IsMacOS()) {
                p.FileName="/usr/bin/open";if(file)p.ArgumentList.Add("-R");
            }else {p.FileName="xdg-open";if(file)path=Path.GetDirectoryName(path);}
            p.ArgumentList.Add(path);Process.Start(p);
        } catch(Exception e){Message("폴더 열기 실패",e.Message);}
    }
    static TextBlock Lines(string value,double size=13) {
        var t=T(value,size);t.TextWrapping=TextWrapping.Wrap;t.TextTrimming=TextTrimming.None;return t;
    }
    Window Dialog(string title,StackPanel content) {
        content.Margin=new Thickness(24);
        var d=new Window{Title=title,Width=560,MinWidth=420,SizeToContent=SizeToContent.Height,
            MaxHeight=Math.Min(680,MaxHeight),Background=Brushes.White,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Content=new ScrollViewer{Content=content},Icon=Icon};
        content.Children.Insert(0,T(title,21,Ink,true));
        return d;
    }
    void Message(string title,string msg) {
        var body=Stack(16,Lines(msg));var d=Dialog(title,body);
        body.Children.Add(B("닫기",d.Close));d.ShowDialog(this);
    }
    internal static string ReadResource(string name) {
        using var reader=new StreamReader(Resource(name));return reader.ReadToEnd();
    }
    void About() {
        var body=Stack(12,T("Copyright (c) 2026 Clipdock contributors",14,Indigo,true),
            Lines("FFmpeg와 FFprobe, 최신 Node.js 또는 Deno가 필요합니다. 처음 링크를 확인할 때 공식 GitHub에서 yt-dlp를 내려받아 SHA-256을 검증합니다."),
            Lines("Windows   winget install Gyan.FFmpeg  /  winget install DenoLand.Deno\nmacOS   brew install ffmpeg deno\nLinux   FFmpeg와 최신 Deno를 PATH에 설치하세요."),
            Lines("YouTube의 자동 접근 및 다운로드 규정과 저작권자의 허가를 확인하세요. Clipdock의 MIT 라이선스는 영상·음원·썸네일에 대한 권리를 부여하지 않습니다."),
            Lines(ReadResource("LICENSE"),12),Lines(ReadResource("NOTICE.md"),12));
        var d=Dialog("Clipdock 1.1.0  ·  MIT",body);
        var notices=typeof(App).Assembly.GetManifestResourceNames().Where(n=>n.StartsWith("Clipdock.docs.licenses."));
        foreach(var key in notices.OrderBy(x=>x)) {
            var e=new Expander{Header=key.Substring("Clipdock.docs.licenses.".Length),HorizontalAlignment=HorizontalAlignment.Stretch};
            e.Expanded+=(_,_)=>e.Content??=new TextBox{Text=ReadResource(key),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,MaxHeight=350,FontSize=11};
            body.Children.Add(e);
        }
        body.Children.Add(B("닫기",d.Close));d.ShowDialog(this);
    }
    async void Details(string path,Entry entry=null) {
        try {
            var m=await Task.Run(()=>Media.Read(path));
            if(entry==null)try{entry=Entry.All().FirstOrDefault(x=>x.File==path);}catch{}
            string link=Engine.Link(entry?.Link)??m.Link;
            var body=Stack(12,T(m.Summary,21,Indigo,true),Lines(m.Title??entry?.Title??Path.GetFileName(path),15));
            void Add(string key,string text) {
                if(!string.IsNullOrEmpty(text)) body.Children.Add(Row("102,*",T(key,13,Gray,true),Lines(text)));
            }
            Add("형식 · 용량",m.Container+"  ·  "+m.FileSize);
            Add("영상",m.Video);Add("색상",m.Color);Add("오디오",m.Audio);
            Add("재생 시간",m.Length);Add("전체 비트레이트",m.Bitrate);
            Add("채널 / 아티스트",entry?.Channel??m.Channel);Add("업로드 / 날짜",entry?.Uploaded??m.Uploaded);
            Add("저장 경로",path);Add("원본 링크",link);
            var d=Dialog("영상 정보",body);
            var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};
            actions.Children.Add(B("파일 보기",()=>{d.Close();Reveal(path,true);}));
            if(link!=null) {
                actions.Children.Add(B("링크 복사",async ()=>{try{await Clipboard.SetTextAsync(link);}catch{}}));
                actions.Children.Add(B("YouTube 정보 조회",()=>{d.Close();if(url.Text==link)Refresh();else url.Text=link;},true));
            }
            actions.Children.Add(B("닫기",d.Close));body.Children.Add(actions);
            await d.ShowDialog(this);
        }catch(Exception e){if(IsVisible)Message("영상 정보 확인 실패",e.Message);}
    }
    void History() {
        try {
            var items=Entry.All();
            var body=Stack(14,Lines("최근 100건을 이 기기에만 기록합니다. 기록을 지워도 영상은 유지됩니다."));
            var d=Dialog("다운로드 기록",body);
            var actions=Row("*,Auto,Auto",T(items.Count+"개",14,Indigo,true),B("기록 모두 지우기",()=>{
                try{Entry.Clear();d.Close();}catch(Exception ex){d.Close();Message("기록 삭제 실패",ex.Message);}
            }),B("닫기",d.Close));
            body.Children.Add(actions);
            foreach(var e in items) {
                var text=T(e.Title??Path.GetFileName(e.File),14,Ink,true);ToolTip.SetTip(text,e.File);
                var item=Stack(3,text,T(e.Date+"    "+e.Summary,12,Gray),T(e.Channel??"",12,Gray));
                var row=Row("*,Auto",item,B("영상 정보",()=>{d.Close();Details(e.File,e);}));
                body.Children.Add(row);
            }
            d.ShowDialog(this);
        }catch(Exception e){Message("다운로드 기록 오류",e.Message);}
    }
}

